using GrossetoMod.Core.Police;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Vehicles;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// Who crosses the checkpoint of the day is searched, under the same conditions as at those of Hyland Point. Only
/// players: everybody else goes on their way. Host only.
/// </summary>
internal sealed class CheckpointDuty
{
    private const float LookEvery = 0.2f, Reach = 14f, Pause = 60f;

    private readonly MelonLogger.Instance _log;
    private readonly HashSet<IntPtr> _inside = new();
    private float _next;

    public CheckpointDuty(MelonLogger.Instance log) => _log = log;

    public void Update(int minute, IReadOnlyList<PoliceOfficer> officers)
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + LookEvery;
        var gate = officers.Count == 0 ? null : CheckpointPlan.GateAt(minute);
        if (gate == null || TownPlan.Map.Checkpoints.FirstOrDefault(c => c.Gate == gate) is not { } point)
        {
            _inside.Clear();
            return;
        }
        var players = Player.PlayerList;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null) continue;
            var at = GameApi.PositionOf(player) - TownWorld.Origin;
            if (!point.Stops(new System.Numerics.Vector3(at.x, at.y, at.z))) _inside.Remove(player.Pointer);
            else if (_inside.Add(player.Pointer)) Stop(player, officers);
        }
    }

    private void Stop(Player player, IReadOnlyList<PoliceOfficer> officers)
    {
        var record = player.CrimeData;
        if (record.TimeSinceLastBodySearch < Pause || record.CurrentPursuitLevel != EPursuitLevel.None || NetworkSingleton<CurfewManager>.Instance.IsCurrentlyActive) return;
        var officer = officers.Where(o => o != null && o.isVisible && o.IsConscious && !TownOfficers.IsBusy(o) && Vector3.Distance(o.Movement.FootPosition, GameApi.PositionOf(player)) < Reach)
            .OrderBy(o => Vector3.Distance(o.Movement.FootPosition, GameApi.PositionOf(player))).FirstOrDefault();
        if (officer == null) return;
        if (player.CurrentVehicle is { } thing && thing != null && thing.GetComponent<LandVehicle>() is { } car && car != null) LookInto(car, player, officer);
        else officer.ConductBodySearch(player);
        _log.Msg($"Police: a player is stopped at the checkpoint by {officer.ID}");
    }

    /// <summary>The game's checkpoints hold the car with a bar and look into the boot: here a look has to do.</summary>
    private static void LookInto(LandVehicle car, Player player, PoliceOfficer officer)
    {
        player.CrimeData.ResetBodysearchCooldown();
        if (!HoldsAnything(car))
        {
            officer.DialogueHandler.ShowWorldspaceDialogue("Police/bodysearch_clear");
            return;
        }
        officer.DialogueHandler.ShowWorldspaceDialogue("Police/arrest");
        player.CrimeData.AddCrime(new TransportingIllicitItems());
        player.CrimeData.SetPursuitLevel(EPursuitLevel.Arresting);
        officer.BeginFootPursuit_Networked(player.PlayerCode);
    }

    private static bool HoldsAnything(LandVehicle car)
    {
        if (car.Storage == null) return false;
        var hidden = NetworkSingleton<CheckpointManager>.Instance.WesternCheckpoint.MaxStealthLevel;
        var slots = car.Storage.ItemSlots;
        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i].ItemInstance is not { } item) continue;
            if (item.TryCast<ProductItemInstance>() is { } product)
            {
                if (product.AppliedPackaging == null || product.AppliedPackaging.StealthLevel <= hidden) return true;
            }
            else if (item.Definition.legalStatus != ELegalStatus.Legal) return true;
        }
        return false;
    }
}
