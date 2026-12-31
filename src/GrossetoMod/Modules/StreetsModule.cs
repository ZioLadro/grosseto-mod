using GrossetoMod.Core.Damage;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Combat;
using Il2CppScheduleOne.Core.Audio;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Vision;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The streets feel the blows: bullet holes, things that move, hydrants that burst, shop windows that shatter. The host
/// keeps the list of what is broken; when everybody sleeps the town is mended, like the machines of the game.
/// </summary>
internal sealed class StreetsModule : IGameModule
{
    private const float AskEvery = 5f, LookEvery = 1f;

    private readonly MelonLogger.Instance _log;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly MapModule _map;
    private readonly Action _mend;
    private StreetDamage? _damage;
    private BulletMarks? _marks;
    private LooseThings? _loose;
    private StreetGlass? _glass;
    private BurstHydrants? _hydrants;
    private AudioClip? _crash;
    private bool _started, _told;
    private float _nextAsk, _nextLook;

    public StreetsModule(MelonLogger.Instance log, ModConfig config, Session session, MapModule map)
    {
        (_log, _config, _session, _map, _mend) = (log, config, session, map, Mend);
        session.Received += Receive;
    }

    public ModuleId Id => ModuleId.Streets;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    public void OnStart()
    {
        _started = true;
        _told = false;
        S1API.GameTime.TimeManager.OnSleepStart += _mend;
        _log.Msg("Module Streets: started");
    }

    public void OnUpdate()
    {
        if (_map.Streets is not { } town)
        {
            if (_damage != null) Forget();
            return;
        }
        if (_damage == null) Prepare(town.Root, town.Movables);
        _glass!.Update();
        _hydrants!.Update();
        if (Time.unscaledTime >= _nextLook)
        {
            _nextLook = Time.unscaledTime + LookEvery;
            _loose!.Look();
        }
        if (!Guest || _told || Time.unscaledTime < _nextAsk) return;
        _nextAsk = Time.unscaledTime + AskEvery;
        _session.Send(_session.HostId, MessageType.StreetAsk, new StreetAsk().Encode());
    }

    public void OnStop()
    {
        _started = false;
        S1API.GameTime.TimeManager.OnSleepStart -= _mend;
        Forget();
        _log.Msg("Module Streets: stopped");
    }

    public string Describe() => _damage == null ? "no town yet" : $"{_glass!.Count} panes, {_hydrants!.Count} hydrants, {_loose!.Count} loose things; broken: {string.Join(", ", _damage.Broken.Select(b => $"{b.Kind} {b.Index}"))}; moved: {_loose.Moved().Count}; bullet holes: {_marks!.Count}";

    private void Prepare(Transform root, IReadOnlyList<TownWorld.Movable> movables)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var panes = TownPlan.Map.Panes;
        _loose = new LooseThings(_log, movables);
        _glass = new StreetGlass(root, panes, (index, impact) =>
        {
            var (x, y) = _glass!.On(index, impact.HitPoint);
            Hit(new Break(Breakable.Pane, index, x, y), impact);
        });
        _hydrants = new BurstHydrants(_log, root, movables, _config.HydrantSeconds, (index, impact) => Hit(new Break(Breakable.Hydrant, index, 0f, 0f), impact));
        _marks = new BulletMarks(_log, root, _config.BulletHoles);
        _damage = new StreetDamage(panes.Count, _hydrants.Count);
        _crash = Resources.FindObjectsOfTypeAll<AudioClip>().FirstOrDefault(c => c != null && c.name == "Car_Medium_Light_Smash_Glass_01");
        _log.Msg($"Streets: {Describe()} ({clock.ElapsedMilliseconds} ms)");
    }

    private void Forget()
    {
        _marks?.Discard();
        _glass?.Discard();
        _hydrants?.Discard();
        _loose?.Discard();
        (_damage, _marks, _glass, _hydrants, _loose, _told) = (null, null, null, null, null, false);
    }

    /// <summary>The same rule as the cash machines of the game, and the same crime.</summary>
    private void Hit(Break what, Impact impact)
    {
        if (_damage == null || _damage.IsBroken(what.Kind, what.Index)) return;
        if (impact.ImpactForce < StreetDamage.ForceToBreak && impact.ImpactType != EImpactType.Bullet) return;
        var me = Player.Local;
        if (me != null && impact.ImpactSource != null && impact.ImpactSource == me.NetworkObject)
        {
            me.VisualState.ApplyState("vandalism", EVisualState.Vandalizing);
            me.VisualState.RemoveState("vandalism", 2f);
        }
        if (!Show(what, true)) return;
        if (Guest) _session.Send(_session.HostId, MessageType.StreetAsk, new StreetAsk { Broke = what }.Encode());
        else Tell();
    }

    private bool Show(Break what, bool now)
    {
        if (_damage == null || !_damage.Add(what)) return false;
        if (what.Kind == Breakable.Hydrant)
        {
            _hydrants!.Break(what.Index, now);
            if (now) Sound(EImpactSound.HollowMetal, _hydrants.At(what.Index) + Vector3.up * 0.5f);
            return true;
        }
        _glass!.Break(what, now);
        if (!now) return true;
        var at = _glass.Middle(what.Index);
        Sound(EImpactSound.Glass, at);
        if (_crash != null) AudioSource.PlayClipAtPoint(_crash, at, 0.7f * GameApi.MasterVolume);
        return true;
    }

    private static void Sound(EImpactSound kind, Vector3 at)
    {
        if (Singleton<SFXManager>.InstanceExists) Singleton<SFXManager>.Instance.PlayImpactSound(kind, at, 100f);
    }

    private void Mend()
    {
        if (_damage == null) return;
        var before = Describe();
        _damage.Mend();
        _glass!.Mend();
        _hydrants!.Mend();
        _loose!.Mend();
        _marks!.Clean();
        _log.Msg($"Streets: mended for tomorrow. Before: {before}");
        if (!Guest) Tell();
    }

    private void Tell()
    {
        if (_session.HasReadyPeers) _session.SendToAll(MessageType.StreetNews, new StreetNews { Broken = _damage!.Broken.ToList() }.Encode());
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_started || _damage == null) return;
        if (type == MessageType.StreetAsk && !Guest && StreetAsk.TryDecode(payload, out var ask))
        {
            if (ask.Broke is { } broke)
            {
                if (Show(broke, true)) Tell();
                return;
            }
            _session.Send(sender, MessageType.StreetNews, new StreetNews { Broken = _damage.Broken.ToList(), Moved = _loose!.Moved() }.Encode());
        }
        else if (type == MessageType.StreetNews && Guest && sender == _session.HostId && StreetNews.TryDecode(payload, out var news))
        {
            // The first news is about what happened before us: nothing flies any more.
            foreach (var broken in news.Broken) Show(broken, _told);
            _loose!.Follow(news.Moved);
            _told = true;
        }
    }
}
