using Il2Cpp;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The seagulls of Hyland Point over the roofs of Grosseto: copies of the game's own flock, with its birds, its way of flying
/// and its cries. Each PC has its own, as in the game, and they rest while the player is elsewhere.
/// </summary>
internal static class TownGulls
{
    /// <summary>Where the flocks wander: over the square, the Fortezza and the southern walls.</summary>
    private static readonly Vector3[] Over = { new(0f, 0f, 10f), new(110f, 0f, 110f), new(-20f, 0f, 150f), new(60f, 0f, 20f) };
    public static int Most => Over.Length;
    /// <summary>Above the houses and below the tops of the towers.</summary>
    private const float High = 24f, UpAndDown = 4f, Wide = 70f;

    public static void Release(MelonLogger.Instance log, Transform town, int flocks)
    {
        if (flocks == 0) return;
        var from = Resources.FindObjectsOfTypeAll<FlockController>().FirstOrDefault(f => f.gameObject.scene.IsValid() && f._childPrefab != null && f._childPrefab.name.Contains("Seagull"));
        if (from == null)
        {
            log.Warning("The game has no seagulls: none over Grosseto");
            return;
        }
        for (var i = 0; i < flocks; i++)
        {
            // Nothing wakes up until the flock is empty and in its place.
            var holder = new GameObject("GrossetoMod_Gulls");
            holder.SetActive(false);
            holder.transform.SetParent(town, false);
            holder.transform.localPosition = Over[i] + Vector3.up * High;
            var flock = Object.Instantiate(from.gameObject, holder.transform).GetComponent<FlockController>();
            flock.transform.localPosition = Vector3.zero;
            // The copy came with the birds that are flying there now.
            foreach (var bird in flock.GetComponentsInChildren<FlockChild>(true)) Object.DestroyImmediate(bird.gameObject);
            flock._roamers = new Il2CppSystem.Collections.Generic.List<FlockChild>();
            flock._activeChildren = 0f;
            flock._positionSphere = flock._positionSphereDepth = Wide;
            flock._positionSphereHeight = UpAndDown;
            holder.SetActive(true);
        }
        log.Msg($"Town: {flocks} flocks of {from._childAmount} seagulls");
    }
}
