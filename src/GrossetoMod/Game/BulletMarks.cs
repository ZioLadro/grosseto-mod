using GrossetoMod.Core.Damage;
using HarmonyLib;
using Il2CppScheduleOne.AvatarFramework.Equipping;
using Il2CppScheduleOne.Combat;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.FX;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The bullet hole of the game's broken cash machines, left on the walls of Grosseto by whoever shoots. The oldest go first.</summary>
internal sealed class BulletMarks
{
    /// <summary>The solid wall and the drawn one are never further apart than this.</summary>
    private const float Before = 0.6f, Beyond = 0.4f;
    private const float Side = 0.2f, Raised = 0.006f;

    /// <summary>Somebody shot: from where, which way, how far it could go.</summary>
    private static Action<Vector3, Vector3, float>? _shot;
    private static MelonLogger.Instance? _teller;

    private readonly MelonLogger.Instance _log;
    private readonly int _most;
    private readonly Transform _town;
    private readonly Queue<GameObject> _marks = new();
    private readonly System.Random _random = new();
    private Mesh? _shape;
    private Material? _look;
    private Task<DrawnSurfaces>? _faces;

    public BulletMarks(MelonLogger.Instance log, Transform town, int most)
    {
        (_log, _town, _most) = (log, town, most);
        if (most == 0) return;
        foreach (var renderer in Resources.FindObjectsOfTypeAll<MeshRenderer>())
        {
            if (renderer == null || renderer.name != "Bullet hole" || renderer.sharedMaterial == null || renderer.GetComponent<MeshFilter>() is not { } filter || filter.sharedMesh == null) continue;
            (_shape, _look) = (filter.sharedMesh, new Material(renderer.sharedMaterial) { name = "Grosseto bullet hole" });
            break;
        }
        if (_look == null)
        {
            _log.Warning("Streets: the game has no bullet hole: walls stay clean");
            return;
        }
        // Takes a moment, and nobody shoots in the first second.
        _faces = Task.Run(() => new DrawnSurfaces(TownPlan.Map.Triangles));
        (_shot, _teller) = (Shot, _log);
    }

    public int Count => _marks.Count;

    public void Clean()
    {
        while (_marks.TryDequeue(out var mark))
            if (mark != null) Object.Destroy(mark);
    }

    public void Discard()
    {
        _shot = null;
        Clean();
        if (_look != null) Object.Destroy(_look);
    }

    private void Shot(Vector3 from, Vector3 way, float range)
    {
        if (_town == null || !TownWorld.IsInside(from) || _faces is not { IsCompletedSuccessfully: true } || way.sqrMagnitude < 0.5f) return;
        if (!Physics.Raycast(from, way, out var hit, range, NetworkSingleton<CombatManager>.Instance.RangedWeaponLayerMask, QueryTriggerInteraction.Ignore)) return;
        // People, glass and whatever moves or breaks takes care of itself.
        if (hit.collider.GetComponentInParent<Rigidbody>() != null || hit.collider.GetComponentInParent<PhysicsDamageable>() != null || hit.collider.GetComponentInParent<Player>() != null || hit.collider.GetComponentInParent<Il2CppScheduleOne.NPCs.NPC>() != null) return;
        var start = Mathf.Max(0f, hit.distance - Before);
        var local = from + way * start - TownWorld.Origin;
        if (_faces.Result.First(new(local.x, local.y, local.z), new(way.x, way.y, way.z), hit.distance - start + Beyond) is not { } face) return;
        var mark = _marks.Count >= _most ? _marks.Dequeue() : null;
        if (mark == null)
        {
            mark = new GameObject("GrossetoMod_BulletHole");
            mark.transform.SetParent(_town, false);
            mark.AddComponent<MeshFilter>().sharedMesh = _shape;
            var renderer = mark.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _look;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        var outwards = new Vector3(face.Out.X, face.Out.Y, face.Out.Z);
        mark.transform.localPosition = new Vector3(face.At.X, face.At.Y, face.At.Z) + outwards * Raised;
        mark.transform.localRotation = Quaternion.LookRotation(-outwards) * Quaternion.Euler(0f, 0f, _random.Next(360));
        mark.transform.localScale = Vector3.one * (Side * (0.85f + 0.3f * (float)_random.NextDouble()));
        _marks.Enqueue(mark);
    }

    private static void Tell(Vector3 from, Vector3 way, float range)
    {
        try { _shot?.Invoke(from, way, range); }
        catch (Exception e) { _shot = null; _teller?.Error($"Streets: no more bullet holes: {e}"); }
    }

    /// <summary>One for each bullet of whoever plays on this computer.</summary>
    [HarmonyPatch(typeof(FXManager), nameof(FXManager.CreateBulletTrail))]
    private static class Mine
    {
        private static void Postfix(Vector3 start, Vector3 dir, float range) => Tell(start, dir.normalized, range);
    }

    /// <summary>Everybody else: officers, thugs and the other players.</summary>
    [HarmonyPatch(typeof(AvatarRangedWeapon), nameof(AvatarRangedWeapon.Shoot))]
    private static class Others
    {
        private static void Postfix(AvatarRangedWeapon __instance, Vector3 endPoint)
        {
            if (_shot == null || __instance.MuzzlePoint == null) return;
            var player = __instance.GetComponentInParent<Player>();
            if (player != null && player.IsOwner) return;
            var from = __instance.MuzzlePoint.position;
            Tell(from, (endPoint - from).normalized, 60f);
        }
    }
}
