using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Interaction;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// A "press E" prompt on its own object, together with the collider the player aims at,
/// so it does not matter whether the game looks for it on the collider or on its parents.
/// </summary>
internal static class ReachBox
{
    public static (UsePrompt prompt, BoxCollider box) Add(Transform parent, Vector3 center, Vector3 size, string message, float range, Transform? textPosition, Action onUsed)
    {
        var (layer, trigger) = UsualColliderSetup();
        var reach = new GameObject("GrossetoReach") { layer = layer };
        reach.SetActive(false);
        reach.transform.SetParent(parent, false);
        var box = reach.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        box.isTrigger = trigger;
        var prompt = new UsePrompt(reach, message, range, textPosition, onUsed);
        if (!prompt.Works) throw new InvalidOperationException("the game's prompt component did not start");
        return (prompt, box);
    }

    /// <summary>
    /// S1API builds grid furniture on top of the game's grandfather clock: it hides the clock but leaves
    /// its collider, which covers low objects and gets in the player's way.
    /// </summary>
    public static int RemoveHiddenTemplate(GameObject item)
    {
        var removed = 0;
        foreach (var collider in item.GetComponentsInChildren<Collider>(true))
        {
            var renderer = collider.GetComponent<Renderer>();
            if (collider.isTrigger || renderer == null || renderer.enabled) continue;
            collider.enabled = false;
            removed++;
        }
        return removed;
    }

    /// <summary>Copies the layer and collider kind that most of the game's own interactable objects use.</summary>
    private static (int layer, bool trigger) UsualColliderSetup()
    {
        var mask = Singleton<InteractionManager>.Instance.InteractionMask.value;
        var usual = Object.FindObjectsOfType<InteractableObject>()
            .Select(i => i.GetComponent<Collider>())
            .Where(c => c != null && c.enabled && (mask & (1 << c.gameObject.layer)) != 0)
            .GroupBy(c => (c.gameObject.layer, c.isTrigger))
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();
        return usual?.Key ?? (Enumerable.Range(0, 32).FirstOrDefault(l => (mask & (1 << l)) != 0), false);
    }
}
