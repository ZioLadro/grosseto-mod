using GrossetoMod.Core.Map;
using Il2CppScheduleOne.Map;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The ladders up to the roofs: copies of one of the game's, which make it taller or shorter in the same way. Climbing, its
/// speed and its noise are the game's. Nobody else uses them: up there the people of the game find no way.
/// </summary>
internal static class TownLadders
{
    /// <summary>The iron one of the houses; the yellow ones belong to the canals.</summary>
    private const string Piece = "SM_Ladder";

    public static void Raise(MelonLogger.Instance log, Transform town, IReadOnlyList<RoofLadder> ladders)
    {
        var from = Object.FindObjectsOfType<Ladder>(true).Where(l => l.OffMeshLink != null && l.transform.Find(Piece) is { } p && !p.GetComponent<MeshRenderer>().isPartOfStaticBatch)
            .OrderBy(l => l.transform.parent == null ? "" : l.transform.parent.name, StringComparer.Ordinal).FirstOrDefault();
        if (from == null)
        {
            log.Warning("Town: the game has no ladder to copy, no way up to the roofs");
            return;
        }
        var usual = from.GetComponent<BoxCollider>().size.y;
        var shelf = new GameObject("GrossetoMod_Ladders");
        shelf.SetActive(false);
        shelf.transform.SetParent(town, false);
        foreach (var (foot, degrees, height) in ladders)
        {
            var made = Object.Instantiate(from.gameObject, shelf.transform);
            made.name = "Ladder";
            // It looks at the wall, and its corner is the one on the left.
            var turn = Quaternion.Euler(0f, degrees + 180f, 0f);
            made.transform.localRotation = turn;
            made.transform.localPosition = new Vector3(foot.X, foot.Y, foot.Z) - turn * Vector3.right * (Ladders.Wide / 2f);
            foreach (var link in made.GetComponentsInChildren<OffMeshLink>(true)) Object.DestroyImmediate(link);
            var box = made.GetComponent<BoxCollider>();
            box.size = new Vector3(box.size.x, height, box.size.z);
            box.center = new Vector3(box.center.x, height / 2f, box.center.z);
            var piece = made.transform.Find(Piece);
            var size = piece.localScale;
            // The piece lies on its back.
            piece.localScale = new Vector3(size.x, size.y, size.z * height / usual);
            if (piece.GetComponent<LODGroup>() is { } group) Object.DestroyImmediate(group);
            made.SetActive(true);
        }
        shelf.SetActive(true);
        log.Msg($"Town: {ladders.Count} ladders up to the roofs");
    }
}
