using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>A ladder against a house.</summary>
/// <param name="Foot">On the ground, under the middle of the rungs.</param>
/// <param name="Degrees">Which way one looks with the back to the wall, 0 = north, clockwise.</param>
/// <param name="Height">Up to the edge of the roof.</param>
public sealed record RoofLadder(Vector3 Foot, float Degrees, float Height);

/// <summary>Ladders of Hyland Point up to some roofs: low houses, between two windows, far from each other.</summary>
public static class Ladders
{
    public const int Most = 10;
    public const float Apart = 32f, Wide = 0.6f;
    /// <summary>In front of the eaves, which stick out of the wall.</summary>
    public const float FromWall = 0.62f;
    /// <summary>The game climbs six metres at the most; a little more is still a ladder.</summary>
    private const float Highest = 7f;
    /// <summary>A roof worth climbing to.</summary>
    private const float Roof = 45f;
    private const float FromLamps = 1f, FromDoors = 1.1f, FromShops = 3f, FromPictures = 0.9f, FromPlaces = 3f;

    /// <param name="style">How a house is built. Null for those that are not ordinary.</param>
    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots, Func<MapLayout.Lot, HouseStyle?> style, Func<Vector2, bool> taken)
    {
        static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
        var solid = new Obstacles(mesh.Solid);
        var doors = mesh.Doors.Select(d => Flat(d.At)).ToList();
        var shops = mesh.ShopDoors.Values.Select(d => Flat(d.At)).Concat(mesh.Fronts.Select(f => Flat(f.Door.At))).Concat(Graffiti.PaintWalls.All.Select(w => Flat(w.Stand))).ToList();
        var tops = new Dictionary<Vector2, float>();
        var spots = new List<(Vector2 At, Vector2 Out)>();
        foreach (var lot in layout.Buildings)
        {
            if (Outline.Area(lot.Outline) < Roof || style(lot) is not { Crown: Crown.Eaves } house || house.Height > Highest) continue;
            for (var i = 0; i < lot.Outline.Count; i++)
            {
                Vector2 a = lot.Outline[i], b = lot.Outline[(i + 1) % lot.Outline.Count], away = Outline.OutOf(lot.Outline, i);
                var length = (b - a).Length();
                var bays = TownHouse.Bays(length, house);
                if (bays == 0 || length < 3f || lots.LooksOnto((a + b) / 2f + away * 0.5f) == Side.Blind) continue;
                var along = (b - a) / length;
                for (var bay = 0; bay <= bays; bay++)
                {
                    var on = a + along * Math.Clamp(bay * length / bays, 0.5f, length - 0.5f);
                    var at = on + away * FromWall;
                    if (RealShops.StreetOf(layout, at) == null || rampart.Covers(at) || taken(at)) continue;
                    if (new[] { -0.45f, 0f, 0.45f }.Any(s => Enumerable.Range(1, 6).Any(k => on + along * s + away * 2f * k / 6f is var p && (!solid.Free(p) || lots.Occupied(p))))) continue;
                    if (doors.Any(d => Vector2.Distance(d, on) < FromDoors) || shops.Any(d => Vector2.Distance(d, on) < FromShops) || mesh.Places.Any(p => Vector2.Distance(Flat(p.At), at) < FromPlaces)) continue;
                    if (mesh.Pictures.Any(p => Vector2.Distance(Flat((p.A + p.C) / 2f), on) < FromPictures) || mesh.Recyclers.Any(r => Vector2.Distance(Flat(r.At), at) < 2f)) continue;
                    if (mesh.Lights.Any(l => Vector2.Distance(Flat(l), at) < FromLamps)) continue;
                    if (mesh.Props.Any(p => Vector2.Distance(Flat(p.At), at) < 0.8f + MapMesh.SizeOf(p.Kind).Length() / 2f)) continue;
                    spots.Add((at, away));
                    tops[at] = house.Height + TownHouse.EavesThickness;
                }
            }
        }
        foreach (var (at, away) in WallSpots.Spread(spots, Most, Apart))
        {
            var ladder = new RoofLadder(Ground(at), MathF.Atan2(away.X, away.Y) * 180f / MathF.PI, tops[at]);
            mesh.Ladders.Add(ladder);
            mesh.BlockWalkers(() => mesh.BlockBox(Frame.Standing(ladder.Foot, ladder.Degrees), -Wide / 2f, 0f, -0.1f, Wide / 2f, 2f, 0.1f));
        }
    }
}

/// <summary>
/// From a roof one can jump into a yard with no way out, which nobody can reach on foot otherwise. Whoever stays down there
/// for a while is brought out; whoever lands in the street is left alone.
/// </summary>
public sealed class RoofFall
{
    public const double Patience = 5.0;
    private bool _fell;
    private double _since = -1.0;

    /// <summary>To be asked now and then. True once, when it is time to help.</summary>
    /// <param name="onRoof">Standing on the tiles.</param>
    /// <param name="onGround">Down on the ground.</param>
    /// <param name="wayOut">Whether one gets from here to the street on foot. Slow, asked only after a fall.</param>
    public bool Update(bool onRoof, bool onGround, Func<bool> wayOut, double now)
    {
        if (onRoof) (_fell, _since) = (true, -1.0);
        if (!_fell || onRoof || !onGround) return false;
        if (wayOut())
        {
            (_fell, _since) = (false, -1.0);
            return false;
        }
        if (_since < 0.0) _since = now;
        if (now - _since < Patience) return false;
        (_fell, _since) = (false, -1.0);
        return true;
    }
}
