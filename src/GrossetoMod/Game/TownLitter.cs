using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Trash;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// Rubbish on the streets of Grosseto: pieces of the game, chosen by the game with its own chances, kept in its own list, which
/// sends them to the other players and saves them. Ours are only the places and the moment. Host only.
/// </summary>
internal sealed class TownLitter
{
    /// <summary>At once, or the game would stop for a moment.</summary>
    private const int PerFrame = 6;
    private const float Above = 1.2f, Drop = 0.15f;

    private readonly MelonLogger.Instance _log;
    private readonly int _most;
    private readonly System.Random _random = new();
    private readonly Action _night;
    private readonly Queue<Vector3> _next = new();
    private int _made, _asked;

    public TownLitter(MelonLogger.Instance log, int most) => (_log, _most, _night) = (log, most, () => Fill(false));

    public void Start()
    {
        Stop();
        if (_most == 0) return;
        S1API.GameTime.TimeManager.OnSleepStart += _night;
        if (!LitterSave.State.Begun) Fill(true);
    }

    public void Stop()
    {
        S1API.GameTime.TimeManager.OnSleepStart -= _night;
        _next.Clear();
    }

    public void Update()
    {
        if (_next.Count == 0 || !NetworkSingleton<TrashManager>.InstanceExists) return;
        var manager = NetworkSingleton<TrashManager>.Instance;
        for (var i = 0; i < PerFrame && _next.TryDequeue(out var at); i++)
        {
            // Some streets lie lower, and the squares have steps.
            if (!Physics.Raycast(at + Vector3.up * Above, Vector3.down, out var hit, Above * 2f, 1)) continue;
            manager.CreateTrashItem(manager.GetRandomGeneratableTrashPrefab().ID, hit.point + Vector3.up * Drop, UnityEngine.Random.rotation);
            _made++;
        }
        if (_next.Count == 0) _log.Msg($"Streets of Grosseto: {_made} of {_asked} pieces of rubbish");
    }

    private void Fill(bool first)
    {
        if (GameApi.Role == SessionRole.Client || !NetworkSingleton<TrashManager>.InstanceExists) return;
        var all = NetworkSingleton<TrashManager>.Instance._trashItems;
        var there = new List<System.Numerics.Vector2>();
        for (var i = 0; i < all.Count; i++)
            if (all[i] is { } item && item != null && item.transform.position is var at && TownWorld.IsInside(at) && at.y > TownWorld.Origin.y - 2f) there.Add(new(at.x - TownWorld.Origin.x, at.z - TownWorld.Origin.z));
        var missing = Litter.Missing(_most, there.Count, all.Count, first);
        LitterSave.State.Begun = true;
        foreach (var spot in Litter.Pick(TownPlan.Map.Litter, missing, there, _random)) _next.Enqueue(TownWorld.ToWorld(new(spot.X, 0f, spot.Y)));
        (_made, _asked) = (0, _next.Count);
    }

    /// <summary>
    /// The ground of the town is a sheet, and a cigarette is thinner than the way it falls between two looks of the physics:
    /// one in twenty went through. Whoever puts it there, and also when the save is read.
    /// </summary>
    [HarmonyPatch(typeof(TrashItem), nameof(TrashItem.Initialize))]
    private static class GroundPatch
    {
        private static void Postfix(TrashItem __instance)
        {
            if (TownWorld.IsInside(__instance.transform.position) && __instance.GetComponent<Rigidbody>() is { } body && body != null) body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        }
    }
}
