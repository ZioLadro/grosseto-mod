using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Export;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using MelonLoader;
using S1API.Messaging;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The sales abroad: the port asks for a load, the players fill the crate outside the walls, and days later there is the
/// money, or the news that it was seized. The host decides; the others fill the crate and see how things stand.
/// </summary>
internal sealed class ExportModule : IGameModule, IExportOutput
{
    /// <summary>First part of the texts and of the reply buttons.</summary>
    private const string Prefix = "export.";
    private const float TickSeconds = 1f, AskEvery = 5f;

    private static ExportModule? _current;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly Queue<bool> _replies = new();
    private ExportDesk? _desk;
    private ExportNews? _told;
    private ExportPage? _page;
    private string _announced = "";
    private bool _running, _failed;
    private float _nextTick, _nextAsk, _nextDress;

    public ExportModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session)
    {
        (_log, _texts, _config, _session) = (log, texts, config, session);
        session.Received += Receive;
        PortNpc.ReplyChosen += label => { if (_desk != null) _replies.Enqueue(label == Prefix + "yes"); };
    }

    public ModuleId Id => ModuleId.Export;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>For the maps of the town.</summary>
    public static Il2CppScheduleOne.Quests.Quest? Mission => _current?._page is { IsGone: false } page ? page.ToS1() : null;

    private ExportNews? Now => Guest ? _told : _desk == null ? null : ExportNews.Of(_desk.State);

    public void OnStart()
    {
        _current = this;
        _running = true;
        _told = null;
        _announced = "";
        _nextTick = _nextAsk = 0f;
        _replies.Clear();
        if (!Guest)
        {
            _desk = new ExportDesk(ExportSave.State, _config.Export, this, new System.Random(), Goods);
            _desk.Resume(GameApi.Minute);
        }
        _log.Msg($"Module Export: started, {(Guest ? "the host decides" : Describe())}");
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        if (Guest && _told == null && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskEvery;
            _session.Send(_session.HostId, MessageType.ExportAsk, Array.Empty<byte>());
        }
        if (_desk is { } desk) Decide(desk);
        if (Now is { } news) Show(news);
    }

    public void OnStop()
    {
        if (_current == this) _current = null;
        _running = false;
        if (_page is { IsGone: false } page) page.Close(null);
        _page = null;
        _desk = null;
        _told = null;
        _log.Msg("Module Export: stopped");
    }

    /// <summary>On every PC, with the module on or off: S1API creates the contact either way.</summary>
    public void Dress()
    {
        if (_failed || Time.unscaledTime < _nextDress) return;
        _nextDress = Time.unscaledTime + 1f;
        try
        {
            if (PortNpc.Find() is not { IsReady: true } port) return;
            port.EnsureDressed();
            if (!Guest) port.Hide();
        }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The contact at the port has a problem: {e}");
        }
    }

    private static IReadOnlyList<ExportGoods> Goods() => GameApi.ProductsOnSale().Select(p => new ExportGoods(p.Id, p.Name, GameApi.MarketValue(p.Id))).ToList();

    private void Decide(ExportDesk desk)
    {
        var now = GameApi.Minute;
        var state = desk.State;
        while (_replies.TryDequeue(out var yes))
            if (desk.Answer(yes, now)) _log.Msg($"Export: {(yes ? "accepted" : "refused")}, {Describe()}");
        if (state.PaidThere && !DropBox.Port.HasCash()) state.PaidThere = false;
        if (desk.Wanted is { } order && desk.Ship(DropBox.Port.Count(order.ProductId), DropBox.Port.Quality(order.ProductId), Attention, now) is > 0 and var units)
        {
            DropBox.Port.Take(order.ProductId, units);
            _log.Msg($"Export: {units} units of {order.ProductId} taken, {Describe()}");
        }
        desk.Update(now, GameApi.Rank, Known);
        Announce();
    }

    /// <summary>Somebody of the town buys from the players. Without the clients there is nobody to wait for.</summary>
    private bool Known => !_config.EnabledModules.HasFlag(ModuleId.Clients)
        || S1API.Entities.NPC.All.OfType<ClientNpc>().Any(c => c.gameObject != null && c.IsReady && c.Relationship.IsUnlocked);

    private double Attention => _config.EnabledModules.HasFlag(ModuleId.Attention) ? AttentionSave.State.Places.Values.Select(p => p.Level).DefaultIfEmpty(0).Max() : 0;

    private void Show(ExportNews news)
    {
        // The journal is emptied when the world closes.
        if (_page is { IsGone: true }) _page = null;
        var step = ExportPage.StepOf(news);
        if (_page != null && !_page.Follows(news))
        {
            _page.Close(news);
            _page = null;
        }
        if (step == ExportPage.Step.None) return;
        if (_page == null) _page = ExportPage.Open(news, (key, args) => _texts.Get(key, args));
        else _page.Go(step);
    }

    private void Announce()
    {
        var news = Now!.Encode();
        var text = Convert.ToBase64String(news);
        if (text == _announced) return;
        _announced = text;
        if (_session.HasReadyPeers) _session.SendToAll(MessageType.Export, news);
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (type == MessageType.ExportAsk && _desk != null) _session.Send(sender, MessageType.Export, Now!.Encode());
        else if (type == MessageType.Export && Guest && sender == _session.HostId && ExportNews.TryDecode(payload, out var news)) _told = news;
    }

    void IExportOutput.Say(string textKey, object[] args, bool canAnswer)
    {
        _log.Msg($"Export: {textKey} [{string.Join(", ", args)}]");
        if (PortNpc.Find() is not { } port) return;
        string yes = Prefix + "yes", no = Prefix + "no";
        port.SendTextMessage(GameApi.Green(_texts.Get(Prefix + textKey, args)), canAnswer ? new[] { port.Reply(yes, _texts.Get(yes)), port.Reply(no, _texts.Get(no)) } : null);
    }

    void IExportOutput.ClearAnswers()
    {
        // Before the first message there is nothing on the phone, and the game would fail.
        if (PortNpc.Find()?.ToS1().MSGConversation is { uiCreated: true } talk) talk.ClearResponses(true);
    }

    bool IExportOutput.Leave(int dollars) => DropBox.Port.TryPay(dollars);

    public string Describe()
    {
        if (_desk?.State is not { } s) return "no desk";
        static string On(int minute) => $"{GameClock.Format(minute)} on day {GameClock.DayOf(minute)}";
        return s.Order is { } o ? $"{o.Units} {o.ProductId} at ${o.Value:0.##}, {(o.Accepted ? "accepted" : "asked")}, by {On(o.By)}"
            : s.Load is { } l ? $"at sea {l.Units} {l.ProductName} for ${l.Pay}, back {On(l.Back)}{(l.Seized ? ", seized" : "")}"
            : $"nothing wanted, next {On(s.Next)}{(s.PaidThere ? ", money in the crate" : "")}";
    }
}
