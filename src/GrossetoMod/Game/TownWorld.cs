using GrossetoMod.Core.Map;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.DevUtilities;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Grosseto inside the running game: visible pieces, collisions, navigation and night lights.
/// Every PC builds its own copy from the same data, so nothing travels over the network.
/// </summary>
internal sealed class TownWorld
{
    /// <summary>Far from Hyland Point, at the same height, so that fog and light behave the same.</summary>
    public static readonly Vector3 Origin = new(3000f, 0f, 3000f);

    /// <summary>Beyond this distance the town is switched off.</summary>
    private const float VisibleWithin = 300f;
    /// <summary>The town is cut into squares of this size, so the camera can skip what it does not see.</summary>
    private const float PieceSize = 24f;
    private const float Brightness = 0.74f;
    private const float LightRange = 8f;

    private readonly MelonLogger.Instance _log;
    private readonly List<Light> _lights = new();
    private readonly List<Object> _owned = new();
    private GameObject? _root;
    private Material? _windows, _lamps;
    private NavMeshDataInstance _navigation;
    private bool _hasNavigation;
    private bool? _night;

    public TownWorld(MelonLogger.Instance log) => _log = log;

    public bool Built => _root != null;

    public static Vector3 ToWorld(System.Numerics.Vector3 p) => Origin + new Vector3(p.X, p.Y, p.Z);

    public static bool IsInside(Vector3 position) =>
        Mathf.Abs(position.x - Origin.x) < VisibleWithin && Mathf.Abs(position.z - Origin.z) < VisibleWithin;

    public void Build(string layout)
    {
        if (_root != null) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var map = PiazzaDante.Build(layout);
        var drawn = clock.ElapsedMilliseconds;
        try
        {
            _root = new GameObject("GrossetoMod_Town");
            _root.transform.position = Origin;
            var pieces = AddPieces(map);
            var solid = AddCollisions(map);
            AddLights(map);
            var meshes = clock.ElapsedMilliseconds;
            Bake(solid);
            _log.Msg($"Town built: {map.Triangles.Count} triangles in {pieces} pieces, {map.Solid.Count / 3} solid, {_lights.Count} lights. Shapes {drawn} ms, meshes {meshes - drawn} ms, navigation {clock.ElapsedMilliseconds - meshes} ms");
        }
        catch
        {
            Discard();
            throw;
        }
    }

    public void Update(Vector3 player, bool night)
    {
        if (_root == null) return;
        var near = IsInside(player);
        if (_root.activeSelf != near) _root.SetActive(near);
        if (near && _night != night) SetNight(night);
    }

