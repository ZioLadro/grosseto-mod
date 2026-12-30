using GrossetoMod.Core.Map;
using Il2CppFishNet;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.Money;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The cash machine of Piazza Dante: a copy of one of the game's, so screen, weekly limit, damage and saving are the
/// game's own. The limit is one for all the machines.
/// </summary>
internal static class TownAtm
{
    private const string Id = "6f1b1a52-7c1e-4d0b-9a36-000000000500";
    private const float LookEvery = 2f;
    private static float _nextLook;
    private static GameObject? _shelf;
    private static ATM? _machine;
    private static Mesh? _case;

    /// <summary>On every PC and before anybody appears, after the dead drops: same order everywhere, so the numbers match.</summary>
    public static void Prepare(MelonLogger.Instance log)
    {
        Forget();
        var network = InstanceFinder.NetworkManager;
        ATM? from = null;
        foreach (var atm in Object.FindObjectsOfType<ATM>(true))
            if (from == null || string.CompareOrdinal(atm.BakedGUID, from.BakedGUID) < 0) from = atm;
        if (network == null || from == null) throw new InvalidOperationException("the game has no cash machine to copy");
        _shelf = new GameObject("GrossetoMod_Atm");
        // Nothing on it wakes up.
        _shelf.SetActive(false);
        var model = Object.Instantiate(from.gameObject, _shelf.transform);
        model.name = "GrossetoMod_Atm";
        model.SetActive(true);
        Dress(model, from.gameObject);
        model.GetComponent<ATM>().BakedGUID = Id;
        var thing = model.GetComponent<NetworkObject>();
        // Not the one standing in the scene, nor part of the network object of the map.
        thing.SceneId = 0;
        thing.IsNested = false;
        thing.ParentNetworkObject = null;
        network.GetPrefabObjects<SinglePrefabObjects>(TownOfficers.Collection, true).AddObject(thing, false);
        if (!InstanceFinder.IsServer) return;
        var made = network.GetPooledInstantiated(thing, TownWorld.ToWorld(PiazzaDante.Atm), Quaternion.Euler(0f, PiazzaDante.AtmDegrees, 0f), true);
        network.ServerManager.Spawn(made, null, default);
        log.Msg("Town: the cash machine is there");
    }

    /// <summary>The case of the game's machines is melted into Hyland Point and would be drawn there.</summary>
    private static void Dress(GameObject model, GameObject from)
    {
        const string Case = "atm (1)/Base_LOD0";
        var old = model.transform.Find(Case).GetComponent<MeshRenderer>();
        _case ??= MeltedMesh.Copy(from.transform.Find(Case).GetComponent<MeshRenderer>(), "GrossetoAtm");
        // The group would turn the old ones on again.
        Object.DestroyImmediate(model.transform.Find("atm (1)").GetComponent<LODGroup>());
        foreach (var part in new[] { "Base_LOD0", "Base_LOD1", "Base_LOD2" }) model.transform.Find("atm (1)/" + part).GetComponent<MeshRenderer>().enabled = false;
        var made = new GameObject("Case");
        made.transform.SetParent(old.transform, false);
        made.AddComponent<MeshFilter>().sharedMesh = _case;
        made.AddComponent<MeshRenderer>().sharedMaterials = old.sharedMaterials;
    }

    /// <summary>It stays in the world, or the next save would forget it: out of service it only shrinks to nothing on this PC.</summary>
    public static void Show(bool open)
    {
        if (_machine == null)
        {
            // For a guest it arrives when the host sends it.
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + LookEvery;
            foreach (var atm in Object.FindObjectsOfType<ATM>())
                if (atm.BakedGUID == Id) _machine = atm;
            if (_machine == null) return;
        }
        var size = open ? Vector3.one : Vector3.zero;
        if (_machine.transform.localScale == size) return;
        _machine.transform.localScale = size;
        // Its size does not matter to a light, and the game switches back on those that only Unity knows are off.
        foreach (var light in _machine.GetComponentsInChildren<Il2CppScheduleOne.DevUtilities.OptimizedLight>(true)) light.Enabled = open;
    }

    /// <summary>The world is gone, and the machine with it.</summary>
    public static void Forget()
    {
        _machine = null;
        _nextLook = 0f;
        if (_shelf != null) Object.Destroy(_shelf);
        _shelf = null;
    }
}
