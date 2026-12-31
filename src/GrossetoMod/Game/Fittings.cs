using GrossetoMod.Core.Map;
using HarmonyLib;
using Il2CppFishNet.Object;
using Il2CppFishNet.Observing;
using Il2CppScheduleOne.Misc;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Trash;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// What every place of Hyland Point has: water, light switches, the intercom that saves, and a dumpster where cleaners take the bags. They are copies of
/// the game's own, on every PC by itself, so without a network object. Where the game would talk to the others through that, the
/// patches below do the part that concerns this PC, and <see cref="Modules.EstateDesk"/> tells the others about the lights.
/// </summary>
internal sealed class Fittings
{
    private readonly MelonLogger.Instance _log;
    private readonly Property _property;
    private readonly List<ModularSwitch> _switches = new();
    private readonly List<IntPtr> _taps = new();
    private readonly Action<int>? _pressed;

    private static readonly Dictionary<IntPtr, (Fittings Of, int Index)> Switches = new();
    private static readonly HashSet<IntPtr> Taps = new();

    /// <summary>While the property is still switched off, so that the copies start with everything in place.</summary>
    public Fittings(MelonLogger.Instance log, Property property, IEstate plan, Action<int> pressed)
    {
        (_log, _property, _pressed) = (log, property, pressed);
        // A piece that this version of the game does not have must not take the whole place with it.
        Try("tap", () => { if (plan.Tap is { } at) AddTap(at, plan.TapInBench); });
        Try("light switch", () => { foreach (var (at, _) in plan.Switches) AddSwitch(at); });
        Try("intercom", () => { if (plan.Intercom is { } at) AddIntercom(at); });
        Try("dumpster", () => { if (plan.Dumpster is { } at) AddDumpster(at); });
    }

    private void Try(string what, Action work)
    {
        try { work(); }
        catch (Exception e) { _log.Error($"{_property.PropertyCode}: no {what}: {e}"); }
    }

    /// <summary>One bit for each switch.</summary>
    public int Lights
    {
        get
        {
            var lights = 0;
            for (var i = 0; i < _switches.Count; i++)
                if (_switches[i] != null && _switches[i].isOn) lights |= 1 << i;
            return lights;
        }
    }

    public void Set(int index, bool on)
    {
        if (index < 0 || index >= _switches.Count || _switches[index] == null) return;
        if (on) _switches[index].SwitchOn();
        else _switches[index].SwitchOff();
    }

    /// <summary>The world is closed.</summary>
    public void Forget()
    {
        foreach (var pointer in Switches.Where(s => s.Value.Of == this).Select(s => s.Key).ToList()) Switches.Remove(pointer);
        foreach (var pointer in _taps) Taps.Remove(pointer);
    }

    /// <summary>A copy that is only of this PC.</summary>
    private GameObject Copy(GameObject source, string name)
    {
        var copy = Object.Instantiate(source, _property.transform);
        copy.name = name;
        foreach (var part in copy.GetComponentsInChildren<NetworkObserver>(true)) Object.DestroyImmediate(part);
        foreach (var part in copy.GetComponentsInChildren<NetworkObject>(true)) Object.DestroyImmediate(part);
        copy.SetActive(true);
        return copy;
    }

    private static Quaternion Facing(Frame f) => Quaternion.LookRotation(new Vector3(f.Out.X, 0f, f.Out.Z), Vector3.up);

    private static Transform? Child(Transform of, string name)
    {
        foreach (var part in of.GetComponentsInChildren<Transform>(true))
            if (part.name == name) return part;
        return null;
    }

