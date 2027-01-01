using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Game;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>The police of Grosseto: officers on foot and cars, moved by the host, and the way out of the station after an arrest, on every PC.</summary>
internal sealed class PoliceModule : IGameModule
{
    /// <summary>The game has its own place for who is let out, and takes a moment to get there.</summary>
    private const float ReleaseSeconds = 1.5f, Moved = 2f;

    private readonly MelonLogger.Instance _log;
    private readonly ModConfig _config;
    private readonly TownOfficers _officers;
    private readonly TownCars _cars;
    private readonly PoliceRadio _radio;
    private bool _started, _arrestedHere;
    private float _releasedAt;
    private Vector3 _arrestedAt;

    public PoliceModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        _log = log;
        _config = config;
        _officers = new TownOfficers(log);
        _cars = new TownCars(log);
        _radio = new PoliceRadio(log, texts);
    }

    public ModuleId Id => ModuleId.Police;

    public bool Open => _started;

    public void OnStart()
    {
        _started = true;
        _arrestedHere = false;
        if (GameApi.Role != SessionRole.Client)
        {
            _officers.Start(_config.TownOfficers, _config.CurfewGuards, _config.CheckpointOfficers, _config.CurfewOfficers);
            _cars.Start(_config.TownCars);
        }
        _log.Msg("Module Police: started");
    }

    public void OnUpdate()
    {
        TownOfficers.CheckedGate = _config.CheckpointOfficers > 0 ? CheckpointPlan.GateAt(GameApi.Minute) : null;
        if (GameApi.Role != SessionRole.Client)
        {
            _officers.Update(GameApi.Minute);
            _cars.Update(GameApi.Minute);
            _radio.Update(_config.PoliceRadioSeconds);
        }
        WatchArrest();
    }

    public void OnStop()
    {
        _started = false;
        TownOfficers.CheckedGate = null;
        _radio.Forget();
        _cars.Stop();
        _officers.Stop();
        _log.Msg("Module Police: stopped");
    }

    public string Describe() => _officers.Describe() + " | " + _cars.Describe();

    /// <summary>
    /// Who is arrested in Grosseto is let out in Grosseto. The game puts the player at the station of Hyland Point or,
    /// under curfew, into a house of theirs: ours comes right after, behind the notice of the fine.
    /// </summary>
    private void WatchArrest()
    {
        if (Player.Local.IsArrested)
        {
            if (!_arrestedHere) _arrestedHere = TownWorld.IsInside(GameApi.PlayerPosition);
            _releasedAt = 0f;
            _arrestedAt = GameApi.PlayerPosition;
            return;
        }
        if (!_arrestedHere) return;
        if (_releasedAt == 0f) _releasedAt = Time.unscaledTime;
        if (Vector3.Distance(GameApi.PlayerPosition, _arrestedAt) < Moved && Time.unscaledTime < _releasedAt + ReleaseSeconds) return;
        _arrestedHere = false;
        if (TownPlan.Map.Station is not { } station) return;
        GameApi.TeleportPlayer(TownWorld.ToWorld(station.Arrival) + Vector3.up * 0.1f, station.Degrees);
        _log.Msg("Police: let out in front of the station of Grosseto");
    }
}
