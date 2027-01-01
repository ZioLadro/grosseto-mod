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
    /// <summary>Shadows go a little later than they come: on the border they would flicker.</summary>
    private const float ShadowMargin = 4f;
    /// <summary>Lamps fade in over the last metres.</summary>
    private const float LightFade = 12f, LightPower = 1.7f, WorkPower = 3f;
    /// <summary>Walking back and forth on the line must not switch things all the time.</summary>
    private const float DetailMargin = 5f;
    private const int MostLights = 14;
    private const float LightWithin = 45f;
    private const float RefreshSeconds = 0.25f;
    /// <summary>The town is cut into squares of this size, so the camera can skip what it does not see.</summary>
    private const float PieceSize = 24f;
    /// <summary>Walls, roofs and ground are light: fewer and larger pieces.</summary>
    private const float LargePieceSize = 48f;
    /// <summary>The country around: seen from afar, in a few big pieces.</summary>
    private const float CountryPieceSize = 480f;
    /// <summary>Bins, benches and cars are seen from further away than window sills.</summary>
    private const float PropsWithin = 75f, PropShadowWithin = 28f;
    private const float LightRange = 8f;

    private readonly MelonLogger.Instance _log;
    private sealed record Cell(int X, int Z)
    {
        public List<MeshRenderer> Near { get; } = new();
        public List<MeshRenderer> Far { get; } = new();
        public List<MeshRenderer> Pictures { get; } = new();
        public bool? Detailed { get; set; }
        public bool? Shaded { get; set; }
    }

    private readonly Dictionary<(int, int), Cell> _cells = new();
    private readonly List<(Light light, Vector3 at, float power, bool always)> _lights = new();
    private readonly List<Object> _owned = new();
    private sealed record Thing(GameObject Holder, List<MeshRenderer> Parts, Vector3 At)
    {
        public bool? On, Shaded;
        /// <summary>For the cars in front of the station: which one of the real ones takes its place.</summary>
        public int? Car;
        /// <summary>Only while the checkpoint is at this gate.</summary>
        public string? Gate { get; init; }
        /// <summary>It may be elsewhere by now.</summary>
        public bool Loose { get; init; }
        public float Within { get; init; } = PropsWithin;
        public float ShadowWithin { get; init; } = PropShadowWithin;
    }

    /// <summary>Something that can leave its place, with the place.</summary>
    internal sealed record Movable(int Index, Prop Kind, GameObject Holder, Vector3 Home, Quaternion Turn);

    private readonly List<Movable> _movables = new();
    private readonly List<Thing> _props = new();
    /// <summary>The faces of the rooms that can be changed, and the colours chosen for them. Those outlive the town.</summary>
    private readonly Dictionary<int, List<MeshRenderer>> _marked = new();
    private readonly Dictionary<int, uint> _looks = new();
    private readonly byte[] _sheet;
    private TownSkin? _skin;
    private TownWild? _wild;
    private TownRain? _rain;
    private GameObject? _root;
    private Material? _windows, _lamps, _tubes;
    private readonly List<NavMeshDataInstance> _navigation = new();
    private readonly List<NavMeshData> _baking = new();
    private bool? _night;
    private bool _shown = true;
    private float _refreshAt;
    private GameObject? _ground;
    private Mesh? _solid, _loose, _roofs;
    private MeshCollider? _tiles;
    private TownShutter? _shutter;

    /// <summary>Known spots, relative to the town.</summary>
    public IReadOnlyList<(string Name, System.Numerics.Vector3 At, float Degrees)> Places { get; private set; } = Array.Empty<(string, System.Numerics.Vector3, float)>();

    private readonly int _gulls;

    /// <param name="sheet">The picture with all the adverts.</param>
    /// <param name="gulls">How many flocks.</param>
    public TownWorld(MelonLogger.Instance log, byte[] sheet, int gulls) => (_log, _sheet, _gulls) = (log, sheet, gulls);

    public bool Built => _root != null;

    public Transform? Root => _root == null ? null : _root.transform;

    /// <summary>In the order of the plan, the same for every player.</summary>
    public IReadOnlyList<Movable> Movables => _movables;

    /// <summary>Gives a colour to a part of a room, now or as soon as the town is there. See <see cref="Core.Homes.Rooms.Mark"/>.</summary>
    public void Paint(int mark, uint color)
    {
        if (_looks.TryGetValue(mark, out var before) && before == color) return;
        _looks[mark] = color;
        if (_skin == null || !_marked.TryGetValue(mark, out var parts)) return;
        foreach (var part in parts) part.sharedMaterial = _skin.Dress(color);
    }

    public static Vector3 ToWorld(System.Numerics.Vector3 p) => Origin + new Vector3(p.X, p.Y, p.Z);

    public static bool IsInside(Vector3 position) =>
        Mathf.Abs(position.x - Origin.x) < VisibleWithin && Mathf.Abs(position.z - Origin.z) < VisibleWithin;

    /// <summary>What people walk on, and nothing to see.</summary>
    public void LayGround()
    {
        ForgetGround();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var map = TownPlan.Map;
        var drawn = clock.ElapsedMilliseconds;
        // What can be moved has its own shape: here it would leave an invisible one behind.
        var loose = map.LooseSolid.Concat(map.WalkersOnly).SelectMany(l => Enumerable.Range(l.From, l.Count)).ToHashSet();
        _solid = ToMesh(map.Solid.Where((_, i) => !loose.Contains(i)).Select(p => new Vector3(p.X, p.Y, p.Z)).ToList(), "GrossetoSolid");
        _loose = ToMesh(map.Solid.Where((_, i) => loose.Contains(i)).Select(p => new Vector3(p.X, p.Y, p.Z)).ToList(), "GrossetoLoose");
        _owned.Remove(_solid);
        _owned.Remove(_loose);
        _ground = new GameObject("GrossetoMod_Ground");
        _ground.transform.position = Origin;
        _ground.AddComponent<MeshCollider>().sharedMesh = _solid;
        _roofs = ToMesh(map.Roofs.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList(), "GrossetoRoofs");
        _owned.Remove(_roofs);
        (_tiles = _ground.AddComponent<MeshCollider>()).sharedMesh = _roofs;
        TownPhysics.Widen();
        Bake(_solid, _loose);
        _log.Msg($"Town: ground ready, {map.Solid.Count / 3} triangles, waited {drawn} ms for the shapes, {clock.ElapsedMilliseconds - drawn} ms for the rest");
    }

    public void ForgetGround()
    {
        foreach (var data in _baking) NavMeshBuilder.Cancel(data);
        _baking.Clear();
        foreach (var ground in _navigation) NavMesh.RemoveNavMeshData(ground);
        _navigation.Clear();
        TownPhysics.Restore();
        if (_ground != null) Object.Destroy(_ground);
        if (_solid != null) Object.Destroy(_solid);
        if (_loose != null) Object.Destroy(_loose);
        if (_roofs != null) Object.Destroy(_roofs);
        _ground = null;
        _solid = _loose = _roofs = null;
    }

    public void Build()
    {
        if (_root != null) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var map = TownPlan.Map;
        if (_ground == null) LayGround();
        var drawn = clock.ElapsedMilliseconds;
        try
        {
            _root = new GameObject("GrossetoMod_Town");
            _root.transform.position = Origin;
            _skin = new TownSkin(_log, Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game's shader is missing"), _sheet, Own);
            var pieces = AddPieces(map);
            AddPictures(map);
            var looked = clock.ElapsedMilliseconds;
            var known = TownProps.Pieces();
            AddProps(map, known);
            AddModels(map, known);
            TownLadders.Raise(_log, _root.transform, map.Ladders);
            _shutter = TownShutter.Hang(_log, _root.transform, SkateShack.Place);
            _skin.Report();
            _wild = new TownWild(_log, map, Origin, Own);
            _rain = new TownRain(_log, map, Own);
            TownGulls.Release(_log, _root.transform, _gulls);
            looked = clock.ElapsedMilliseconds - looked;
            AddLights(map);
            var meshes = clock.ElapsedMilliseconds;
            Places = map.Places;
            _log.Msg($"Town built: {map.Triangles.Count} triangles in {pieces} pieces, {_lights.Count} lights, {map.Pictures.Count} pictures, {map.Props.Count} things, {map.Models.Count} models, {map.Plants.Count} plants, {map.Tufts.Count} tufts of grass. Shapes {drawn} ms, meshes {meshes - drawn - looked} ms, things of the game {looked} ms");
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
        _shutter?.Follow();
        if (_shown && Camera.main is { } camera)
        {
            _wild?.Draw(camera);
            _rain?.Draw(camera, Origin);
        }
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
            var shaded = distance < Square(DetailShadowWithin + (cell.Shaded == true ? ShadowMargin : 0f));
            if (cell.Shaded != shaded)
            {
                cell.Shaded = shaded;
                foreach (var renderer in cell.Near) renderer.shadowCastingMode = shaded ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            var detailed = distance < Square(DetailWithin + (cell.Detailed == true ? DetailMargin : 0f));
            if (cell.Detailed == detailed) continue;
            cell.Detailed = detailed;
            foreach (var renderer in cell.Near) renderer.enabled = _shown && detailed;
            foreach (var renderer in cell.Pictures) renderer.enabled = _shown && detailed;
            foreach (var renderer in cell.Far) renderer.enabled = _shown && !detailed;
        }
        foreach (var thing in _props)
        {
            var away = ((thing.Loose ? thing.Holder.transform.localPosition : thing.At) - player).sqrMagnitude;
            bool on = _shown && away < Square(thing.Within) && (thing.Car is not { } car || TownCars.Find(car) == null) && (thing.Gate == null || thing.Gate == TownOfficers.CheckedGate), shaded = away < Square(thing.ShadowWithin + (thing.Shaded == true ? ShadowMargin : 0f));
            if (thing.On != on) thing.Holder.SetActive(on);
            if (thing.Shaded != shaded)
                foreach (var part in thing.Parts) part.shadowCastingMode = shaded ? ShadowCastingMode.On : ShadowCastingMode.Off;
            (thing.On, thing.Shaded) = (on, shaded);
        }
        var lit = 0;
        var near = _lights.Where(l => l.always || _night == true).Select(l => (l.light, l.power, Away: (l.at - player).magnitude)).OrderBy(l => l.Away).ToList();
        // Where there are too many, the first one left out marks the edge: whoever crosses it is already dark.
        var edge = near.Count > MostLights ? MathF.Min(LightWithin, near[MostLights].Away) : LightWithin;
        if (_night != true)
            foreach (var lamp in _lights)
                if (!lamp.always && lamp.light.enabled) lamp.light.enabled = false;
        foreach (var (light, power, away) in near)
        {
            var on = _shown && lit < MostLights && away < edge;
            if (on)
            {
                lit++;
                light.intensity = power * MathF.Min(1f, (edge - away) / LightFade);
            }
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
        if (_root != null) Object.Destroy(_root);
        _root = null;
        // Meshes, textures and materials made by code are not freed with their objects.
        foreach (var item in _owned)
            if (item != null) Object.Destroy(item);
        _owned.Clear();
        _lights.Clear();
        _props.Clear();
        _movables.Clear();
        _marked.Clear();
        _skin = null;
        _wild = null;
        _rain = null;
        _cells.Clear();
        _shown = true;
        _windows = _lamps = _tubes = null;
        _night = null;
    }

    private int AddPieces(MapMesh map)
    {
        var skin = _skin!;

        // One small picture holds all the flat colours, so the small things are drawn with a single material.
        const int side = 32;
        if (map.Colors.Count > side * side) throw new InvalidOperationException($"{map.Colors.Count} colours do not fit in the palette");
        var palette = Own(new Texture2D(side, side, TextureFormat.RGBA32, false) { name = "GrossetoPalette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
        for (var i = 0; i < side * side; i++) palette.SetPixel(i % side, i / side, i < map.Colors.Count ? TownSkin.Tone(map.Colors[i]) : Color.magenta);
        palette.Apply();

        Material Flat(string name)
        {
            var material = skin.New(name);
            material.SetTexture("_BaseMap", palette);
            return material;
        }
        var plain = Flat("GrossetoPlain");
        _windows = Flat("GrossetoWindows");
        _windows.SetFloat("_Smoothness", 0.35f);
        _lamps = Flat("GrossetoLamps");
        _tubes = Flat("GrossetoTubes");
        Glow(_tubes, new Color(0.95f, 0.98f, 1f) * 1.4f);

        // Large surfaces take the pictures of the game: zero means the flat palette.
        var covers = Cover.Merge(map.Colors.Select(c => skin.Covers(c) ? c : 0u).ToList());
        var groups = map.Triangles.GroupBy(t =>
        {
            var middle = (t.A + t.B + t.C) / 3f;
            var size = t.Detail != Detail.Always ? PieceSize : IsCountry(middle) ? CountryPieceSize : LargePieceSize;
            return (t.Surface, t.Detail, t.Mark, cover: t.Mark != 0 ? map.Colors[t.Color] : t.Surface == Surface.Plain && (t.Detail == Detail.Always || Core.Map.Paint.Indoors(Core.Map.Paint.StuffOf(map.Colors[t.Color]))) ? covers[t.Color] : 0u, size, x: (int)MathF.Floor(middle.X / size), z: (int)MathF.Floor(middle.Z / size));
        }).ToList();
        foreach (var group in groups)
        {
            var corners = new List<Vector3>();
            var normals = new List<Vector3>();
            var places = new List<Vector2>();
            var tangents = new List<Vector4>();
            var (cover, metres) = (group.Key.cover, group.Key.Mark != 0 ? 1f : Cover.Metres(Core.Map.Paint.StuffOf(group.Key.cover)));
            foreach (var t in group)
            {
                var normal = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(t.B - t.A, t.C - t.A));
                var color = new Vector2((t.Color % side + 0.5f) / side, (t.Color / side + 0.5f) / side);
                var (across, up) = Cover.Axes(normal, t.Along);
                // Which way the picture's bumps face: mirrored pictures turn them inside out.
                var hand = System.Numerics.Vector3.Dot(System.Numerics.Vector3.Cross(normal, across), up) < 0f ? -1f : 1f;
                foreach (var corner in new[] { t.A, t.B, t.C })
                {
                    corners.Add(new Vector3(corner.X, corner.Y, corner.Z));
                    normals.Add(new Vector3(normal.X, normal.Y, normal.Z));
                    if (cover == 0u) { places.Add(color); continue; }
                    places.Add(new Vector2(System.Numerics.Vector3.Dot(corner, across) / metres, System.Numerics.Vector3.Dot(corner, up) / metres));
                    tangents.Add(new Vector4(across.X, across.Y, across.Z, hand));
                }
            }
            var mesh = ToMesh(corners, "GrossetoPiece");
            mesh.normals = new Il2CppStructArray<Vector3>(normals.ToArray());
            mesh.uv = new Il2CppStructArray<Vector2>(places.ToArray());
            if (cover != 0u) mesh.tangents = new Il2CppStructArray<Vector4>(tangents.ToArray());
            var material = group.Key.Surface switch { Surface.Window => _windows, Surface.Lamp => _lamps, Surface.Tube => _tubes, _ when group.Key.Mark != 0 => skin.Dress(_looks.TryGetValue(group.Key.Mark, out var chosen) ? chosen : cover), _ => cover == 0u ? plain : skin.Of(cover) };
            var renderer = AddPiece($"{group.Key.Detail} {group.Key.Surface} {Core.Map.Paint.StuffOf(cover)} {group.Key.x} {group.Key.z}", mesh, material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (group.Key.Mark != 0)
            {
                if (!_marked.TryGetValue(group.Key.Mark, out var parts)) _marked[group.Key.Mark] = parts = new List<MeshRenderer>();
                parts.Add(renderer);
            }
            if (group.Key.Detail != Detail.Always) (group.Key.Detail == Detail.Near ? CellAt(group.Key.x, group.Key.z).Near : CellAt(group.Key.x, group.Key.z).Far).Add(renderer);
            // The picture card has its copy: ours would only take memory.
            mesh.UploadMeshData(true);
        }
        // A shadow has no colour: one shape for each square is enough, however many materials it has.
        var shadows = map.Triangles.Where(t => t.Detail == Detail.Always && t.Surface == Surface.Plain && !IsCountry(t.A)).GroupBy(t => (x: (int)MathF.Floor(t.A.X / LargePieceSize), z: (int)MathF.Floor(t.A.Z / LargePieceSize))).ToList();
        foreach (var group in shadows)
        {
            var mesh = ToMesh(group.SelectMany(t => new[] { t.A, t.B, t.C }).Select(p => new Vector3(p.X, p.Y, p.Z)).ToList(), "GrossetoShadow");
            mesh.RecalculateNormals();
            AddPiece($"Shadow {group.Key.x} {group.Key.z}", mesh, plain).shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            mesh.UploadMeshData(true);
        }
        return groups.Count + shadows.Count;
    }

    private static bool IsCountry(System.Numerics.Vector3 at) => MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Z)) > OldTown.Reach + 90f;

    private Cell CellAt(int x, int z) => _cells.TryGetValue((x, z), out var cell) ? cell : _cells[(x, z)] = new Cell(x, z);

    private MeshRenderer AddPiece(string name, Mesh mesh, Material material)
    {
        var piece = new GameObject(name);
        piece.transform.SetParent(_root!.transform, false);
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    /// <summary>Adverts, writings and stains, only drawn from nearby.</summary>
    private void AddPictures(MapMesh map)
    {
        foreach (var group in map.Pictures.GroupBy(p => (Sheet: p.Name.StartsWith(Ads.GameMark) ? p.Name : "", p.Lit, x: (int)MathF.Floor(p.A.X / PieceSize), z: (int)MathF.Floor(p.A.Z / PieceSize))))
        {
            if (_skin!.Print(group.First().Name, group.Key.Lit) is not { } material) continue;
            var corners = new List<Vector3>();
            var normals = new List<Vector3>();
            var places = new List<Vector2>();
            foreach (var p in group)
            {
                var (x0, y0, x1, y1) = group.Key.Sheet == "" ? Ads.Find(p.Name) : (0f, 0f, 1f, 1f);
                foreach (var (corner, x, y) in new[] { (p.A, x0, y0), (p.D, x0, y1), (p.C, x1, y1), (p.A, x0, y0), (p.C, x1, y1), (p.B, x1, y0) })
                {
                    corners.Add(new Vector3(corner.X, corner.Y, corner.Z));
                    normals.Add(new Vector3(p.Out.X, p.Out.Y, p.Out.Z));
                    places.Add(new Vector2(x, y));
                }
            }
            var mesh = ToMesh(corners, "GrossetoPictures");
            mesh.normals = new Il2CppStructArray<Vector3>(normals.ToArray());
            mesh.uv = new Il2CppStructArray<Vector2>(places.ToArray());
            mesh.RecalculateTangents();
            var renderer = AddPiece($"Pictures {group.Key.Sheet} {group.Key.x} {group.Key.z}", mesh, material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            CellAt(group.Key.x, group.Key.z).Pictures.Add(renderer);
            mesh.UploadMeshData(true);
        }
    }

    private void AddProps(MapMesh map, List<(string Name, MeshFilter Filter)> game)
    {
        var props = new TownProps(_log, game, Own);
        var cars = 0;
        foreach (var point in map.Checkpoints)
            foreach (var (kind, at, degrees) in point.Things)
            {
                var place = new Vector3(at.X, at.Y, at.Z);
                if (props.Place(_root!.transform, kind, place, degrees) is not { } thing) continue;
                _props.Add(new Thing(thing.Holder, thing.Parts, place) { Gate = point.Gate });
                if (kind != Prop.PoliceBarrier) continue;
                var size = new Vector3(Core.Police.Checkpoint.BarrierLong, 1.1f, 0.5f);
                var box = thing.Holder.AddComponent<BoxCollider>();
                (box.center, box.size) = (Vector3.up * 0.55f, size);
                // People walk round it.
                var hole = thing.Holder.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                (hole.center, hole.size, hole.carving) = (Vector3.up * 0.55f, size, true);
            }
        for (var i = 0; i < map.Props.Count; i++)
        {
            var (kind, at, degrees) = map.Props[i];
            var place = new Vector3(at.X, at.Y, at.Z);
            if (props.Place(_root!.transform, kind, place, degrees) is not { } thing) continue;
            var made = new Thing(thing.Holder, thing.Parts, place) { Loose = map.Loose.Contains(i) };
            _props.Add(made);
            if (made.Loose)
            {
                var room = MapMesh.SizeOf(kind);
                var shape = thing.Holder.AddComponent<BoxCollider>();
                (shape.center, shape.size) = (Vector3.up * room.Y / 2f, new Vector3(room.X, room.Y, room.Z));
                _movables.Add(new Movable(i, kind, thing.Holder, place, thing.Holder.transform.localRotation));
            }
            if (kind != Prop.PoliceCar) continue;
            made.Car = cars++;
            var box = thing.Holder.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.9f, 0f);
            box.size = new Vector3(2.1f, 1.8f, 4.7f);
        }
    }

    /// <summary>What furnishes shops and rooms. Inside four walls nobody sees it from afar.</summary>
    private void AddModels(MapMesh map, List<(string Name, MeshFilter Filter)> game)
    {
        var models = new TownModels(map.Models.Select(m => m.Model.Source), game, Own);
        foreach (var (model, at, degrees, _) in map.Models)
        {
            var place = new Vector3(at.X, at.Y, at.Z);
            if (models.Place(_root!.transform, model, place, degrees) is not { } thing) continue;
            if (model == Models.BoardCatalog) BoardPrices.Write(_log, thing.Holder.transform);
            var size = MathF.Max(model.Space.X, model.Space.Y);
            var large = size > 0.6f;
            _props.Add(new Thing(thing.Holder, thing.Parts, place) { Within = size > 2.8f ? 110f : large ? 40f : 22f, ShadowWithin = large ? 14f : 7f });
        }
        if (models.Missing.Count > 0) _log.Warning("Town: the game has no " + string.Join(", ", models.Missing) + ": left out");
    }

    private void AddLights(MapMesh map)
    {
        foreach (var (at, always) in map.Lights.Select(at => (at, false)).Concat(map.WorkLights.Select(at => (at, true))))
        {
            var holder = new GameObject("Light");
            holder.transform.SetParent(_root!.transform, false);
            holder.transform.localPosition = new Vector3(at.X, at.Y, at.Z);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = always ? new Color(0.95f, 0.98f, 1f) : new Color(1f, 0.78f, 0.5f);
            light.range = LightRange;
            light.intensity = always ? WorkPower : LightPower;
            light.shadows = LightShadows.None;
            light.enabled = false;
            _lights.Add((light, holder.transform.localPosition, always ? WorkPower : LightPower, always));
        }
    }

    private void Bake(Mesh solid, Mesh loose)
    {
        var walkers = GameApi.WalkerTypes();
        if (walkers.Count == 0) throw new InvalidOperationException("the game has no kinds of walkers");
        var sources = new Il2CppSystem.Collections.Generic.List<NavMeshBuildSource>();
        foreach (var part in new[] { solid, loose }) sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = part, transform = Matrix4x4.TRS(Origin, Quaternion.identity, Vector3.one), area = 0 });
        // Up to the walk on the walls. The roofs are left out: nobody will try to walk on them.
        const float size = OldTown.Reach * 2f;
        foreach (var (name, type) in walkers)
        {
            var bounds = new Bounds(new Vector3(OldTown.Middle.X, 2.5f, OldTown.Middle.Y), new Vector3(size, 8f, size));
            if (_navigation.Count == 0)
            {
                // The usual one is needed at once: people appear while the save is read.
                var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(type), sources, bounds, Origin, Quaternion.identity);
                if (data == null) throw new InvalidOperationException($"no navigation for the town ({name})");
                _navigation.Add(NavMesh.AddNavMeshData(data));
                continue;
            }
            // Nobody runs in the first seconds: the others are made in the background.
            var later = new NavMeshData(type) { position = Origin, rotation = Quaternion.identity };
            _navigation.Add(NavMesh.AddNavMeshData(later));
            NavMeshBuilder.UpdateNavMeshDataAsync(later, NavMesh.GetSettingsByID(type), sources, bounds);
            _baking.Add(later);
        }
    }

    /// <summary>Whether the player stands on the tiles of a house.</summary>
    public bool OnRoof(Vector3 player) =>
        _tiles != null && player.y > Origin.y + 2.5f && Physics.Raycast(player + Vector3.up * 0.5f, Vector3.down, out var hit, 1.2f) && hit.collider.GetInstanceID() == _tiles.GetInstanceID();

    /// <summary>Whether one gets from here to the bus stop on foot. Yes, if the game cannot tell.</summary>
    public static bool HasWayOut(Vector3 player)
    {
        if (!GameApi.TryGetNpcAgentType(out var agentType)) return true;
        var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(ToWorld(PiazzaDante.Arrival), out var stop, 2f, filter)) return true;
        var path = new NavMeshPath();
        return NavMesh.SamplePosition(player, out var here, 0.8f, filter) && NavMesh.CalculatePath(here.position, stop.position, filter, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    /// <summary>In front of the nearest ladder.</summary>
    public static Vector3 NearestLadder(Vector3 player)
    {
        var ladder = TownPlan.Map.Ladders.MinBy(l => (ToWorld(l.Foot) - player).sqrMagnitude);
        return ToWorld(ladder == null ? PiazzaDante.Arrival : Frame.Standing(ladder.Foot, ladder.Degrees).At(0f, 0.1f, 1.3f));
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
        Glow(_windows!, night ? new Color(1f, 0.72f, 0.38f) * 0.85f : Color.black);
        foreach (var advert in _skin!.Lit) Glow(advert, night ? Color.white * 1.1f : Color.black);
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
}
