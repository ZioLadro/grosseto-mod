using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pills;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppScheduleOne.Dialogue;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The pill press and its pills. Every player works at the press on their own PC; the birth of a new kind of pill goes
/// through the host, as for the hash.
/// </summary>
internal sealed class PillsModule : IGameModule
{
    private const float TickSeconds = 1f, RefreshSeconds = 4f, AnswerSeconds = 5f;
    /// <summary>The questions of the game keep their keys.</summary>
    private const int AfterTheirs = -10;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Session _session;
    private readonly ModConfig _config;
    private readonly Func<ModuleId> _others;
    private readonly NewProducts _births;
    private readonly PillProducts _products;
    private readonly DrugBase _base;
    private readonly StationItems _stations;
    private readonly StationScreen _screen;
    private readonly Dictionary<string, (IntPtr Body, DialogueController.DialogueChoice? Ask)> _talks = new();
    private bool _running;
    private int _refreshes;
    private float _nextRefresh, _nextTick;

    /// <param name="others">The modules running now.</param>
    public PillsModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, Func<ModuleId> others)
    {
        (_log, _texts, _config, _session, _others) = (log, texts, config, session, others);
        _births = new NewProducts(log);
        _products = new PillProducts(log, texts, config.PillValue, config.PillCookMinutes, _births);
        _base = new DrugBase(log, texts, DrugBase.Pills, "pillbase", config.PillBasePrice, new Color(0.98f, 0.92f, 0.94f), new Color(0.85f, 0.3f, 0.45f));
        _screen = new StationScreen(log, texts);
        var job = new PillJob(log, texts, _products, Prepare);
        _stations = new StationItems(log, texts, (_, model) =>
        {
            if (_running) _screen.Open(job, model);
            else GameApi.Notify(texts.Get("pillpress.unavailable"));
        }, new StationKind(StationItems.PillPressId, "pillpress", config.PillPressPrice, StationModels.PillPress, (StationModels.PillPlate, new Vector3(0f, 1.15f, -0.02f), new Vector3(0.95f, 2.3f, 0.9f))));
        session.Received += Receive;
        _products.Made += (look, ingredient, price) =>
        {
            if (session.HasReadyPeers) session.SendToAll(MessageType.PillNews, News(look, ingredient, price));
        };
    }

    public ModuleId Id => ModuleId.Pills;

    public void RegisterItems(string moment)
    {
        _products.Prepare();
        _base.Register(moment);
        _stations.Register(moment);
    }

    public void ForgetPlacedItems()
    {
        _stations.ForgetPlaced();
        _talks.Clear();
    }

    public void OnStart()
    {
        if (!_base.Registered) _base.Register("late, saved base may be missing");
        if (!_stations.Registered) _stations.Register("late, saved presses may be missing");
        _stations.AddToShops(_session.AllowedModules(_config.EnabledModules).HasFlag(ModuleId.Shops | ModuleId.Map));
        NewProducts.SetLegalStatuses();
        NewProducts.Rename(_products.NameOf);
        _running = PillProducts.Open = true;
        _refreshes = 4;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        _log.Msg("Module Pills: started");
    }

    public void OnUpdate()
    {
        _stations.Update();
        _screen.Update();
        _births.Update();
        if (Time.unscaledTime >= _nextTick)
        {
            _nextTick = Time.unscaledTime + TickSeconds;
            StationRecipes.Update();
            var open = _others().HasFlag(ModuleId.Clients);
            foreach (var profile in ClientBook.Profiles)
                if (profile.Pill is { } likes) Talk(profile, likes, open);
        }
        if (_refreshes == 0 || Time.unscaledTime < _nextRefresh) return;
        _refreshes--;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        NewProducts.RefreshIcons();
    }

    public void OnStop()
    {
        _running = PillProducts.Open = false;
        StationRecipes.Update();
        _screen.Close();
        _screen.Forget();
        _births.Forget();
        foreach (var (_, ask) in _talks.Values)
            if (ask != null) ask.Enabled = false;
        _log.Msg("Module Pills: stopped");
    }

    /// <summary>Those who take pills can be asked which ones. On every PC.</summary>
    private void Talk(ClientProfile profile, PillLook likes, bool open)
    {
        if (ClientNpc.Find(profile.Id) is not { IsReady: true } client) return;
        if (!_talks.TryGetValue(profile.Id, out var talk) || talk.Body != client.gameObject.Pointer)
            _talks[profile.Id] = talk = (client.gameObject.Pointer, Townsfolk.AddChoice(client, _texts.Get("pill.ask"), () =>
                client.ToS1().DialogueHandler.ShowRawWorldspaceText(_texts.Get("pill.answer", _products.NameOf(likes)), AnswerSeconds), AfterTheirs));
        if (talk.Ask != null) talk.Ask.Enabled = open && client.ToS1().RelationData.Unlocked;
    }

    private static byte[] News(PillLook look, string ingredient, int price) => new PillNews { Color = look.Color, Stamp = look.Stamp, Ingredient = ingredient, Price = price }.Encode();

    /// <summary>The host makes the product at once; the others ask for it.</summary>
    private void Prepare(PillLook look, string ingredient)
    {
        if (PillProducts.Known(look, ingredient) != null) return;
        if (GameApi.Role == SessionRole.Client) _session.Send(_session.HostId, MessageType.PillAsk, News(look, ingredient, 0));
        else _products.For(look, ingredient, othersToo: _session.HasReadyPeers);
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running || type is not (MessageType.PillAsk or MessageType.PillNews) || !PillNews.TryDecode(payload, out var news)) return;
        var look = new PillLook(news.Color, news.Stamp);
        var known = PillProducts.Known(look, news.Ingredient);
        if (type == MessageType.PillAsk && GameApi.Role == SessionRole.Host)
        {
            // A new product is announced to everybody as it is made.
            if (known != null) _session.Send(sender, MessageType.PillNews, News(look, news.Ingredient, (int)known.MarketValue));
            else _products.For(look, news.Ingredient, othersToo: true);
        }
        else if (type == MessageType.PillNews && GameApi.Role == SessionRole.Client && sender == _session.HostId && known == null)
            _products.For(look, news.Ingredient, Math.Max(HashFormula.MinPrice, news.Price));
    }

    internal bool DebugGive(PillLook look, string ingredient, int quantity, int quality, int grade = BaseGrade.Standard) =>
        GameApi.Role != SessionRole.Client && _products.For(look, ingredient, othersToo: _session.HasReadyPeers) is { } pill
        && NewProducts.Create(pill, quantity, quality) is { } item && GameApi.TryGiveItem(item) && _base.Give(PillFormula.BasePerCycle, grade);
}
