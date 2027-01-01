using GrossetoMod.Core.Gang;
using Il2CppFishNet;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.Core.Avatar;
using Il2CppScheduleOne.DevUtilities;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The men who walk the walls. The game has five thugs for everything: these are copies of them, never part of its pool,
/// so the cartel of Hyland Point has as many as before. They keep the name of the others also in the save, where the game
/// looks for nobody else.
/// </summary>
internal static class GangMen
{
    private const float SettleSeconds = 4f;

    private static readonly List<NetworkObject> Models = new();
    private static readonly List<CartelGoon> Men = new();
    private static float _readyAt;

    /// <summary>The models, on every PC, right after the police cars.</summary>
    public static void Prepare(MelonLogger.Instance log, PrefabObjects collection, Transform shelf)
    {
        var from = NetworkSingleton<Cartel>.InstanceExists && NetworkSingleton<Cartel>.Instance.GoonPool is { } pool && pool != null ? pool.goons.FirstOrDefault(g => g != null) : null;
        if (from == null)
        {
            log.Warning("Town: the game has no thug to copy");
            return;
        }
        for (var i = 0; i < GangPlan.PatrolMen; i++)
        {
            var model = Object.Instantiate(from.gameObject, shelf);
            model.name = $"GrossetoMod_Maremmano{i + 1}";
            model.SetActive(true);
            TownOfficers.Undress(model);
            // Theirs is hidden between two jobs, and the game looks for the body only among what is on.
            model.GetComponentInChildren<Il2CppScheduleOne.AvatarFramework.Avatar>(true).gameObject.SetActive(true);
            foreach (var ability in model.GetComponentsInChildren<Il2CppScheduleOne.NPCs.Behaviour.Behaviour>(true)) ability.gameObject.SetActive(true);
            model.GetComponent<CartelGoon>().BakedGUID = $"6f1b1a52-7c1e-4d0b-9a37-{100 + i:000000000000}";
            var thing = model.GetComponent<NetworkObject>();
            thing.SceneId = 0;
            collection.AddObject(thing, false);
            Models.Add(thing);
        }
        log.Msg($"Town: {Models.Count} Maremmani can be called");
    }

    public static void Forget()
    {
        Models.Clear();
        Men.Clear();
    }

    /// <summary>Those of one patrol, if they are all there and not out. Host only. The first time it takes a moment: they have to wake up.</summary>
    public static IReadOnlyList<CartelGoon> Of(int patrol)
    {
        if (Men.Count == 0 && Models.Count > 0)
        {
            var network = InstanceFinder.NetworkManager;
            var at = TownWorld.ToWorld(TownPlan.Map.Places.First(p => p.Name == GangPlan.Rounds[0]).At);
            foreach (var model in Models)
            {
                var made = network.GetPooledInstantiated(model, at, Quaternion.identity, true);
                network.ServerManager.Spawn(made, null, default);
                Men.Add(made.GetComponent<CartelGoon>());
            }
            _readyAt = Time.unscaledTime + SettleSeconds;
        }
        if (Time.unscaledTime < _readyAt) return Array.Empty<CartelGoon>();
        var men = Men.Skip(GangPlan.FirstOf(patrol)).Take(GangPlan.SizeOf(patrol)).ToList();
        return men.All(m => m != null && m.IsSpawned && !m.IsGoonSpawned) ? men : Array.Empty<CartelGoon>();
    }
}