    private void AddTap(Frame at, bool bench)
    {
        foreach (var tap in Object.FindObjectsOfType<Tap>(true))
        {
            if (tap.GetComponent<NetworkObject>() == null) continue;
            if (!bench)
            {
                // The pipe out of the floor, with its drain. It looks the way its nose points.
                if (Child(tap.transform, "Pipe") is not { } pipe || Child(tap.transform, "Head") is not { } head || Child(tap.transform, "Drain") == null) continue;
                var nose = tap.transform.InverseTransformVector(head.position - pipe.position) with { y = 0f };
                if (nose.magnitude < 0.05f) continue;
                var copy = Copy(tap.gameObject, "Tap");
                var turn = Facing(at) * Quaternion.Inverse(Quaternion.LookRotation(nose, Vector3.up));
                var foot = tap.transform.InverseTransformPoint(pipe.position) with { y = 0f };
                copy.transform.SetPositionAndRotation(TownWorld.ToWorld(at.At(0f, 0f, 0.09f)) - turn * foot, turn);
                Know(copy.GetComponent<Tap>());
                return;
            }
            // The one of a kitchen: a piece of its own, in the place of the sink.
            if (tap.transform.parent is not { } sinkTap || sinkTap.name != "SinkTap") continue;
            var root = sinkTap;
            while (root != null && root.name != "Bench") root = root.parent;
            if (root == null || TownModels.Measure(root) is not { } box || Mathf.Abs(box.size.x - Models.KitchenBench.Size.X) > 0.15f) continue;
            var made = Copy(sinkTap.gameObject, "SinkTap");
            var frame = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
            var from = Quaternion.Inverse(frame) * (sinkTap.position - root.position) - new Vector3(box.center.x, box.min.y, box.center.z);
            var way = Facing(at) * Quaternion.Euler(0f, Models.KitchenBench.Turn, 0f);
            var place = TownWorld.ToWorld(at.At(0f, 0f, Models.KitchenBench.Space.Z * Flat.BenchScale / 2f - Flat.BenchSunk));
            made.transform.SetPositionAndRotation(place + way * (from * Flat.BenchScale), way * (Quaternion.Inverse(frame) * sinkTap.rotation));
            made.transform.localScale = Vector3.one * Flat.BenchScale;
            Know(made.GetComponentInChildren<Tap>(true));
            return;
        }
        throw new InvalidOperationException("the game has none like it");
    }

    private void Know(Tap tap)
    {
        _taps.Add(tap.Pointer);
        Taps.Add(tap.Pointer);
    }

    private void AddSwitch(Frame at)
    {
        var source = Object.FindObjectsOfType<ModularSwitch>(true).FirstOrDefault(s => s.GetComponent<NetworkObject>() != null && Child(s.transform, "Cube.002") != null) ?? throw new InvalidOperationException("the game has none");
        var copy = Copy(source.gameObject, "ModularSwitch");
        copy.transform.SetPositionAndRotation(TownWorld.ToWorld(at.At(0f, 0f, 0.004f)), Facing(at));
        var made = copy.GetComponent<ModularSwitch>();
        made.isOn = false;
        made.LightsToControl = new(0);
        made.SwitchesToSyncWith = new();
        made.onToggled = null;
        made.switchedOn = new UnityEngine.Events.UnityEvent();
        made.switchedOff = new UnityEngine.Events.UnityEvent();
        Switches[made.Pointer] = (this, _switches.Count);
        _switches.Add(made);
        _property.Switches.Add(made);
    }

    /// <summary>All of it is the game's: who may save, how often, sound and light.</summary>
    private void AddIntercom(Frame at)
    {
        SavePoint? source = null;
        foreach (var point in Object.FindObjectsOfType<SavePoint>(true))
            // Most of them are melted into the map: a copy would be drawn where the first one hangs.
            if (Child(point.transform, "Intercom_LOD0") != null && point.GetComponentsInChildren<MeshRenderer>(true).All(r => !r.isPartOfStaticBatch)) { source = point; break; }
        if (source == null) throw new InvalidOperationException("the game has none");
        var copy = Copy(source.gameObject, "Intercom Save Point");
        // Its front is on its left side.
        copy.transform.SetPositionAndRotation(TownWorld.ToWorld(at.At(0f, 0f, 0.02f)), Facing(at) * Quaternion.Euler(0f, 90f, 0f));
    }

