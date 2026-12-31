using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Police;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.VoiceOver;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>An officer of the town who has been running after a player for a while calls two more. Host only.</summary>
internal sealed class PoliceRadio
{
    private const float Heels = 45f;
    private const int Help = 2;

    private sealed class Chase
    {
        public readonly RadioCall Call = new();
        public PoliceOfficer? Caller;
    }

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Dictionary<string, Chase> _chases = new();
    private float _next;

    public PoliceRadio(MelonLogger.Instance log, Localizer texts) => (_log, _texts) = (log, texts);

    public void Forget() => _chases.Clear();

    /// <param name="after">Seconds of chase before the call. 0 for never.</param>
    public void Update(float after)
    {
        if (after <= 0f || Time.time < _next) return;
        _next = Time.time + 0.25f;
        var players = Player.PlayerList;
        for (var i = 0; i < players.Count; i++)
        {
            if (players[i] is not { } player || player == null || player.PlayerCode is not { } code) continue;
            if (!_chases.TryGetValue(code, out var chase)) _chases[code] = chase = new Chase();
            var chased = player.CrimeData.CurrentPursuitLevel >= EPursuitLevel.Arresting && !player.IsArrested && TownWorld.IsInside(GameApi.PositionOf(player));
            if (!chase.Call.Calling) chase.Caller = chased ? Nearest(player) : null;
            switch (chase.Call.Tick(Time.time, chased, chase.Caller != null && IsAfter(chase.Caller, player), after))
            {
                case RadioNews.Starts:
                    chase.Caller!.DialogueHandler.ShowRawWorldspaceText(_texts.Get("police.radio"), RadioCall.Lasts);
                    chase.Caller.ChatterVO?.Play(EVOLineType.PoliceChatter);
                    _log.Msg($"Police: {chase.Caller.ID} calls for help");
                    break;
                case RadioNews.Through:
                    TownOfficers.Radio(player, Help);
                    _log.Msg("Police: the call went through");
                    break;
                case RadioNews.Cut:
                    _log.Msg("Police: the call was cut off");
                    break;
            }
        }
    }

    private static PoliceOfficer? Nearest(Player player)
    {
        PoliceOfficer? best = null;
        var officers = PoliceOfficer.Officers;
        for (var i = 0; i < officers.Count; i++)
            if (officers[i] is { } officer && officer != null && TownOfficers.IsOurs(officer) && IsAfter(officer, player)
                && (best == null || Away(officer, player) < Away(best, player))) best = officer;
        return best;
    }

    private static bool IsAfter(PoliceOfficer officer, Player player) =>
        officer != null && officer.IsConscious && officer.isVisible && !officer.IsInVehicle && officer.PursuitBehaviour.Active
        && officer.PursuitBehaviour.TargetPlayer is { } target && target != null && target.Pointer == player.Pointer && Away(officer, player) < Heels;

    private static float Away(PoliceOfficer officer, Player player) => Vector3.Distance(officer.Movement.FootPosition, GameApi.PositionOf(player));
}
