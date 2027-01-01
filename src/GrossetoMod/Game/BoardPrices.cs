using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The names and prices under the skateboards on the wall: the same papers as in Hyland Point, which are written and not drawn.</summary>
internal static class BoardPrices
{
    private const string Catalog = "Catalog", Shop = "Shred Shack";

    /// <param name="ours">The wall with the boards, see <see cref="Core.Map.Models.BoardCatalog"/>.</param>
    public static void Write(MelonLogger.Instance log, Transform ours)
    {
        // One of them is melted into the map and cannot be measured, the other has nothing written on it.
        var all = Object.FindObjectsOfType<Transform>(true).Where(t => t.name == Catalog).ToList();
        var theirs = all.FirstOrDefault(t => t.parent != null && t.parent.name == Shop);
        if (theirs == null || all.Select(t => TownModels.Measure(t, true)).FirstOrDefault(b => b != null) is not { } room)
        {
            log.Warning("Town: no prices under the skateboards");
            return;
        }
        var middle = new Vector3(room.center.x, room.min.y, room.center.z);
        foreach (var text in theirs.GetComponentsInChildren<TextMeshPro>(true))
        {
            var copy = Object.Instantiate(text.gameObject, ours);
            copy.transform.localPosition = theirs.InverseTransformPoint(text.transform.position) - middle;
            copy.transform.localRotation = Quaternion.Inverse(theirs.rotation) * text.transform.rotation;
            copy.transform.localScale = text.transform.lossyScale;
        }
    }
}
