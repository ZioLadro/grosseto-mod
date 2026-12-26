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
    private const float VisibleWithin = 330f;
    /// <summary>Small details are drawn in the squares within this distance, their stand-ins in the others.</summary>
    private const float DetailWithin = 30f;
    /// <summary>The shadow of a window sill is only worth its price from close by.</summary>
    private const float DetailShadowWithin = 9f;
    /// <summary>Walking back and forth on the line must not switch things all the time.</summary>
    private const float DetailMargin = 5f;
    private const int MostLights = 14;
    private const float LightWithin = 45f;
    private const float RefreshSeconds = 0.25f;
    /// <summary>The town is cut into squares of this size, so the camera can skip what it does not see.</summary>
    private const float PieceSize = 24f;
    /// <summary>Walls, roofs and ground are light: fewer and larger pieces.</summary>
    private const float LargePieceSize = 48f;
    private const float Brightness = 0.74f;
    private const float LightRange = 8f;

    private readonly MelonLogger.Instance _log;
    private sealed record Cell(int X, int Z)
    {
        public List<MeshRenderer> Near { get; } = new();
        public List<MeshRenderer> Far { get; } = new();
        public bool? Detailed { get; set; }
        public bool? Shaded { get; set; }
    }

    private readonly Dictionary<(int, int), Cell> _cells = new();
    private readonly List<(Light light, Vector3 at)> _lights = new();
    private readonly List<Object> _owned = new();
    private GameObject? _root;
    private Material? _windows, _lamps;
    private NavMeshDataInstance _navigation;
    private bool _hasNavigation;
    private bool? _night;
    private bool _shown = true;
    private float _refreshAt;
    private Task<MapMesh>? _drawing;

    /// <summary>Known spots, relative to the town.</summary>
    public IReadOnlyList<(string Name, System.Numerics.Vector3 At, float Degrees)> Places { get; private set; } = Array.Empty<(string, System.Numerics.Vector3, float)>();

    public TownWorld(MelonLogger.Instance log) => _log = log;

    public bool Built => _root != null;

    public static Vector3 ToWorld(System.Numerics.Vector3 p) => Origin + new Vector3(p.X, p.Y, p.Z);

    public static bool IsInside(Vector3 position) =>
        Mathf.Abs(position.x - Origin.x) < VisibleWithin && Mathf.Abs(position.z - Origin.z) < VisibleWithin;

    /// <summary>Works out the shapes in the background, so that the first trip is short. Touches nothing of the game.</summary>
    public void Prepare(string layout) => _drawing ??= Task.Run(() => OldTown.Build(layout));

    public void Build(string layout)
    {
        if (_root != null) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Prepare(layout);
        var map = _drawing!.GetAwaiter().GetResult();
        _drawing = null;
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
            Places = map.Places;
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
        if (!near) return;
        if (_night != night) SetNight(night);
        if (Time.unscaledTime < _refreshAt) return;
        _refreshAt = Time.unscaledTime + RefreshSeconds;
        Refresh(player - Origin);
    }

    /// <summary>Details and lights follow the player.</summary>
    private void Refresh(Vector3 player)
    {
        foreach (var cell in _cells.Values)
        {
            // Distance from the nearest point of the square.
            float x = Mathf.Max(0f, Mathf.Abs(player.x - (cell.X + 0.5f) * PieceSize) - PieceSize / 2f), z = Mathf.Max(0f, Mathf.Abs(player.z - (cell.Z + 0.5f) * PieceSize) - PieceSize / 2f);
            var distance = x * x + z * z;
            var shaded = distance < Square(DetailShadowWithin);
            if (cell.Shaded != shaded)
            {
                cell.Shaded = shaded;
                foreach (var renderer in cell.Near) renderer.shadowCastingMode = shaded ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            var detailed = distance < Square(DetailWithin + (cell.Detailed == true ? DetailMargin : 0f));
            if (cell.Detailed == detailed) continue;
            cell.Detailed = detailed;
            foreach (var renderer in cell.Near) renderer.enabled = _shown && detailed;
            foreach (var renderer in cell.Far) renderer.enabled = _shown && !detailed;
        }
        var lit = 0;
        foreach (var (light, at) in _lights.OrderBy(l => (l.at - player).sqrMagnitude))
        {
            var on = _shown && _night == true && lit < MostLights && (at - player).sqrMagnitude < Square(LightWithin);
            if (on) lit++;
            if (light.enabled != on) light.enabled = on;
        }
    }

    private static float Square(float x) => x * x;

    /// <summary>Hides or shows everything that is drawn; the ground stays solid. Only for measuring.</summary>
    public void Show(bool shown)
    {
        if (_root == null) return;
        _shown = shown;
        foreach (var renderer in _root.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = shown;
        // The next refresh sorts out near and far again.
        foreach (var cell in _cells.Values) cell.Detailed = null;
        _refreshAt = 0f;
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
        _cells.Clear();
        _drawing = null;
        _shown = true;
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
            var size = t.Detail == Detail.Always ? LargePieceSize : PieceSize;
            return (t.Surface, t.Detail, x: (int)MathF.Floor(middle.X / size), z: (int)MathF.Floor(middle.Z / size));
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
            var piece = new GameObject($"{group.Key.Detail} {group.Key.Surface} {group.Key.x} {group.Key.z}");
            piece.transform.SetParent(_root!.transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = group.Key.Surface switch { Surface.Window => _windows, Surface.Lamp => _lamps, _ => plain };
            renderer.shadowCastingMode = group.Key.Surface == Surface.Plain && group.Key.Detail == Detail.Always ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (group.Key.Detail == Detail.Always) continue;
            if (!_cells.TryGetValue((group.Key.x, group.Key.z), out var cell)) _cells[(group.Key.x, group.Key.z)] = cell = new Cell(group.Key.x, group.Key.z);
            (group.Key.Detail == Detail.Near ? cell.Near : cell.Far).Add(renderer);
            // The picture card has its copy: ours would only take memory.
            mesh.UploadMeshData(true);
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
            _lights.Add((light, holder.transform.localPosition));
        }
    }

    private void Bake(Mesh solid)
    {
        if (!GameApi.TryGetNpcAgentType(out var agentType)) _log.Warning("Town: no NPC found, using the default navigation size");
        var sources = new Il2CppSystem.Collections.Generic.List<NavMeshBuildSource>();
        sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = solid, transform = Matrix4x4.TRS(Origin, Quaternion.identity, Vector3.one), area = 0 });
        // Up to the walk on the walls. Roofs are not solid, so nobody will try to walk on them.
        const float size = OldTown.Reach * 2f;
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(agentType), sources, new Bounds(new Vector3(OldTown.Middle.X, 2.5f, OldTown.Middle.Y), new Vector3(size, 8f, size)), Origin, Quaternion.identity);
        if (data == null) throw new InvalidOperationException("no navigation for the town");
        _navigation = NavMesh.AddNavMeshData(data);
        _hasNavigation = true;
    }

    /// <summary>Whether somebody on foot gets from the bus stop to every known spot. For testing.</summary>
    public void CheckPaths()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        GameApi.TryGetNpcAgentType(out var agentType);
        var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(ToWorld(PiazzaDante.Arrival), out var start, 2f, filter)) { _log.Warning("Town: no navigation at the bus stop"); return; }
        var lost = new List<string>();
        foreach (var place in Places)
        {
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(ToWorld(place.At), out var end, 1.5f, filter)) lost.Add($"{place.Name} (no ground)");
            else if (!NavMesh.CalculatePath(start.position, end.position, filter, path) || path.status != NavMeshPathStatus.PathComplete) lost.Add($"{place.Name} ({path.status})");
        }
        _log.Msg($"Town: {Places.Count - lost.Count} of {Places.Count} places can be reached on foot ({clock.ElapsedMilliseconds} ms){(lost.Count > 0 ? ". Not: " + string.Join(", ", lost) : "")}");
    }

    private void SetNight(bool night)
    {
        _night = night;
        _refreshAt = 0f;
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
