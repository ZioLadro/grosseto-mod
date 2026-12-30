using GrossetoMod.Core.Graffiti;
using HarmonyLib;
using Il2CppFishNet;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Graffiti;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Persistence.Datas;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The walls of Grosseto that can be painted: copies of the game's own, in its own list and with its own save. They are
/// there from the moment the world opens, whatever is switched off, or the next save would lose the drawings.
/// </summary>
internal static class TownWalls
{
    private static readonly List<NetworkObject> Models = new();
    private static readonly Dictionary<PaintWall, WorldSpraySurface> Known = new();
    private static GameObject? _shelf;
    private static float _nextLook;

    /// <summary>On every PC and before anybody appears, after the cash machine: same order everywhere, so the numbers match.</summary>
    public static void Prepare(MelonLogger.Instance log)
    {
        Forget();
        var network = InstanceFinder.NetworkManager;
        WorldSpraySurface? from = null;
        foreach (var wall in Object.FindObjectsOfType<WorldSpraySurface>(true))
            if (PaintWalls.Find(wall.BakedGUID) == null && (from == null || string.CompareOrdinal(wall.BakedGUID, from.BakedGUID) < 0)) from = wall;
        if (network == null || from == null) throw new InvalidOperationException("the game has no wall to copy");
        _shelf = new GameObject("GrossetoMod_Walls");
        // Nothing on it wakes up.
        _shelf.SetActive(false);
        var collection = network.GetPrefabObjects<SinglePrefabObjects>(TownOfficers.Collection, true);
        foreach (var wall in PaintWalls.All)
        {
            var model = Object.Instantiate(from.gameObject, _shelf.transform);
            model.name = "GrossetoMod_Wall_" + wall.Key;
            model.SetActive(true);
            var surface = model.GetComponent<WorldSpraySurface>();
            surface.BakedGUID = wall.Guid;
            surface.Width = wall.Width;
            surface.Height = wall.Height;
            // The Benzies stay in Hyland Point.
            surface.CanBeSprayedByNPCs = false;
            surface.BottomLeftPoint.localPosition = new Vector3(wall.Width, -wall.Height, 0f) * (PaintWall.PointSize / 2f) + Vector3.forward * 0.01f;
            var thing = model.GetComponent<NetworkObject>();
            // Not the one standing in the scene, nor part of the network object of the map.
            thing.SceneId = 0;
            thing.IsNested = false;
            thing.ParentNetworkObject = null;
            collection.AddObject(thing, false);
            Models.Add(thing);
        }
        if (!InstanceFinder.IsServer) return;
        for (var i = 0; i < Models.Count; i++)
        {
            var wall = PaintWalls.All[i];
            var made = network.GetPooledInstantiated(Models[i], TownWorld.ToWorld(wall.Middle), Quaternion.Euler(0f, wall.Degrees, 0f), true);
            network.ServerManager.Spawn(made, null, default);
        }
        log.Msg($"Town: {Models.Count} walls to paint");
    }

    /// <summary>The world is gone, and the walls with it.</summary>
    public static void Forget()
    {
        Models.Clear();
        Known.Clear();
        _nextLook = 0f;
        if (_shelf != null) Object.Destroy(_shelf);
        _shelf = null;
    }

    /// <summary>For a guest they arrive when the host sends them.</summary>
    public static IReadOnlyDictionary<PaintWall, WorldSpraySurface> All
    {
        get
        {
            if (Known.Count == PaintWalls.All.Count && Known.Values.All(s => s != null) || Time.unscaledTime < _nextLook || !NetworkSingleton<GraffitiManager>.InstanceExists) return Known;
            _nextLook = Time.unscaledTime + 2f;
            Known.Clear();
            var walls = NetworkSingleton<GraffitiManager>.Instance.WorldSpraySurfaces;
            for (var i = 0; i < walls.Count; i++)
                if (walls[i] is { } surface && surface != null && PaintWalls.Find(surface.BakedGUID) is { } wall) Known[wall] = surface;
            return Known;
        }
    }

    private static bool IsOurs(WorldSpraySurface surface) => PaintWalls.Find(surface.BakedGUID) != null;

    /// <summary>The town is outside every region, and the game would complain. The rest is what the game does.</summary>
    [HarmonyPatch(typeof(WorldSpraySurface), nameof(WorldSpraySurface.Start))]
    private static class StartPatch
    {
        private static bool Prefix(WorldSpraySurface __instance)
        {
            if (!IsOurs(__instance)) return true;
            __instance.Region = (EMapRegion)(int)ClientBook.Region.Value;
            var all = NetworkSingleton<GraffitiManager>.Instance.WorldSpraySurfaces;
            all.Remove(__instance);
            all.Add(__instance);
            return false;
        }
    }

    /// <summary>The game writes the drawing but forgets that the wall has already been rewarded, and every reload would pay again.</summary>
    [HarmonyPatch(typeof(WorldSpraySurface), nameof(WorldSpraySurface.GetSaveData))]
    private static class SavePatch
    {
        private static void Postfix(WorldSpraySurface __instance, WorldSpraySurfaceData __result)
        {
            if (__result != null && IsOurs(__instance)) __result.HasDrawingBeenFinalized = __instance.HasEverBeenMarkedByPlayer;
        }
    }

    /// <summary>
    /// The same reward for the first drawing, but the war with the Benzies has nothing to do with Grosseto. And the Steam
    /// achievement for painted walls counts only those of Hyland Point: ours leave the list while the game counts.
    /// </summary>
    [HarmonyPatch(typeof(WorldSpraySurface), nameof(WorldSpraySurface.OnEditingFinished))]
    private static class FinishPatch
    {
        private static bool Prefix(WorldSpraySurface __instance, out List<WorldSpraySurface>? __state)
        {
            __state = null;
            if (IsOurs(__instance))
            {
                __instance.SetCurrentEditor_Server(null);
                if (__instance.DrawingStrokeCount == 0 || __instance.HasEverBeenMarkedByPlayer) return false;
                __instance.MarkDrawingFinalized();
                NetworkSingleton<LevelManager>.Instance.AddXP(PaintWalls.Xp);
                return false;
            }
            if (!NetworkSingleton<GraffitiManager>.InstanceExists) return true;
            var all = NetworkSingleton<GraffitiManager>.Instance.WorldSpraySurfaces;
            __state = new List<WorldSpraySurface>();
            for (var i = all.Count - 1; i >= 0; i--)
                if (all[i] is { } wall && wall != null && IsOurs(wall))
                {
                    __state.Add(wall);
                    all.RemoveAt(i);
                }
            return true;
        }

        private static void Finalizer(List<WorldSpraySurface>? __state)
        {
            if (__state == null) return;
            foreach (var wall in __state) NetworkSingleton<GraffitiManager>.Instance.WorldSpraySurfaces.Add(wall);
        }
    }
}
