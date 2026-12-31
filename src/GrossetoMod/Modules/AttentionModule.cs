using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Sting;
using GrossetoMod.Game;
using HarmonyLib;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.Noise;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// How much the player's places in Grosseto are talked about: officers in front of the door, then raids. The host counts and
/// decides; the others tell it about their shots and see the same page on the laptop.
/// </summary>
internal sealed class AttentionModule : IGameModule
{
    private const float TickSeconds = 1f, AskEvery = 5f;
    /// <summary>Metres from the door.</summary>
    private const float ShotsWithin = 60f, ChaseWithin = 25f;
    private const int SignsShown = 3;

    private static AttentionModule? _running;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly StingModule _sting;
    private readonly System.Random _random = new();
    private readonly Dictionary<string, Band> _bands = new();
    private AttentionDesk? _desk;
    private float _nextTick;

    public AttentionModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, StingModule sting)
    {
        (_log, _texts, _config, _session, _sting) = (log, texts, config, session, sting);
        sting.Raided += code => _desk?.Raided(code);
        session.Received += Receive;
    }

    public ModuleId Id => ModuleId.Attention;

    /// <summary>What the laptop shows. Null while the module is off, or before the host has answered.</summary>
    public AttentionNews? News { get; private set; }

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>For the officers: the doors to stand in front of now.</summary>
    public static IReadOnlyList<string> Watched(int minute) =>
        _running?._desk?.Watched(minute, Owned().Select(p => p.Code).ToList()) ?? Array.Empty<string>();

    public void OnStart()
    {
        _running = this;
        _nextTick = 0f;
        _bands.Clear();
        News = null;
        if (Guest)
        {
            _log.Msg("Module Attention: started, the host counts");
            return;
        }
        _desk = new AttentionDesk(AttentionSave.State, _config.AttentionPercent, _random.Next)
        {
            RaidAllowed = minute => _sting.Desk?.RaidAllowed(minute) == true,
            Raid = Plan,
        };
        PartnerPatches.UnitsSold += Sold;
        _log.Msg("Module Attention: started. " + Describe());
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextTick) return;
        if (Guest)
        {
            _nextTick = Time.unscaledTime + AskEvery;
            _session.Send(_session.HostId, MessageType.AttentionAsk, new AttentionAsk().Encode());
            return;
        }
        _nextTick = Time.unscaledTime + TickSeconds;
        // A desk of its own is made whenever that module starts.
        if (_sting.Desk is { } sting) sting.LeastDays = AttentionDesk.DaysBetweenRaids;
        var owned = Owned();
        WatchChases(owned);
        _desk!.Tick(GameApi.Minute, owned.Select(p => p.Code).ToList());
        Tell(new AttentionNews
        {
            Places = owned.Select(p => new PlaceNews
            {
                Code = p.Code, Name = p.Name, Level = (int)_desk.LevelOf(p.Code), Signs = _desk.SignsOf(p.Code).Take(SignsShown).ToList(),
            }).ToList(),
        });
    }

    public void OnStop()
    {
        if (_running == this) _running = null;
        PartnerPatches.UnitsSold -= Sold;
        if (_sting.Desk is { } sting) sting.LeastDays = 0;
        _desk = null;
        News = null;
        _log.Msg("Module Attention: stopped");
    }

    public string Describe() => _desk == null ? "" : string.Join(", ", AttentionSave.State.Places.Select(p => $"{p.Key} {p.Value.Level:0.0}"));

    private static List<(string Code, string Name, Vector3 Door)> Owned() => GameApi.OwnedPlaces()
        .Select(p => (Code: p.PropertyCode, Name: p.PropertyName, Door: EstateProperty.DoorOf(p.PropertyCode)))
        .Where(p => p.Door != null).Select(p => (p.Code, p.Name, p.Door!.Value)).ToList();

    private void Plan(string code, int minute, IReadOnlyList<Cause> causes)
    {
        var name = Owned().First(p => p.Code == code).Name;
        _sting.Desk!.PlanRaid(new Core.Clients.Place(code, name), minute, causes);
        // The hour stays out of the log: a player may be reading it.
        _log.Msg($"Attention: the police have decided about {code}");
    }

    private void Sold(string client, int units, bool heroin)
    {
        if (_desk == null || HomeDeals.PlaceOf(ClientNpc.Find(client)?.AsCustomer) is not { } code || !EstateProperty.IsOurs(code)) return;
        var seen = ClientNpc.Find(client) is { } npc && TownOfficers.Sees(npc.Position);
        _desk.Sold(code, GameApi.Minute, seen, heroin);
        _log.Msg($"Attention: a sale{(heroin ? " of heroin" : "")} at {code}{(seen ? " under the eyes of an officer" : "")}, now {_desk.LevelOf(code):0.0}");
    }

    private void Shot(Vector3 at)
    {
        if (_desk == null || !TownWorld.IsInside(at)) return;
        foreach (var place in Owned().Where(p => Vector3.Distance(p.Door, at) < ShotsWithin))
            if (_desk.Notice(place.Code, Cause.Shots, GameApi.Minute)) _log.Msg($"Attention: shots near {place.Code}, now {_desk.LevelOf(place.Code):0.0}");
    }

    private void WatchChases(List<(string Code, string Name, Vector3 Door)> owned)
    {
        var players = Player.PlayerList;
        for (var i = 0; i < players.Count; i++)
        {
            if (players[i] is not { } player || player == null || player.CrimeData.CurrentPursuitLevel < EPursuitLevel.Arresting) continue;
            foreach (var place in owned.Where(p => Vector3.Distance(p.Door, GameApi.PositionOf(player)) < ChaseWithin))
                if (_desk!.Notice(place.Code, Cause.Chase, GameApi.Minute)) _log.Msg($"Attention: a chase near {place.Code}, now {_desk.LevelOf(place.Code):0.0}");
        }
    }

    /// <summary>On every PC: the page of the laptop, and a word when things get worse.</summary>
    private void Tell(AttentionNews news)
    {
        var first = News == null;
        News = news;
        foreach (var place in news.Places)
        {
            var band = AttentionDesk.BandOf(place.Level);
            var before = _bands.TryGetValue(place.Code, out var known) ? known : first ? band : Band.Quiet;
            _bands[place.Code] = band;
            if (band > before) GameApi.Notify(_texts.Get("attention.now" + band, place.Name));
        }
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (_running != this) return;
        if (type == MessageType.Attention && Guest && sender == _session.HostId && AttentionNews.TryDecode(payload, out var news)) Tell(news);
        else if (type == MessageType.AttentionAsk && _desk != null && AttentionAsk.TryDecode(payload, out var ask))
        {
            if (ask.Shot is { } shot) Shot(new Vector3(shot[0], shot[1], shot[2]));
            else if (News != null) _session.Send(sender, MessageType.Attention, News.Encode());
        }
    }

    /// <summary>The game makes this noise only on the PC of whoever fires.</summary>
    [HarmonyPatch(typeof(NoiseUtility), nameof(NoiseUtility.EmitNoise))]
    private static class Shots
    {
        private static void Postfix(Vector3 origin, ENoiseType type)
        {
            if (type != ENoiseType.Gunshot || _running is not { } attention) return;
            if (!Guest) attention.Shot(origin);
            else if (TownWorld.IsInside(origin)) attention._session.Send(attention._session.HostId, MessageType.AttentionAsk, new AttentionAsk { Shot = new[] { origin.x, origin.y, origin.z } }.Encode());
        }
    }
}
