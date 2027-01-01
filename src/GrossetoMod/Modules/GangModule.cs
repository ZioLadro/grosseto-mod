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
    /// <summary>Metres.</summary>
    private const float FarAway = 40f, Noticed = 25f, ArmsLength = 2.2f;
    /// <summary>For a client to cross the town on foot.</summary>
    private const float BuyerSeconds = 180f;
    private const int Sated = 600;
    private const int PocketMoney = 500;

    private static GangModule? _current;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly ClientsModule _patrons;
    private readonly GangCrew _crew = new();
    private readonly GangShowdown _duel;
    private readonly GangWriter _writer;
    private readonly GangQuest _quest = new();
    private GangDesk? _desk;
    /// <summary>What the host said last.</summary>
    private GangNews? _told;
    private DialogueController.DialogueChoice? _yes, _no, _end;
    private DialogueController.GreetingOverride? _hello, _lastHello;
    private IntPtr _met, _metRival;
    private string _announced = "";
    private int? _clients;
    private bool _running, _failed;
    private float _nextTick, _nextAsk, _nextDress, _answeredAt = float.MinValue;

    public GangModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, ClientsModule clients)
    {
        (_log, _texts, _config, _session, _patrons) = (log, texts, config, session, clients);
        _duel = new GangShowdown(_crew);
        _writer = new GangWriter(_crew);
        GraffitiModule.WritingGone += covered => _desk?.WritingGone(covered);
        session.Received += Receive;
        BossNpc.Refused += () => _desk?.Break(GameApi.Minute);
    }

    public ModuleId Id => ModuleId.Gang;

    /// <summary>The cats belong to the boss as long as he is there.</summary>
    public static bool HasTheCats => GangSave.State.Standing != Standing.Beaten;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>Where the player has something to do with the gang: place and text.</summary>
    public static IEnumerable<(Vector3 At, string Text)> Marks
    {
        get
        {
            if (_current?.Now is not { } news) yield break;
            if (news.Waiting || news.Standing == Standing.Showdown) yield return (BossNpc.Meeting, news.Standing == Standing.Showdown ? "gang.mission" : "gang.meet");
            if (news.Prize) yield return (DropBox.Tribute.At, "gang.prize");
            if (news.Tribute) yield return (DropBox.Tribute.At, "gang.box");
            if (news.Dealer is { } corner) yield return (RivalNpc.PlaceOf(corner), "gang.dealer");
        }
    }

    /// <summary>What the gang still has of the town, or null when there is no war.</summary>
    public static int? Influence => _current?.Now is { Standing: Standing.War } news ? news.Influence : null;

    private GangNews? Now => Guest ? _told : _desk is not { } desk ? null : new GangNews
    {
        Standing = desk.State.Standing, Influence = desk.State.Influence, Waiting = desk.IsWaiting(GameApi.Minute), Tribute = desk.State.Tribute != null,
        Dealer = _spotted, Duel = _duel.On, Prize = desk.State.PrizeThere,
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
            var rules = _config.Gang;
            (GangPockets.Man, GangPockets.Dealer) = (new(rules.ManUnits, rules.ManCash), new(rules.DealerUnits, rules.DealerCash));
            _desk = new GangDesk(GangSave.State, rules, this, new System.Random(), () => GameApi.ProductsOnSale().Select(p => new Product(p.Id, p.Name)).ToList());
            _desk.Resume(GameApi.Minute);
            PartnerPatches.UnitsSold += Count;
            _patrons.KeptAway = IsKeptAway;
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
        _quest.Clear();
        _patrons.KeptAway = _ => false;
        _duel.Clear();
        _writer.Clear(GameApi.InGame);
        _crew.Clear(GameApi.InGame);
        if (GameApi.InGame)
        {
            Listen(false);
            if (!Guest && BossNpc.Find() is { IsReady: true } boss) boss.Show(false);
            if (!Guest && RivalNpc.Find() is { IsReady: true } rival) rival.Leave(true);
        }
        GangPockets.Forget();
        EndSale(null, false);
        _robbed = null;
        _spotted = null;
        _down = _placed = false;
        _desk = null;
        _told = null;
        _yes = _no = _end = null;
        _hello = _lastHello = null;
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
            if (RivalNpc.Find() is not { IsReady: true } rival) return;
            rival.EnsureDressed();
            if (!_running && !Guest) rival.Leave(true);
        }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The boss of the Maremmani has a problem: {e}");
        }
    }

    private void Count(string client, int units, bool heroin) => _desk?.Sold(units);

    private void Decide(GangDesk desk)
    {
        var now = GameApi.Minute;
        var state = desk.State;
        desk.Update(now, GameApi.Rank);

        Duel(desk, now);
        if (state.PrizeThere && !DropBox.Tribute.HasCash()) state.PrizeThere = false;
        var there = desk.IsWaiting(now) || Time.time < _answeredAt + StaySeconds;
        if (!_duel.On && BossNpc.Find() is { IsReady: true } boss)
        {
            boss.Show(there);
            _crew.Escort(BossNpc.Meeting, boss.gameObject.transform.forward, there);
        }

        if (state.Tribute is { } tribute && desk.Collect(DropBox.Tribute.Count(tribute.ProductId)) is > 0 and var units)
        {
            DropBox.Tribute.Take(tribute.ProductId, units);
            _log.Msg($"Gang: {units} units of {tribute.ProductId} taken from the box");
        }

        var (over, won, walking) = _crew.Update();
        if (over)
        {
            _log.Msg($"Gang: the {(walking != null ? "patrol" : "ambush")} is over, {(won ? "beaten" : "not beaten")}");
            if (walking is { } patrol) desk.PatrolOver(now, patrol, won);
            else if (won) desk.AmbushWon();
        }
        if (_crew.Patrol(i => i < _config.GangPatrols && desk.PatrolOut(now, i), _texts.Get("gang.patrol"), GameApi.Rank)) _log.Msg("Gang: the patrol attacks");
        Deal(desk, now);
        Steal(desk, now);
        Write(desk, now);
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

    /// <summary>The last mission: it begins with a word or with a blow.</summary>
    private void Duel(GangDesk desk, int now)
    {
        if (BossNpc.Find() is not { IsReady: true } boss) return;
        if (!_duel.On)
        {
            var health = boss.ToS1().Health.Health;
            if (desk.DuelReady(now) && boss.ToS1().isVisible && health < _bossHealth) StartDuel(GameApi.PlayerNear(boss.Feet, FarAway));
            _bossHealth = health;
            return;
        }
        var (over, won) = _duel.Update(boss, _texts.Get("gang.duel.half"), GameApi.Rank);
        if (!over) return;
        _log.Msg($"Gang: the last fight is {(won ? "won" : "lost")}");
        _bossHealth = 0f;
        desk.DuelOver(now, won);
        if (won) S1API.Leveling.LevelManager.AddXP(_config.Gang.PrizeXp);
    }

    private float _bossHealth;

    private void StartDuel(Il2CppScheduleOne.PlayerScripts.Player? first)
    {
        if (_desk?.DuelReady(GameApi.Minute) != true || BossNpc.Find() is not { IsReady: true } boss || !boss.IsConscious) return;
        boss.FillPockets(PocketMoney);
        _duel.Start(boss, first, _config.Gang.BossHealth, GameApi.Rank);
        _log.Msg("Gang: the last fight begins, " + _duel.Describe());
    }

    private float _settled;
    /// <summary>Where the players have seen the dealer tonight.</summary>
    private int? _spotted;
    private bool _down, _placed;
    private ClientNpc? _buyer;
    private float _patience;

    private void Steal(GangDesk desk, int now)
    {
        Tell();
        if (!desk.TheftReady(now) || GangThefts.Choose(Rob) is not { } theft) return;
        desk.Stolen(now);
        theft.Take();
        _log.Msg($"Gang: {(theft.Box is { } box ? "stole from the box " + box : "robbed Dude")}, again from {Core.Clients.GameClock.Format(desk.State.NextTheft)} on day {Core.Clients.GameClock.DayOf(desk.State.NextTheft)}");
        if (theft.Box is { } key) ((IGangOutput)this).Say("theft", new object[] { _texts.Get($"drop.{key}.name") }, false);
    }

    private (PartnerNpc Dude, (Dictionary<string, int>, float) Before)? _robbed;

    private void Rob(PartnerNpc dude) => _robbed = (dude, GangThefts.Rob(dude));

    /// <summary>Whoever lives near the writings of the gang buys less.</summary>
    private bool IsKeptAway(string client) => _desk?.State.Standing == Standing.War && ClientBook.Homes.TryGetValue(client, out var home)
        && Core.Graffiti.Writings.KeepsAway(client, Core.Clients.GameClock.DayOf(GameApi.Minute), home.At, GraffitiModule.Written.Select(w => w.Middle));

    /// <summary>One of them writes on a wall at night, unless somebody stops him.</summary>
    private void Write(GangDesk desk, int now)
    {
        var step = _writer.Update();
        if (_writer.Working && (!GraffitiModule.IsOn || desk.State.Standing != Standing.War)) _writer.Clear(true);
        if (step == GangWriter.Step.None && GraffitiModule.IsOn && !_writer.Working && desk.WritingReady(now) && _writer.Start() is { } begun)
        {
            desk.Wrote(now);
            step = begun;
            _log.Msg($"Gang: {_writer.Describe()}, the next from {Core.Clients.GameClock.Format(desk.State.NextWriting)} on day {Core.Clients.GameClock.DayOf(desk.State.NextWriting)}");
        }
        if (step == GangWriter.Step.None) return;
        _log.Msg($"Gang: writing on {_writer.Wall!.Key} {(step == GangWriter.Step.Written ? "finished" : "stopped")}");
        if (step == GangWriter.Step.Written) ((IGangOutput)this).Say("writing", new object[] { _writer.Wall.Street }, false);
        else
        {
            S1API.Leveling.LevelManager.AddXP(Core.Graffiti.Writings.StopXp);
            desk.WriterStopped();
        }
    }

    /// <summary>He tells about it a moment later.</summary>
    private void Tell()
    {
        if (_robbed is not { } robbed) return;
        _robbed = null;
        var dude = robbed.Dude;
        if (dude.gameObject == null || !dude.IsReady) return;
        var (goods, cash, left) = GangThefts.Missing(dude, robbed.Before);
        var lost = goods.Select(g => $"{g.Count}x {g.Name}").ToList();
        if (cash > 0) lost.Add("$" + cash.ToString("N0"));
        dude.SendTextMessage(_texts.Get(lost.Count == 0 ? "dude.robbed.none" : left ? "dude.robbed.some" : "dude.robbed.all", string.Join("\n", lost)), null);
        _log.Msg($"Gang: Dude lost {(lost.Count == 0 ? "nothing" : string.Join(", ", lost))}");
    }

    /// <summary>Their dealer, his corner and his customers.</summary>
    private void Deal(GangDesk desk, int now)
    {
        if (RivalNpc.Find() is not { IsReady: true } rival) return;
        if (!_placed)
        {
            // The world opens with everybody in sight.
            _placed = true;
            rival.Leave(true);
            return;
        }
        var corner = desk.DealerAt(now);
        if (!rival.IsConscious)
        {
            if (!_down && corner != null)
            {
                _log.Msg("Gang: their dealer is beaten");
                desk.DealerBeaten(now);
            }
            _down = true;
            _spotted = null;
            EndSale(desk, false);
            // Long enough to go through his pockets.
            if (!GameApi.AnyPlayer(p => Vector3.Distance(p, rival.Feet) < FarAway)) rival.Leave();
            return;
        }
        _down = false;
        if (rival.CurrentHealth < _health && GameApi.PlayerNear(rival.Feet, FarAway) is { } attacker)
        {
            _log.Msg("Gang: their dealer hits back");
            rival.HitBack(attacker);
        }
        _health = rival.CurrentHealth;
        if (corner is not { } here || rival.IsVisible && rival.IsCalm && _corner != here)
        {
            _spotted = null;
            EndSale(desk, false);
            if (rival.IsCalm) rival.Leave();
            if (!rival.IsVisible) _corner = corner;
            return;
        }
        _corner = here;
        var there = rival.Stand(here);
        GangPockets.Trade(rival.ToS1());
        if (_spotted == null && rival.IsVisible && GameApi.AnyPlayer(p => Vector3.Distance(p, rival.Feet) < Noticed)) _spotted = here;
        if (_buyer != null) Sell(desk, now, rival, there);
        else if (there && desk.SaleReady(now)) Tempt(desk, now, rival, here);
    }

    private int? _corner;
    private float _health;

    private void Tempt(GangDesk desk, int now, RivalNpc rival, int corner)
    {
        // Who has just bought, from anybody, is fine for today: the game's own wait.
        var idle = _patrons.Idle().Where(c => c.AsCustomer is { } customer && customer.TimeSinceLastDealCompleted > Sated)
            .OrderBy(c => Vector3.Distance(c.Position, rival.Feet)).ToList();
        var id = desk.Tempt(idle.Select(c => (c.Look.ClientId, c.Relationship.IsUnlocked ? (double?)c.Relationship.Normalized : null)));
        if (id == null)
        {
            desk.SaleOver(now, false);
            return;
        }
        _buyer = idle.First(c => c.Look.ClientId == id);
        _patrons.Elsewhere = id;
        _patience = Time.time + BuyerSeconds;
        _buyer.LeaveTown();
        _buyer.ToS1().Movement.SetDestination(RivalNpc.InFrontOf(corner));
        _log.Msg($"Gang: {id} goes to their dealer at {GangPlan.Corners[corner]}");
    }

    /// <summary>The client is on the way: whoever stops the dealer, or the client, also stops the sale.</summary>
    private void Sell(GangDesk desk, int now, RivalNpc rival, bool there)
    {
        var buyer = _buyer!;
        if (buyer.gameObject == null || !buyer.IsConscious || buyer.Dialogue.IsDialogueInProgress || !rival.IsCalm || Time.time > _patience)
        {
            EndSale(desk, false);
            return;
        }
        var client = buyer.ToS1();
        if (!there) return;
        if (Vector3.Distance(client.Movement.FootPosition, rival.Feet) > ArmsLength)
        {
            if (!client.Movement.IsMoving) client.Movement.SetDestination(RivalNpc.InFrontOf(_corner!.Value));
            return;
        }
        client.Movement.FaceDirection(rival.Feet - client.Movement.FootPosition, 0.3f);
        client.SetAnimationTrigger_Networked(null, "GrabItem");
        rival.ToS1().SetAnimationTrigger_Networked(null, "GrabItem");
        rival.Dialogue.ShowWorldText(_texts.Get("gang.dealer.sale"), 4f);
        var customer = buyer.AsCustomer!;
        customer.TimeSinceLastDealCompleted = customer.TimeSinceLastDealOffered = 0;
        _log.Msg($"Gang: {buyer.Look.ClientId} bought from their dealer");
        if (buyer.Relationship.IsUnlocked)
        {
            ((IGangOutput)this).Say("sold", new object[] { buyer.Look.Name }, false);
            _spotted = _corner;
        }
        EndSale(desk, true);
    }

    private void EndSale(GangDesk? desk, bool sold)
    {
        if (_buyer == null) return;
        if (_buyer.gameObject != null && _buyer.IsReady) _buyer.Schedule.Enable();
        _buyer = null;
        _patrons.Elsewhere = null;
        desk?.SaleOver(GameApi.Minute, sold);
    }

    /// <summary>What can be said to the boss. On every PC.</summary>
    private void Meet()
    {
        if (BossNpc.Find() is not { IsReady: true } boss) return;
        if (_met != boss.gameObject.Pointer)
        {
            _met = boss.gameObject.Pointer;
            _hello = boss.Greet(_texts.Get("gang.hello"));
            _lastHello = boss.Greet(_texts.Get("gang.duel.hello"));
            _yes = boss.AddChoice(_texts.Get("gang.yes"), () => Answer(true));
            _no = boss.AddChoice(_texts.Get("gang.no"), () => Answer(false));
            _end = boss.AddChoice(_texts.Get("gang.duel.start"), Challenge);
            if (_yes == null || _no == null || _end == null) _log.Warning("Gang: the boss cannot talk");
        }
        var last = Now?.Standing == Standing.Showdown;
        boss.Harden(!last && Now?.Standing != Standing.Beaten);
        if (_hello != null) _hello.ShouldShow = !last;
        if (_lastHello != null) _lastHello.ShouldShow = last;
        Listen(Now is { Waiting: true });
        Journal();
        if (RivalNpc.Find() is not { IsReady: true } rival || _metRival == rival.gameObject.Pointer) return;
        _metRival = rival.gameObject.Pointer;
        rival.Greet(_texts.Get("gang.dealer.hello"));
    }

    private void Listen(bool on)
    {
        var last = Now?.Standing == Standing.Showdown;
        if (_yes != null) _yes.Enabled = on && !last;
        if (_no != null) _no.Enabled = on && !last;
        if (_end != null) _end.Enabled = on && last && Now is { Duel: false };
    }

    private void Journal()
    {
        var news = Now;
        // A guest who has not heard from the host yet knows nothing.
        if (news == null) return;
        var step = news.Standing != Standing.Showdown ? GangQuest.Step.None : news.Duel ? GangQuest.Step.Fight : GangQuest.Step.Go;
        if (_quest.Show(step, news.Standing == Standing.Beaten, key => _texts.Get(key))) GameApi.Notify(_texts.Get("gang.over"));
    }

    private void Challenge()
    {
        if (!_running || Now is not { Waiting: true, Standing: Standing.Showdown, Duel: false }) return;
        Listen(false);
        BossNpc.Find()?.Dialogue.ShowWorldText(_texts.Get("gang.duel.reply"), 5f);
        if (Guest) _session.Send(_session.HostId, MessageType.GangAsk, new GangAsk { Fights = true }.Encode());
        else StartDuel(Il2CppScheduleOne.PlayerScripts.Player.Local);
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
        var text = $"{news.Standing} {news.Influence} {news.Waiting} {news.Tribute} {news.Dealer} {news.Duel} {news.Prize}";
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
            if (ask.Fights) StartDuel(GameApi.PlayerWithId(sender.ToString()));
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

    bool IGangOutput.LeavePrize(int dollars) => dollars <= 0 || DropBox.Tribute.TryPay(dollars);

    void IGangOutput.ClearReplies()
    {
        // Before the first message there is nothing on the phone, and the game would fail.
        if (BossNpc.Find()?.ToS1().MSGConversation is { uiCreated: true } talk) talk.ClearResponses(true);
    }

    void IGangOutput.Weaker(int before, int now)
    {
        _log.Msg($"Gang: influence {before} -> {now}");
        InfluencePopup.Show(_texts.Get("gang.popup"), before, now);
        Announce(before);
    }

    public string Describe()
    {
        var s = GangSave.State;
        return $"{s.Standing}, influence {s.Influence}, {s.Sold} units sold, meet by {s.MeetBy}, tribute {(s.Tribute is { } t ? $"{t.Units} {t.ProductId} by {t.Due}{(t.Late ? " late" : "")}" : $"from {s.NextTribute}")}, ambush from {s.NextAmbush}, theft from {s.NextTheft}, writing from {s.NextWriting}, patrol from {s.NextPatrol} ({string.Join(" ", s.PatrolsBack)}), dealer back {s.DealerBack} sells from {s.NextSale} buyer {_buyer?.Look.ClientId} has {(RivalNpc.Find() is { IsReady: true } rival ? GangPockets.Describe(rival.ToS1()) : "")}, now {GameApi.Minute}; {_crew.Describe()}; {_writer.Describe()}; {_duel.Describe()}";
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