    /// <summary>Hides or shows everything that is drawn; the ground stays solid. Only for measuring.</summary>
    public void Show(bool shown)
    {
        if (_root == null) return;
        foreach (var renderer in _root.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = shown;
        foreach (var light in _lights) light.enabled = shown && _night == true;
    }

    public void Discard()
    {
        if (_hasNavigation) NavMesh.RemoveNavMeshData(_navigation);
        _hasNavigation = false;
        if (_root != null) Object.Destroy(_root);
        _root = null;
        // Meshes, textures and materials made by code are not freed with their objects.
        foreach (var item in _owned)
            if (item != null) Object.Destroy(item);
        _owned.Clear();
        _lights.Clear();
        _windows = _lamps = null;
        _night = null;
    }

    private int AddPieces(MapMesh map)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game's shader is missing");

        // One small picture holds all the colours, so each piece is drawn with a single material.
        const int side = 16;
        if (map.Colors.Count > side * side) throw new InvalidOperationException($"{map.Colors.Count} colours do not fit in the palette");
        var palette = Own(new Texture2D(side, side, TextureFormat.RGBA32, false) { name = "GrossetoPalette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
        for (var i = 0; i < side * side; i++) palette.SetPixel(i % side, i / side, i < map.Colors.Count ? ToColor(map.Colors[i]) : Color.magenta);
        palette.Apply();

        Material Paint(string name)
        {
            var material = Own(new Material(shader) { name = name });
            material.SetTexture("_BaseMap", palette);
            // The game's sun is strong: at full strength, white walls lose every detail.
            material.SetColor("_BaseColor", new Color(Brightness, Brightness, Brightness));
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_Metallic", 0f);
            return material;
        }
        var plain = Paint("GrossetoPlain");
        _windows = Paint("GrossetoWindows");
        _windows.SetFloat("_Smoothness", 0.35f);
        _lamps = Paint("GrossetoLamps");

        var groups = map.Triangles.GroupBy(t =>
        {
            var middle = (t.A + t.B + t.C) / 3f;
            return (t.Surface, x: (int)MathF.Floor(middle.X / PieceSize), z: (int)MathF.Floor(middle.Z / PieceSize));
        }).ToList();
        foreach (var group in groups)
        {
            var corners = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Vector2>();
            foreach (var t in group)
            {
                var normal = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(t.B - t.A, t.C - t.A));
                var color = new Vector2((t.Color % side + 0.5f) / side, (t.Color / side + 0.5f) / side);
                foreach (var corner in new[] { t.A, t.B, t.C })
                {
                    corners.Add(new Vector3(corner.X, corner.Y, corner.Z));
                    normals.Add(new Vector3(normal.X, normal.Y, normal.Z));
                    colors.Add(color);
                }
            }
            var mesh = ToMesh(corners, "GrossetoPiece");
            mesh.normals = new Il2CppStructArray<Vector3>(normals.ToArray());
            mesh.uv = new Il2CppStructArray<Vector2>(colors.ToArray());
            var piece = new GameObject($"{group.Key.Surface} {group.Key.x} {group.Key.z}");
            piece.transform.SetParent(_root!.transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = group.Key.Surface switch { Surface.Window => _windows, Surface.Lamp => _lamps, _ => plain };
            renderer.shadowCastingMode = group.Key.Surface == Surface.Plain ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        return groups.Count;
    }

    private Mesh AddCollisions(MapMesh map)
    {
        var mesh = ToMesh(map.Solid.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList(), "GrossetoSolid");
        var solid = new GameObject("Solid");
        solid.transform.SetParent(_root!.transform, false);
        solid.AddComponent<MeshCollider>().sharedMesh = mesh;
        return mesh;
    }

    private void AddLights(MapMesh map)
    {
        foreach (var at in map.Lights)
        {
            var holder = new GameObject("Light");
            holder.transform.SetParent(_root!.transform, false);
            holder.transform.localPosition = new Vector3(at.X, at.Y, at.Z);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.5f);
            light.range = LightRange;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            _lights.Add(light);
        }
    }

    private void Bake(Mesh solid)
    {
        if (!GameApi.TryGetNpcAgentType(out var agentType)) _log.Warning("Town: no NPC found, using the default navigation size");
        var sources = new Il2CppSystem.Collections.Generic.List<NavMeshBuildSource>();
        sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = solid, transform = Matrix4x4.TRS(Origin, Quaternion.identity, Vector3.one), area = 0 });
        // Low enough to leave the roofs out.
        var size = PiazzaDante.Reach * 2f + 4f;
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(agentType), sources, new Bounds(new Vector3(0f, 1f, 0f), new Vector3(size, 4f, size)), Origin, Quaternion.identity);
        if (data == null) throw new InvalidOperationException("no navigation for the town");
        _navigation = NavMesh.AddNavMeshData(data);
        _hasNavigation = true;
    }

    private void SetNight(bool night)
    {
        _night = night;
        foreach (var light in _lights) light.enabled = night;
        Glow(_windows!, night ? new Color(1f, 0.6f, 0.25f) * 0.75f : Color.black);
        Glow(_lamps!, night ? new Color(1f, 0.8f, 0.45f) * 2f : Color.black);
    }

    private static void Glow(Material material, Color color)
    {
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        material.SetColor("_EmissionColor", color);
    }

    private Mesh ToMesh(List<Vector3> corners, string name)
    {
        var mesh = Own(new Mesh { name = name, indexFormat = IndexFormat.UInt32 });
        mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        mesh.triangles = new Il2CppStructArray<int>(Enumerable.Range(0, corners.Count).ToArray());
        mesh.RecalculateBounds();
        return mesh;
    }

    private T Own<T>(T item) where T : Object
    {
        _owned.Add(item);
        return item;
    }

    private static Color ToColor(uint rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
}
