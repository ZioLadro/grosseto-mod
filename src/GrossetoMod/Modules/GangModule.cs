using GrossetoMod.Core.Gang;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppScheduleOne.Dialogue;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The Maremmani, the gang of Grosseto. Apart from the cartel of Hyland Point, from which it borrows only the thugs.
/// The host decides; the other players may answer the boss and see how things stand.
/// </summary>
internal sealed class GangModule : IGameModule, IGangOutput
{
    private const float TickSeconds = 1f, AskEvery = 5f, StaySeconds = 25f;

    private static GangModule? _current;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly GangCrew _crew = new();
    private GangDesk? _desk;
    /// <summary>What the host said last.</summary>
    private GangNews? _told;
    private DialogueController.DialogueChoice? _yes, _no;
    private IntPtr _met;
    private string _announced = "";
    private int? _clients;
    private bool _running, _failed;
    private float _nextTick, _nextAsk, _nextDress, _answeredAt = float.MinValue;

    public GangModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, ClientsModule clients)
    {
        (_log, _texts, _config, _session) = (log, texts, config, session);
        clients.UnitsSold += Count;
        session.Received += Receive;
        BossNpc.Refused += () => _desk?.Break(GameApi.Minute);
    }

    public ModuleId Id => ModuleId.Gang;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>Where the player has something to do with the gang: place and text.</summary>
    public static IEnumerable<(Vector3 At, string Text)> Marks
    {
        get
        {
            if (_current?.Now is not { } news) yield break;
            if (news.Waiting) yield return (BossNpc.Meeting, "gang.meet");
            if (news.Tribute) yield return (TributeBox.At, "gang.box");
        }
    }

    /// <summary>What the gang still has of the town, or null when there is no war.</summary>
    public static int? Influence => _current?.Now is { Standing: Standing.War } news ? news.Influence : null;

    private GangNews? Now => Guest ? _told : _desk is not { } desk ? null : new GangNews
    {
        Standing = desk.State.Standing, Influence = desk.State.Influence, Waiting = desk.IsWaiting(GameApi.Minute), Tribute = desk.State.Tribute != null,
    };

    public void OnStart()
    {
        _current = this;
        _running = true;
        _told = null;
        _clients = null;
        _announced = "";
        _nextTick = _nextAsk = 0f;
        _answeredAt = float.MinValue;
        if (!Guest)
        {
            _desk = new GangDesk(GangSave.State, _config.Gang, this, new System.Random(), () => GameApi.ProductsOnSale().Select(p => new Product(p.Id, p.Name)).ToList());
            _desk.Resume(GameApi.Minute);
            PartnerPatches.UnitsSold += Count;
        }
        _log.Msg($"Module Gang: started, {(Guest ? "the host decides" : Describe())}");
    }

    public void OnUpdate()
    {
        if (Guest && _told == null && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskEvery;
            _session.Send(_session.HostId, MessageType.GangAsk, new GangAsk().Encode());
        }
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        Meet();
        if (_desk is { } desk) Decide(desk);
    }

    public void OnStop()
    {
        if (_current == this) _current = null;
        PartnerPatches.UnitsSold -= Count;
        _running = false;
        _crew.Clear(GameApi.InGame);
        if (GameApi.InGame)
        {
            Listen(false);
            if (!Guest && BossNpc.Find() is { IsReady: true } boss) boss.Show(false);
        }
        _desk = null;
        _told = null;
        _yes = _no = null;
        _met = IntPtr.Zero;
        _log.Msg("Module Gang: stopped");
    }

    /// <summary>On every PC, with the module on or off: S1API creates the boss either way.</summary>
    public void Dress()
    {
        if (_failed || Time.unscaledTime < _nextDress) return;
        _nextDress = Time.unscaledTime + 1f;
        try
        {
            if (BossNpc.Find() is not { IsReady: true } boss) return;
            boss.EnsureDressed();
            if (!_running && !Guest) boss.Show(false);
        }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The boss of the Maremmani has a problem: {e}");
        }
    }

    private void Count(string client, int units) => _desk?.Sold(units);

    private void Decide(GangDesk desk)
    {
        var now = GameApi.Minute;
        var state = desk.State;
        desk.Update(now, GameApi.Rank);

        var there = desk.IsWaiting(now) || Time.time < _answeredAt + StaySeconds;
        if (BossNpc.Find() is { IsReady: true } boss)
        {
            boss.Show(there);
            _crew.Escort(BossNpc.Meeting, boss.gameObject.transform.forward, there);
        }

        if (state.Tribute is { } tribute && desk.Collect(TributeBox.Count(tribute.ProductId)) is > 0 and var units)
        {
            TributeBox.Take(tribute.ProductId, units);
            _log.Msg($"Gang: {units} units of {tribute.ProductId} taken from the box");
        }

        var (over, won) = _crew.Update();
        if (over)
        {
            _log.Msg($"Gang: the ambush is over, {(won ? "beaten" : "not beaten")}");
            if (won) desk.AmbushWon();
        }
        if (desk.AmbushReady(now) && _crew.TryAmbush(_texts.Get("gang.ambush"), GameApi.Rank) is { } place)
        {
            desk.AmbushSprung(now);
            _log.Msg($"Gang: ambush at {place}, the next from {Core.Clients.GameClock.Format(state.NextAmbush)} on day {Core.Clients.GameClock.DayOf(state.NextAmbush)}");
        }

        var clients = S1API.Entities.NPC.All.OfType<ClientNpc>().Count(c => c.gameObject != null && c.IsReady && c.Relationship.IsUnlocked);
        // The first look, and the ones who arrive while the save is still loading, are not new.
        if (_clients is { } before && clients > before && Time.unscaledTime > _settled)
            for (var i = before; i < clients; i++) desk.ClientWon();
        if (_clients == null) _settled = Time.unscaledTime + 20f;
        _clients = clients;
        Announce(null);
    }

    private float _settled;

    /// <summary>What can be said to the boss. On every PC.</summary>
    private void Meet()
    {
        if (BossNpc.Find() is not { IsReady: true } boss) return;
        if (_met != boss.gameObject.Pointer)
        {
            _met = boss.gameObject.Pointer;
            boss.Greet(_texts.Get("gang.hello"));
            _yes = boss.AddChoice(_texts.Get("gang.yes"), () => Answer(true));
            _no = boss.AddChoice(_texts.Get("gang.no"), () => Answer(false));
            if (_yes == null || _no == null) _log.Warning("Gang: the boss cannot talk");
        }
        Listen(Now is { Waiting: true });
    }

    private void Listen(bool on)
    {
        if (_yes != null) _yes.Enabled = on;
        if (_no != null) _no.Enabled = on;
    }

    private void Answer(bool pays)
    {
        if (!_running || Now is not { Waiting: true }) return;
        Listen(false);
        BossNpc.Find()?.Dialogue.ShowWorldText(_texts.Get(pays ? "gang.yes.reply" : "gang.no.reply"), 6f);
        if (Guest) _session.Send(_session.HostId, MessageType.GangAsk, new GangAsk { Pays = pays }.Encode());
        else Answered(pays);
    }

    private void Answered(bool pays)
    {
        if (_desk?.Answer(GameApi.Minute, pays) != true) return;
        _answeredAt = Time.time;
        _log.Msg($"Gang: {(pays ? "truce" : "war")}");
    }

    /// <summary>To the others, only when something changes.</summary>
    private void Announce(int? before)
    {
        if (Now is not { } news) return;
        news.Before = before;
        var text = $"{news.Standing} {news.Influence} {news.Waiting} {news.Tribute}";
        if (text == _announced && before == null) return;
        _announced = text;
        if (_session.HasReadyPeers) _session.SendToAll(MessageType.Gang, news.Encode());
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (type == MessageType.GangAsk && _desk != null && GangAsk.TryDecode(payload, out var ask))
        {
            if (ask.Pays is { } pays) Answered(pays);
            _session.Send(sender, MessageType.Gang, Now!.Encode());
        }
        else if (type == MessageType.Gang && Guest && sender == _session.HostId && GangNews.TryDecode(payload, out var news))
        {
            _told = news;
            if (news.Before is { } before) InfluencePopup.Show(_texts.Get("gang.popup"), before, news.Influence);
        }
    }

    void IGangOutput.Say(string textKey, object[] args, bool canRefuse)
    {
        _log.Msg($"Gang: {textKey} [{string.Join(", ", args)}]");
        if (BossNpc.Find() is not { } boss) return;
        boss.SendTextMessage(_texts.Get("gang." + textKey, args), canRefuse ? new[] { boss.Refusal(_texts.Get("gang.stop")) } : null);
    }

    void IGangOutput.ClearReplies() => BossNpc.Find()?.ToS1().MSGConversation?.ClearResponses(true);

    void IGangOutput.Weaker(int before, int now)
    {
        _log.Msg($"Gang: influence {before} -> {now}");
        InfluencePopup.Show(_texts.Get("gang.popup"), before, now);
        Announce(before);
    }

    public string Describe()
    {
        var s = GangSave.State;
        return $"{s.Standing}, influence {s.Influence}, {s.Sold} units sold, meet by {s.MeetBy}, tribute {(s.Tribute is { } t ? $"{t.Units} {t.ProductId} by {t.Due}{(t.Late ? " late" : "")}" : $"from {s.NextTribute}")}, ambush from {s.NextAmbush}, now {GameApi.Minute}; {_crew.Describe()}";
    }

    /// <summary>One step on: enough sales, then an ambush at once. Host only.</summary>
    public void DebugPush()
    {
        if (_desk is not { } desk) return;
        if (desk.State.Standing == Standing.Unknown) desk.State.Sold = Math.Max(desk.State.Sold, _config.Gang.Units);
        else if (desk.State.Standing == Standing.Truce && desk.State.Tribute == null) desk.State.NextTribute = GameApi.Minute;
        else if (desk.State.Standing == Standing.War) desk.State.NextAmbush = GameApi.Minute;
        _log.Msg("Gang: " + Describe());
    }
}