    private void AddDumpster(Frame at)
    {
        TrashRemovalVolume? source = null;
        foreach (var volume in Object.FindObjectsOfType<TrashRemovalVolume>(true))
            if (volume.transform.parent is { } box && box.GetComponent<NetworkObject>() != null && box.name.StartsWith("Dumpster") && Child(box, "Lid_LOD0") != null
                // Most of them are melted into the map: a copy would be drawn where the first one stands.
                && box.GetComponentsInChildren<MeshRenderer>(true).All(r => !r.isPartOfStaticBatch)) { source = volume; break; }
        if (source == null) throw new InvalidOperationException("the game has none");
        var copy = Copy(source.transform.parent.gameObject, "Dumpster");
        foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true))
            // It takes what is thrown in, and hides whoever crouches in it. Nobody opens it, nor rummages through it.
            if (script.TryCast<TrashRemovalVolume>() == null && script.TryCast<Il2CppScheduleOne.Vision.VisionObscurer>() == null) Object.DestroyImmediate(script);
        // Those in the streets are emptied one night out of three, those of the places on sale every night.
        foreach (var volume in copy.GetComponentsInChildren<TrashRemovalVolume>(true)) volume.RemovalChance = 1f;
        // The hinge of the lid is on its right side: that one goes to the wall.
        var out_ = Facing(at) * Vector3.forward;
        copy.transform.SetPositionAndRotation(TownWorld.ToWorld(at.At(0f, 0.02f, Estates.DumpsterDeep / 2f + 0.22f)), Quaternion.LookRotation(Vector3.Cross(-out_, Vector3.up), Vector3.up));
        if (Child(copy.transform, "Lid_LOD0") is { } lid) lid.RotateAround(lid.position, copy.transform.forward, -LidOpen);
        var hole = copy.AddComponent<NavMeshObstacle>();
        (hole.center, hole.size, hole.carving) = (Vector3.up * 0.7f, new Vector3(Estates.DumpsterDeep, 1.4f, Estates.DumpsterWide), true);

        var area = new GameObject("DisposalArea");
        area.transform.SetParent(_property.transform, false);
        var disposal = area.AddComponent<PropertyDisposalArea>();
        disposal.StandPoint = Point("StandPoint", at.At(0f, 0.05f, Estates.DumpsterDeep + 1f));
        disposal.TrashDropPoint = Point("TrashDropPoint", at.At(0f, 2f, Estates.DumpsterDeep / 2f + 0.3f));
        _property.DisposalArea = disposal;

        Transform Point(string name, System.Numerics.Vector3 where)
        {
            var point = new GameObject(name).transform;
            point.SetParent(area.transform, false);
            point.SetPositionAndRotation(TownWorld.ToWorld(where), Quaternion.LookRotation(-out_, Vector3.up));
            return point;
        }
    }

    private const float LidOpen = 100f;

    private static bool Ours(Tap tap) => Taps.Contains(tap.Pointer);

    /// <summary>Filling a can concerns only who does it: the water is kept in the can.</summary>
    [HarmonyPatch(typeof(Tap), nameof(Tap.SetPlayerUser))]
    private static class TapUserPatch
    {
        private static bool Prefix(Tap __instance, NetworkObject playerObject)
        {
            if (!Ours(__instance)) return true;
            __instance._PlayerUserObject_k__BackingField = playerObject;
            return false;
        }
    }

    [HarmonyPatch(typeof(Tap), nameof(Tap.SetHeldOpen))]
    private static class TapHeldPatch
    {
        private static bool Prefix(Tap __instance, bool open)
        {
            if (!Ours(__instance)) return true;
            __instance._IsHeldOpen_k__BackingField = open;
            return false;
        }
    }

    [HarmonyPatch(typeof(ModularSwitch), nameof(ModularSwitch.Interacted))]
    private static class SwitchPatch
    {
        private static bool Prefix(ModularSwitch __instance)
        {
            if (!Switches.TryGetValue(__instance.Pointer, out var known)) return true;
            known.Of._pressed?.Invoke(known.Index);
            return false;
        }
    }

    /// <summary>In saves from before the switches, the lights were always on.</summary>
    [HarmonyPatch(typeof(Property), nameof(Property.Load))]
    private static class LoadPatch
    {
        private static void Postfix(Property __instance, PropertyData propertyData)
        {
            if (!EstateProperty.IsOurs(__instance.PropertyCode)) return;
            for (var i = propertyData.SwitchStates?.Length ?? 0; i < __instance.Switches.Count; i++) __instance.Switches[i].SwitchOn();
        }
    }
}
