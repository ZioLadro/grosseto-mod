using Il2CppFishNet;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.ObjectScripts;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The machines that pay for rubbish: copies of one of the game's, so the hatch, the price of each piece, the cash and the
/// count for the trophy are the game's own, for all the players. The game does not save them, and neither do we.
/// </summary>
internal static class TownRecyclers
{
    private const string Name = "GrossetoMod_Recycler";
    private static GameObject? _shelf;

    /// <summary>On every PC and before anybody appears, after the cash machine: same order everywhere, so the numbers match.</summary>
    public static void Prepare(MelonLogger.Instance log)
    {
        Forget();
        var network = InstanceFinder.NetworkManager;
        var from = Object.FindObjectsOfType<Recycler>(true).Where(r => r.name.StartsWith("Recycler")).OrderBy(r => Melted(r.gameObject)).ThenBy(r => r.name, StringComparer.Ordinal).FirstOrDefault();
        if (network == null || from == null) throw new InvalidOperationException("the game has no recycler to copy");
        _shelf = new GameObject(Name);
        // Nothing on it wakes up.
        _shelf.SetActive(false);
        var model = Object.Instantiate(from.gameObject, _shelf.transform);
        model.name = Name;
        model.SetActive(true);
        Dress(model, from.gameObject);
        var thing = model.GetComponent<NetworkObject>();
        // Not the one standing in the scene, nor part of the network object of the map.
        thing.SceneId = 0;
        thing.IsNested = false;
        thing.ParentNetworkObject = null;
        network.GetPrefabObjects<SinglePrefabObjects>(TownOfficers.Collection, true).AddObject(thing, false);
        if (!InstanceFinder.IsServer) return;
        foreach (var (at, degrees) in TownPlan.Map.Recyclers)
            network.ServerManager.Spawn(network.GetPooledInstantiated(thing, TownWorld.ToWorld(at), Quaternion.Euler(0f, degrees, 0f), true), null, default);
        log.Msg($"Town: {TownPlan.Map.Recyclers.Count} recyclers are there");
    }

    private static bool Far(Transform part) => part.name.Contains("_LOD1") || part.name.Contains("_LOD2");

    /// <summary>How many of its parts are melted into Hyland Point.</summary>
    private static int Melted(GameObject machine) => machine.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.isPartOfStaticBatch && !Far(r.transform));

    /// <summary>What is melted into Hyland Point would be drawn there. The coarse shapes for who is far away always are.</summary>
    private static void Dress(GameObject model, GameObject from)
    {
        // It would turn the coarse ones on again.
        foreach (var group in model.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(group);
        var (ours, theirs) = (model.GetComponentsInChildren<MeshRenderer>(true), from.GetComponentsInChildren<MeshRenderer>(true));
        for (var i = 0; i < ours.Length; i++)
        {
            if (Far(ours[i].transform)) ours[i].enabled = false;
            else if (theirs[i].isPartOfStaticBatch && theirs[i].enabled)
            {
                ours[i].enabled = false;
                var made = new GameObject("Shape");
                made.transform.SetParent(ours[i].transform, false);
                made.AddComponent<MeshFilter>().sharedMesh = MeltedMesh.Copy(theirs[i], "GrossetoRecycler");
                made.AddComponent<MeshRenderer>().sharedMaterials = theirs[i].sharedMaterials;
            }
        }
    }

    /// <summary>The world is gone, and the machines with it.</summary>
    public static void Forget()
    {
        if (_shelf != null) Object.Destroy(_shelf);
        _shelf = null;
    }
}
