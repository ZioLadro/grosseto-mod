using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>Everything outside Piazza Dante that has a shape of its own.</summary>
public sealed class Monuments
{
    private const string FortressWell = "Pozzo della Fortezza";

    /// <summary>What stands on a named point: room it needs, and how it is drawn.</summary>
    private static readonly Dictionary<string, (float Radius, Action<MapMesh, Frame> Draw)> Standing = new()
    {
        ["Pozzo della Bufala"] = (2.3f, (mesh, f) => Memorials.ColumnWell(mesh, f, 16)),
        ["Pozzo dello Spedale"] = (2.3f, (mesh, f) => Memorials.ColumnWell(mesh, f, 6)),
        [FortressWell] = (2f, Memorials.FortressWell),
        ["Monumento a Ettore Socci"] = (1.8f, (mesh, f) => Memorials.Bust(mesh, f, Paint.Bronze, true)),
        ["Monumento a Giuseppe Garibaldi"] = (1.8f, (mesh, f) => Memorials.Bust(mesh, f, Paint.Shade(Paint.Marble, 0.96f), true)),
        ["Monumento a Giuseppe Mazzini"] = (1.8f, (mesh, f) => Memorials.Bust(mesh, f, Paint.Shade(Paint.Marble, 0.96f), true)),
        ["Monumento ad Andrea da Grosseto"] = (1.5f, Memorials.Andrea),
        ["Monumento a San Francesco"] = (1.1f, Memorials.Francis),
        ["Monumento ai caduti"] = (4.3f, Memorials.Fallen),
    };

    private static readonly HashSet<long> Own = new() { Churches.SanFrancescoId, Churches.CloisterId, Churches.MisericordiaId, Churches.SanPietroId, Churches.ClarisseId, Fortress.KeepId, Fortress.HousesId, Fortress.ChapelId };

    /// <summary>Real buildings that keep the common shape, in their own colours.</summary>
    public static readonly IReadOnlyDictionary<long, HouseStyle> Styles = new Dictionary<long, HouseStyle>
    {
        [485044172] = new() { Wall = Paint.WarmStone, Base = Paint.Stone, UpperFloors = 1, GroundHeight = 3.7f, Shutter = Paint.BrownShutter, Lamp = true },
        [485044166] = new() { Wall = Paint.PaleYellow, Base = Paint.WarmStone, UpperFloors = 2, Rusticated = true, Shops = false, Lamp = true },
    };

    private readonly MapLayout _layout;
    private readonly Rampart _rampart;
    private readonly List<(string Name, Vector2 At, float Radius)> _points;

    public Monuments(MapLayout layout, Rampart rampart)
    {
        _layout = layout;
        _rampart = rampart;
        _points = Standing.Where(s => layout.Points.ContainsKey(s.Key)).Select(s => (s.Key, layout.Points[s.Key], s.Value.Radius)).ToList();
    }

    public static IEnumerable<string> Names => Standing.Keys;
    public static bool Owns(long id) => Own.Contains(id);

    /// <summary>Whether trees, lamps and benches must stay away from a spot.</summary>
    public bool Claims(Vector2 p, float margin) => _points.Any(m => Vector2.Distance(m.At, p) < m.Radius + margin) || Fortress.Near(p, margin);

    public void Build(MapMesh mesh, Lots lots)
    {
        foreach (var lot in _layout.Buildings)
            if (lot.Id == Churches.CloisterId) Churches.Cloister(mesh, lot, lots.LooksOnto);
            else if (lot.Id == Churches.ClarisseId) Churches.Bigi(mesh, lot, lots.LooksOnto);
        Churches.SanFrancesco(mesh);
        Churches.Misericordia(mesh);
        Churches.SanPietro(mesh);

        mesh.Rise = Rampart.Height;
        foreach (var lot in _layout.Buildings)
            if (lot.Id == Fortress.KeepId) Fortress.Keep(mesh, lot.Outline);
            else if (lot.Id == Fortress.HousesId) TownHouse.Build(mesh, lot.Outline, Fortress.Houses, lot.Id, lots.LooksOnto);
        Fortress.Chapel(mesh);
        Fortress.Walls(mesh);
        if (_layout.Squares.FirstOrDefault(s => s.Name == "Piazza d'Armi") is { } ground && _layout.Points.TryGetValue(FortressWell, out var well)) Fortress.ParadeGround(mesh, ground.Outline, well);
        foreach (var (name, at, _) in _points)
        {
            mesh.Rise = _rampart.IsOnTop(at) ? Rampart.Height : 0f;
            Standing[name].Draw(mesh, Facing(at));
        }
        mesh.Rise = 0f;
        AddPlaces(mesh);
    }

    /// <summary>Statues look towards the middle of the town.</summary>
    private static Frame Facing(Vector2 at) => Frame.Standing(Ground(at), Degrees(OldTown.Middle - at));

    private static float Degrees(Vector2 towards) => MathF.Atan2(towards.X, towards.Y) * 180f / MathF.PI;

    private void AddPlaces(MapMesh mesh)
    {
        void Add(string name, Vector2 at, Vector2 towards) => mesh.Places.Add((name, Ground(at, (_rampart.IsOnTop(at) ? Rampart.Height : 0f) + 0.1f), Degrees(towards)));
        foreach (var (name, at, radius) in _points)
        {
            var towards = Vector2.Normalize(OldTown.Middle - at);
            Add(name, at + towards * (radius + 1.2f), -towards);
        }
        Add("Fortezza, gate", Fortress.Gate - Fortress.GateInwards * 4f, Fortress.GateInwards);
        Add("Cassero Senese", new Vector2(222f, 263f) * OldTown.Scale, new Vector2(1f, -1.5f));
        Add("San Francesco", new Vector2(18f, 268f) * OldTown.Scale, new Vector2(1f, 0.25f));
        Add("Misericordia", new Vector2(113f, 121f) * OldTown.Scale, new Vector2(1f, 0.2f));
        Add("San Pietro", new Vector2(-64f, 245f) * OldTown.Scale, new Vector2(1f, 0.1f));
        Add("Chiesa dei Bigi", new Vector2(-6f, 226f) * OldTown.Scale, new Vector2(1f, 0.6f));
    }
}
