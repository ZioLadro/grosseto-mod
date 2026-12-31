using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Sting;
using GrossetoMod.Game;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Strangers who ask for goods in the street, some of them officers in plain clothes. Who sells to one of those is
/// reported as by a customer of the game who does not like the sample: a call that can be stopped, then the police.
/// The host decides who is there; the sale happens on the PC of the player who makes it.
/// </summary>
internal sealed class UndercoverModule : IGameModule
{
    private const float TickSeconds = 1f, AskEvery = 3f, DressSeconds = 1f;

    /// <summary>A stranger as this PC knows them, and what can be said to them.</summary>
    private sealed record Talk(IntPtr Body, DialogueController.GreetingOverride? Greeting, DialogueController.DialogueChoice? Sell);

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly Dictionary<int, Talk> _talks = new();
    private StrangerNews _news = new();
    private StrangerVisit? _visit;
    private (int Day, string Product)? _wanted;
    private float _nextTick, _nextDress;
    private bool _running, _failed;

    public UndercoverModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session)
    {
        (_log, _texts, _config, _session) = (log, texts, config, session);
        session.Received += Receive;
    }

    public ModuleId Id => ModuleId.Undercover;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>Debug: who is there now, instead of the plan's.</summary>
    public StrangerVisit? Forced { get; set; }

    public void OnStart()
    {
        _running = true;
        _nextTick = 0f;
        _news = new StrangerNews();
        if (!Guest && StrangerSave.State.Seed == 0) StrangerSave.State.Seed = UnityEngine.Random.Range(1, int.MaxValue);
        _log.Msg("Module Undercover: started");
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + (Guest ? AskEvery : TickSeconds);
        if (Guest) _session.Send(_session.HostId, MessageType.StrangerAsk, new StrangerAsk().Encode());
        else Decide();
        Prepare();
    }

    public void OnStop()
    {
        _running = false;
        _visit = null;
        _wanted = null;
        Forced = null;
        _news = new StrangerNews();
        foreach (var talk in _talks.Values)
        {
            if (talk.Sell != null) talk.Sell.Enabled = false;
            if (talk.Greeting != null) talk.Greeting.ShouldShow = false;
        }
        if (!Guest) SendAway(null, true);
        _log.Msg("Module Undercover: stopped");
    }

    /// <summary>With the module on or off: the strangers exist either way, and S1API leaves them standing where they were made.</summary>
    public void Dress()
    {
        if (_failed || Time.unscaledTime < _nextDress) return;
        _nextDress = Time.unscaledTime + DressSeconds;
        try
        {
            for (var i = 0; i < StrangerPlan.Strangers; i++)
                if (StrangerNpc.Find(i) is { IsReady: true } stranger) {
                    var police = _news.Quantity > 0 && _news.Who == i && _news.Police;
                    // Nobody changes their belt in front of people.
                    if (police || !stranger.ToS1().isVisible) stranger.Wear(police);
                }
            if (!_running && !Guest) SendAway(null, true);
        }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The strangers have a problem: {e}");
        }
    }

    public string Describe() => $"{_visit} wants {_news.Quantity} {_news.ProductId} for {_news.Price}";

    private void Decide()
    {
        var minute = GameApi.Minute;
        var visit = Forced ?? StrangerPlan.Now(StrangerSave.State, minute, _config.StrangersPercent, _config.UndercoverPercent);
        var product = visit == null ? null : ProductFor(visit, GameClock.DayOf(minute));
        if (product == null) visit = null;
        SendAway(visit?.Who, false);
        // Announced first: whoever comes is already dressed when they can be seen.
        if (visit != null && visit == _visit && StrangerNpc.Find(visit.Who) is { IsReady: true } stranger)
        {
            // Whoever was hit does not come back the same day.
            if (!stranger.IsConscious) Done(minute);
            else Townsfolk.Stand(stranger, StrangerNpc.PlaceOf(visit.Place), Vector3.back);
        }
        if (visit != _visit)
        {
            _visit = visit;
            _news = visit == null ? new StrangerNews() : new StrangerNews
            {
                Who = visit.Who, Police = visit.Police, ProductId = product!, Quantity = visit.Quantity, Price = StrangerPlan.Price(GameApi.ListedPrice(product!), visit.Quantity),
            };
            // Whether it is a trap stays out of the log: a player may be reading it.
            _log.Msg(visit == null ? "Strangers: nobody" : $"Strangers: somebody at {visit.Place} until {GameClock.Format(visit.Until)}");
        }
    }

    /// <summary>The same for the whole visit, whatever is put on sale meanwhile.</summary>
    private string? ProductFor(StrangerVisit visit, int day)
    {
        if (_wanted is { } known && known.Day == day) return known.Product;
        var products = GameApi.ProductsOnSale();
        if (products.Count == 0) return null;
        _wanted = (day, products[visit.Pick % products.Count].Id);
        return _wanted.Value.Product;
    }

    private void Done(int minute)
    {
        StrangerSave.State.DoneDay = GameClock.DayOf(minute);
        Forced = null;
    }

    private static void SendAway(int? but, bool atOnce)
    {
        for (var i = 0; i < StrangerPlan.Strangers; i++)
            if (i != but && StrangerNpc.Find(i) is { IsReady: true } stranger && (atOnce || !stranger.ToS1().Behaviour.CallPoliceBehaviour.Active)) Townsfolk.Vanish(stranger, atOnce);
    }

    /// <summary>What can be said to whoever is there. On every PC.</summary>
    private void Prepare()
    {
        for (var i = 0; i < StrangerPlan.Strangers; i++)
        {
            if (StrangerNpc.Find(i) is not { IsReady: true } stranger) continue;
            if (!_talks.TryGetValue(i, out var talk) || talk.Body != stranger.gameObject.Pointer)
                _talks[i] = talk = new Talk(stranger.gameObject.Pointer, stranger.Greet(), Townsfolk.AddChoice(stranger, "", () => Sell(stranger)));
            var here = _news.Quantity > 0 && _news.Who == i;
            if (talk.Greeting != null) talk.Greeting.ShouldShow = true;
            // Every PC needs to know, as in the game, or the call stops there.
            if (here) stranger.ToS1().Actions.SetCallPoliceBehaviourCrime(new AttemptingToSell());
            var name = here ? ClientNpc.NameOfProduct(_news.ProductId) : "";
            if (talk.Greeting != null) talk.Greeting._text = Townsfolk.Plain(here ? GameApi.Green(_texts.Get("stranger.hello", _news.Quantity, name, _news.Price), true) : _texts.Get("stranger.bye"));
            if (talk.Sell == null) continue;
            talk.Sell.Enabled = here && PackedGoods.Has(_news.ProductId, _news.Quantity);
            if (here) talk.Sell.ChoiceText = GameApi.Green(_texts.Get("stranger.sell", _news.Quantity, name, _news.Price), true);
        }
    }

    private void Sell(StrangerNpc stranger)
    {
        var news = _news;
        if (news.Quantity == 0 || news.Who != stranger.Number)
        {
            // Time was up while they talked, or another player was faster.
            stranger.ToS1().DialogueHandler.ShowRawWorldspaceText(_texts.Get("stranger.late"), 4f);
            return;
        }
        if (!PackedGoods.TryTake(news.ProductId, news.Quantity)) return;
        GameApi.GiveCash(news.Price);
        _news = new StrangerNews { Who = news.Who, Police = news.Police };
        stranger.ToS1().SetAnimationTrigger_Networked(null, "GrabItem");
        stranger.ToS1().DialogueHandler.ShowRawWorldspaceText(_texts.Get(news.Police ? "stranger.police" : "stranger.thanks"), 4f);
        _nextTick = 0f;
        if (Guest) _session.Send(_session.HostId, MessageType.StrangerAsk, new StrangerAsk { Seller = GameApi.PlayerId }.Encode());
        else Sold(GameApi.PlayerId, news);
    }

    private void Sold(string seller, StrangerNews news)
    {
        if (_visit == null) return;
        Done(GameApi.Minute);
        _log.Msg("Strangers: served");
        if (news.Police && GameApi.PlayerWithId(seller) is { } player && player != null && StrangerNpc.Find(news.Who) is { IsReady: true } officer)
            officer.ToS1().Actions.CallPolice_Networked(player.NetworkObject);
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (type == MessageType.Stranger && Guest && sender == _session.HostId && StrangerNews.TryDecode(payload, out var news)) _news = news;
        else if (type == MessageType.StrangerAsk && !Guest && StrangerAsk.TryDecode(payload, out var ask))
        {
            if (ask.Seller is { } seller) Sold(seller, _news);
            else _session.Send(sender, MessageType.Stranger, _news.Encode());
        }
    }
}
