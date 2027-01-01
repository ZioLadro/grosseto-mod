using System.Numerics;
using GrossetoMod.Core.Shops;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>A shop of the mod: a door of the town with a counter in front of it.</summary>
/// <param name="Floor">How high the clerk stands over the street.</param>
public sealed record ShopFront(string Shop, MapMesh.Door Door, float Floor = 0f)
{
    /// <summary>From the door to the clerk.</summary>
    public const float Behind = 0.75f;
    /// <summary>Which way a customer looks from, 0 = north, clockwise.</summary>
    public float Degrees => MathF.Atan2(Door.Out.X, Door.Out.Z) * 180f / MathF.PI;
    public Frame Frame => Frame.Standing(Door.At, Degrees);
    /// <summary>Between the door and the counter.</summary>
    public Vector3 Clerk => Frame.At(0f, Floor, Behind);
    public Vector3 Customer => Frame.At(0f, 0f, Shop == TownShops.Market ? 2.4f : 3f);
    /// <summary>The front of the counter, for whoever looks at it.</summary>
    public Vector3 Counter => Frame.At(0f, 1f, Shop == TownShops.Market ? 1.83f : 2.15f);
}

/// <summary>The shops of the mod in town: where they are and what they look like.</summary>
public static class Stalls
{
    private const float Half = 1.35f, Back = 1.55f, Front = 2.1f;
    // People of the game need more than a metre between the wall and the counter, or they find no way.

    /// <summary>The side streets of the Corso, near enough to be called so.</summary>
    private static readonly string[] SideStreets = { "Via Caroli", "Strada Garibaldi", "Via Goldoni", "Via Varese" };

    /// <param name="mesh">Finished: the stalls only take room that nobody uses.</param>
    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots)
    {
        var corso = mesh.Places.First(p => p.Name == "Corso Carducci").At;
        var keep = Ground(Outline.Center(layout.Buildings.First(b => b.Name == "Cassero Senese").Outline));
        Open(TownShops.Grocery, (d, _) => Street(d) == "Corso Carducci", 4.5f, 9f, corso);
        Open(TownShops.Furniture, (d, _) => SideStreets.Contains(Street(d)), 4.5f, 9f, corso);
        // A side street, not one of the wide ones.
        Open(TownShops.Market, (_, room) => room < 6.6f, 3.1f, 6.6f, keep);

        string Street(MapMesh.Door door) => StreetOf(layout, door);

        void Open(string shop, Func<MapMesh.Door, float, bool> wanted, float least, float most, Vector3 near) =>
            Stalls.Open(mesh, lots, rampart, shop, mesh.Doors.OrderBy(d => Vector3.DistanceSquared(d.At, near)), wanted, least);
    }

    /// <summary>After the real shops, because these are three of them: the counter stands under their sign.</summary>
    public static void AddServices(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots)
    {
        void Under(string shop, params string[] signs) => Open(mesh, lots, rampart, shop, signs.Where(mesh.ShopDoors.ContainsKey).SelectMany(s => Along(mesh.ShopDoors[s])), (d, _) => Quiet(d), 4.5f);
        Under(TownShops.Barber, "Antica Barberia");
        Under(TownShops.Clothes, "Centro Confezioni Poli");
        Under(TownShops.Tattoo, "Asphalt Ink");
        // The street is narrow: here the police cars still get past, and it is far from the ambushes.
        var wide = new Vector3(6.85f, 0f, 120.65f);
        Open(mesh, lots, rampart, TownShops.Pawn, mesh.Doors.OrderBy(d => Vector3.DistanceSquared(d.At, wide)).ToList(), (d, _) => StreetOf(layout, d) == "Strada Vinzaglio" && Quiet(d), 4.5f);
    }

    /// <summary>The last of all, so that nothing else moves: a consulting room near the square, but not on it.</summary>
    public static void AddSurgeon(MapMesh mesh, Rampart rampart, Lots lots)
    {
        var square = PiazzaDante.Arrival;
        Open(mesh, lots, rampart, TownShops.Surgeon, mesh.Doors.OrderBy(d => Vector3.DistanceSquared(d.At, square)).ToList(), (d, _) => Quiet(d) && Vector3.Distance(d.At, square) > 45f, 4.5f);
    }

    /// <summary>When the whole town is there, so that nothing else moves: near the square, in front of nobody else's window.</summary>
    /// <param name="driven">Where the police pass.</param>
    public static void AddGarden(MapMesh mesh, Rampart rampart, Lots lots, Func<Vector2, bool> driven)
    {
        var square = PiazzaDante.Arrival;
        bool Passed(MapMesh.Door d) => new[] { -2.4f, 0f, 2.4f }.Any(x => new[] { 0.5f, Front, 2.6f }.Any(z => new ShopFront(TownShops.Garden, d).Frame.At(x, 0f, z) is var p && driven(new(p.X, p.Z))));
        bool Alone(MapMesh.Door d) => !Passed(d) && mesh.ShopDoors.Values.All(s => Vector3.Distance(s.At, d.At) > 4f) && mesh.Recyclers.All(r => Vector3.Distance(r.At, d.At) > 5f)
            && mesh.Ladders.All(l => Vector3.Distance(l.Foot, d.At) > 4f) && mesh.Fronts.All(f => Vector3.Distance(f.Door.At, d.At) > 14f);
        Open(mesh, lots, rampart, TownShops.Garden, mesh.Doors.OrderBy(d => Vector3.DistanceSquared(d.At, square)).ToList(), (d, _) => Quiet(d) && Alone(d) && Vector3.Distance(d.At, square) > 35f, 4.5f);
    }

    /// <summary>A mural needs room in front of it.</summary>
    private static bool Quiet(MapMesh.Door door) => Graffiti.PaintWalls.All.All(w => Vector3.Distance(w.Stand, door.At) > 6f);

    /// <summary>In the middle of the shop, or a step to the side when the house ends there.</summary>
    private static IEnumerable<MapMesh.Door> Along(MapMesh.Door door)
    {
        var side = new Vector3(door.Out.Z, 0f, -door.Out.X);
        return new[] { 0f, 0.5f, -0.5f, 1f, -1f }.Select(x => door with { At = door.At + side * x });
    }

    private static string StreetOf(MapLayout layout, MapMesh.Door door) => layout.Streets.MinBy(s => Streets.Distance(new(door.At.X + door.Out.X, door.At.Z + door.Out.Z), s.Line) - s.Width / 2f)!.Name;

    /// <param name="doors">The best first.</param>
    private static void Open(MapMesh mesh, Lots lots, Rampart rampart, string shop, IEnumerable<MapMesh.Door> doors, Func<MapMesh.Door, float, bool> wanted, float least)
    {
        var front = doors.Select(d => new ShopFront(shop, d))
            .FirstOrDefault(f => Room(f) is var room && room >= least && wanted(f.Door, room) && Free(mesh, f, Math.Min(room, 4f)))
            ?? throw new InvalidOperationException($"no room for the shop '{shop}'");
        // Nobody lives behind the counter, nor so close that it would be in the way.
        mesh.Doors.RemoveAll(d => Vector3.Distance(d.At, front.Door.At) < (TownShops.Goods.Contains(shop) ? 3f : 2.4f));
        Add(mesh, front);

        // How far one can go from the wall before the next obstacle. Zero without a straight wall behind.
        float Room(ShopFront f)
        {
            Vector2 P(float x, float z) { var p = f.Frame.At(x, 0f, z); return new(p.X, p.Z); }
            var across = new[] { -2f, -1f, 0f, 1f, 2f };
            if (across.Any(x => !lots.Occupied(P(x, -0.25f)) || lots.Occupied(P(x, 0.25f)))) return 0f;
            for (var z = 0.3f; z < 9f; z += 0.2f)
                if (across.Any(x => lots.Occupied(P(x, z)) || rampart.Covers(P(x, z)))) return z;
            return 9f;
        }
    }

    /// <summary>The counter with what lies on it, where there is room for certain.</summary>
    public static void Add(MapMesh mesh, ShopFront front)
    {
        mesh.Fronts.Add(front);
        mesh.Places.Add(("shop " + front.Shop, front.Customer + Vector3.UnitY * 0.1f, front.Degrees + 180f));
        Draw(mesh, front);
    }

    public static string SignOf(string shop) => "shop " + shop;

    /// <summary>No car, bin, notice board or known place where the stall goes.</summary>
    private static bool Free(MapMesh mesh, ShopFront front, float depth)
    {
        var f = front.Frame;
        (float X, float Y, float Z) In(Vector3 p) => (Vector3.Dot(p - f.Origin, f.Right), p.Y - f.Origin.Y, Vector3.Dot(p - f.Origin, f.Out));
        const float half = 2.4f;
        for (var i = 0; i + 2 < mesh.Solid.Count; i += 3)
        {
            if (Vector3.DistanceSquared(mesh.Solid[i], f.Origin) > 3600f) continue;
            var (a, b, c) = (In(mesh.Solid[i]), In(mesh.Solid[i + 1]), In(mesh.Solid[i + 2]));
            if (Apart(a.X, b.X, c.X, -half, half) || Apart(a.Y, b.Y, c.Y, 0.25f, 2.6f) || Apart(a.Z, b.Z, c.Z, 0.15f, depth - 0.4f)) continue;
            return false;
        }
        return mesh.Places.All(p => Vector3.Distance(p.At, front.Customer) > 4f);

        static bool Apart(float a, float b, float c, float from, float to) => Math.Max(a, Math.Max(b, c)) < from || Math.Min(a, Math.Min(b, c)) > to;
    }

    private static void Draw(MapMesh mesh, ShopFront front)
    {
        var f = front.Frame;
        switch (front.Shop)
        {
            case TownShops.Grocery:
                Counter(mesh, f, Paint.CounterWood);
                Awning(mesh, f, 0x2F6B4F, Paint.White);
                Sign(mesh, f, front.Shop);
                Grocery(mesh, f);
                break;
            case TownShops.Furniture:
                Counter(mesh, f, Paint.DarkCounter);
                Awning(mesh, f, 0x7A2F28, Paint.White);
                Sign(mesh, f, front.Shop);
                Furniture(mesh, f);
                break;
            // The services have a real sign on the wall: no awning, or nobody would see it.
            case TownShops.Barber:
                Counter(mesh, f, Paint.PaleCounter);
                Barber(mesh, f);
                break;
            case TownShops.Clothes:
                Counter(mesh, f, Paint.CounterWood);
                Clothes(mesh, f);
                break;
            case TownShops.Tattoo:
                Counter(mesh, f, Paint.Shade(Paint.DarkCounter, 0.6f));
                Tattoo(mesh, f);
                break;
            case TownShops.Pawn:
                Counter(mesh, f, Paint.DarkCounter);
                Awning(mesh, f, 0x22304A, 0xD8B04A);
                Sign(mesh, f, front.Shop);
                Pawn(mesh, f);
                break;
            case TownShops.Paint:
                Counter(mesh, f, Paint.SheetMetal);
                PaintDesk(mesh, f);
                break;
            // It is a building of its own, see SkateShack.
            case TownShops.Skate:
                break;
            case TownShops.Garden:
                Counter(mesh, f, Paint.CounterWood);
                Awning(mesh, f, 0x3F6B2E, Paint.White);
                Sign(mesh, f, front.Shop);
                Garden(mesh, f);
                break;
            case TownShops.Surgeon:
                Counter(mesh, f, Paint.PaleCounter);
                Awning(mesh, f, 0x4E8C8A, Paint.White);
                Sign(mesh, f, front.Shop);
                Surgeon(mesh, f);
                break;
            default:
                Market(mesh, f);
                break;
        }
    }

    private static void Sign(MapMesh mesh, Frame f, string shop)
    {
        // On the edge of the awning: on the wall behind it nobody would see it from the street.
        const float half = 1.05f, bottom = 2.54f, at = 2.48f;
        mesh.Box(f, -half - 0.04f, bottom - 0.04f, at - 0.05f, half + 0.04f, bottom + 2f * half / Ads.SignShape + 0.04f, at, Paint.DarkWood);
        mesh.Print(SignOf(shop), f, half, bottom, -half, bottom + 2f * half / Ads.SignShape, at + 0.006f);
    }

    private static void Counter(MapMesh mesh, Frame f, uint wood)
    {
        // A little into the ground: some streets lie lower.
        mesh.Box(f, -Half, -0.06f, Back, Half, 0.94f, Front, wood, true);
        mesh.Box(f, -Half - 0.05f, 0.94f, Back - 0.05f, Half + 0.05f, 1f, Front + 0.06f, Paint.Tray);
        mesh.At(Detail.Near, () =>
        {
            for (var i = 0; i < 4; i++)
            {
                var x = -Half + 0.08f + i * (2f * Half - 0.08f) / 4f;
                mesh.Box(f, x, 0.1f, Front, x + (2f * Half - 0.08f) / 4f - 0.08f, 0.86f, Front + 0.025f, Paint.Shade(wood, 1.12f), back: false);
            }
        });
    }

    /// <summary>A striped cloth from the wall, on two poles.</summary>
    private static void Awning(MapMesh mesh, Frame f, uint one, uint other)
    {
        const float half = 1.65f, deep = 2.45f, high = 2.95f, low = 2.5f, drop = 0.22f;
        const int stripes = 9;
        for (var i = 0; i < stripes; i++)
        {
            float x0 = -half + i * 2f * half / stripes, x1 = x0 + 2f * half / stripes;
            var color = i % 2 == 0 ? one : other;
            Vector3 a = f.At(x0, high, 0.05f), b = f.At(x1, high, 0.05f), c = f.At(x1, low, deep), d = f.At(x0, low, deep), e = f.At(x1, low - drop, deep), g = f.At(x0, low - drop, deep);
            foreach (var side in new[] { 1f, -1f })
            {
                mesh.Face(Vector3.UnitY * side, color, a, b, c, d);
                mesh.Face(f.Out * side, color, d, c, e, g);
            }
        }
        foreach (var x in new[] { -half + 0.05f, half - 0.05f }) mesh.Box(f, x - 0.03f, 0f, deep - 0.09f, x + 0.03f, low, deep - 0.03f, Paint.Iron, true);
        mesh.Light(f.At(0f, 2.35f, 1.3f));
        mesh.Turned(f.Moved(0f, 2.42f, 1.3f), Paint.LampGlass, 6, false, Surface.Lamp, new Ring(0f, 0.07f, 0.07f), new Ring(0.14f, 0.04f, 0.04f));
    }

    /// <summary>Goods side by side on the counter, facing the customers.</summary>
    private static void Row(MapMesh mesh, Frame f, float x, float step, float z, params Model[] goods)
    {
        for (var i = 0; i < goods.Length; i++) mesh.Put(f, x + i * step, 1f, z, goods[i]);
    }

    private static void Grocery(MapMesh mesh, Frame f)
    {
        mesh.At(Detail.Near, () =>
        {
            const float shelf = 1.015f;
            for (var i = 0; i < 4; i++) Tray(-1.2f + i * 0.46f, 1f, Back + 0.1f);
            for (var i = 0; i < 2; i++) mesh.Put(f, -1.08f + i * 0.17f, shelf, Back + 0.24f + i * 0.09f, Models.Banana, i * 35f - 10f);
            for (var i = 0; i < 6; i++) mesh.Put(f, -0.66f + i % 3 * 0.12f, shelf, Back + 0.2f + i / 3 * 0.15f, Models.Chili, i * 50f);
            for (var i = 0; i < 4; i++) mesh.Put(f, -0.17f + i % 2 * 0.18f, shelf, Back + 0.19f + i / 2 * 0.17f, Models.Donut, i * 20f);
            for (var i = 0; i < 6; i++) mesh.Put(f, 0.27f + i % 3 * 0.12f, shelf, Back + 0.2f + i / 3 * 0.14f, i < 3 ? Models.EnergyDrink : Models.Cuke);
        });
        // The till looks at whoever is behind the counter.
        mesh.Put(f, 1.02f, 1f, Back + 0.24f, Models.Computer.Times(0.62f), 180f);
        // Crates close one end: the way in is on the other side.
        mesh.Place(Prop.Crate, f.At(1.85f, 0f, 0.5f), Angle(f));
        mesh.At(Detail.Near, () => Tray(1.64f, 0.7f, 0.33f));
        for (var i = 0; i < 2; i++) mesh.Put(f, 1.77f + i * 0.17f, 0.715f, 0.46f + i * 0.09f, Models.Banana, 60f + i * 40f);

        void Tray(float x, float y, float z)
        {
            const float w = 0.42f, d = 0.36f, side = 0.015f;
            mesh.Box(f, x, y, z, x + w, y + side, z + d, Paint.Tray);
            foreach (var z0 in new[] { z, z + d - side }) mesh.Box(f, x, y + side, z0, x + w, y + 0.09f, z0 + side, Paint.Tray);
            foreach (var x0 in new[] { x, x + w - side }) mesh.Box(f, x0, y + side, z + side, x0 + side, y + 0.09f, z + d - side, Paint.Tray);
        }
    }

    private static void Furniture(MapMesh mesh, Frame f)
    {
        // An armchair closes one end, a tall clock stands on the other side.
        mesh.Put(f, 1.98f, 0f, 0.6f, Models.Armchair, -12f, true);
        mesh.Put(f, -1.95f, 0f, 0.27f, Models.GrandfatherClock, 0f, true);
        mesh.Put(f, -1f, 1f, Back + 0.27f, Models.TableLamp);
        mesh.Put(f, -0.4f, 1f, Back + 0.28f, Models.Radio);
        mesh.Put(f, 0.55f, 1f, Back + 0.2f, Models.Millie.Times(0.32f));
        mesh.Put(f, 1.1f, 1f, Back + 0.24f, Models.WallClock);
    }

    /// <summary>The striped pole, the chair, and what is needed for a shave.</summary>
    private static void Barber(MapMesh mesh, Frame f)
    {
        // Beside the counter, on a foot of its own: on the wall it would hide the window.
        var pole = f.Moved(-1.75f, 0f, 1.85f);
        mesh.Turned(pole, Paint.Iron, 10, true, new Ring(0f, 0.16f, 0.16f), new Ring(0.06f, 0.16f, 0.16f), new Ring(0.1f, 0.05f, 0.05f), new Ring(0.8f, 0.05f, 0.05f));
        mesh.Turned(pole.Moved(0f, 0.8f), 0xC8A24A, 10, false, new Ring(0f, 0.1f, 0.1f), new Ring(0.08f, 0.1f, 0.1f));
        var stripes = new uint[] { 0xB8322A, 0xF4F2EA, 0x2A4F9A, 0xF4F2EA };
        for (var i = 0; i < 12; i++) mesh.Turned(pole.Moved(0f, 0.88f + i * 0.07f), stripes[i % 4], 10, false, new Ring(0f, 0.08f, 0.08f), new Ring(0.07f, 0.08f, 0.08f));
        mesh.Turned(pole.Moved(0f, 1.72f), 0xC8A24A, 10, false, new Ring(0f, 0.1f, 0.1f), new Ring(0.07f, 0.1f, 0.1f), new Ring(0.16f, 0.03f, 0.03f));
        mesh.Put(f, 1.95f, 0f, 0.7f, Models.BarberChair, 0f, true);
        mesh.At(Detail.Near, () =>
        {
            // A mirror on its foot, and folded towels.
            mesh.Box(f, -1.15f, 1f, Back + 0.2f, -0.75f, 1.04f, Back + 0.32f, Paint.DarkCounter);
            mesh.Box(f, -1.15f, 1.04f, Back + 0.24f, -0.75f, 1.5f, Back + 0.28f, Paint.DarkCounter);
            mesh.Box(f, -1.11f, 1.08f, Back + 0.28f, -0.79f, 1.46f, Back + 0.285f, 0xC4D4DA, back: false);
            for (var i = 0; i < 3; i++) mesh.Box(f, 0.95f, 1f + i * 0.05f, Back + 0.12f, 1.25f, 1.045f + i * 0.05f, Back + 0.4f, i == 1 ? 0xBFD4E2u : 0xF4F2EAu);
        });
        Row(mesh, f, -0.55f, 0.16f, Back + 0.26f, Models.Mouthwash, Models.Mouthwash, Models.SprayBottle, Models.FluMedicine, Models.Iodine);
    }

    /// <summary>A rail with shirts on it, and caps and parcels on the counter.</summary>
    private static void Clothes(MapMesh mesh, Frame f)
    {
        const float left = 1.55f, right = 2.35f, deep = 0.45f, high = 1.6f;
        foreach (var x in new[] { left, right - 0.04f }) mesh.Box(f, x, 0f, deep - 0.02f, x + 0.04f, high, deep + 0.02f, Paint.Iron, true);
        mesh.Box(f, left, high, deep - 0.02f, right, high + 0.04f, deep + 0.02f, Paint.Iron);
        for (var i = 0; i < 8; i++) mesh.Put(f, left + 0.1f + i * 0.085f, high - 0.54f, deep, Models.Shirt, i % 3 * 4f - 4f, hung: true);
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { left, right - 0.04f }) mesh.Box(f, x, 0f, deep - 0.25f, x + 0.04f, 0.04f, deep + 0.25f, Paint.Iron);
        });
        Row(mesh, f, -1.15f, 0.26f, Back + 0.24f, Models.Parcel, Models.Parcel, Models.Parcel);
        mesh.Put(f, -1.02f, 1f + Models.Parcel.Space.Y, Back + 0.24f, Models.Parcel, 8f);
        mesh.Put(f, 0f, 1f, Back + 0.27f, Models.Cap, 90f);
        mesh.Put(f, 0.5f, 1f, Back + 0.27f, Models.Cap, -75f);
        mesh.Put(f, 1.08f, 1f, Back + 0.24f, Models.Computer.Times(0.55f), 180f);
    }

    /// <summary>Drawings on a board, ink, and a stool for whoever is brave.</summary>
    private static void Tattoo(MapMesh mesh, Frame f)
    {
        mesh.Put(f, 1.78f, -0.05f, 0.5f, Models.HazardBin, 0f, true);
        mesh.Put(f, 2.2f, -0.05f, 0.45f, Models.GasBottle, 20f, true);
        mesh.At(Detail.Near, () =>
        {
            mesh.Box(f, -1.2f, 1f, Back + 0.18f, -0.5f, 1.45f, Back + 0.22f, Paint.DarkCounter);
            for (var i = 0; i < 6; i++)
            {
                var (x, y) = (-1.16f + i % 3 * 0.22f, 1.04f + i / 3 * 0.2f);
                mesh.Box(f, x, y, Back + 0.22f, x + 0.18f, y + 0.17f, Back + 0.225f, 0xEFE8D6, back: false);
                mesh.Box(f, x + 0.05f, y + 0.04f, Back + 0.225f, x + 0.13f, y + 0.13f, Back + 0.229f, i % 2 == 0 ? 0x23252Cu : 0x8A2330u, back: false);
            }
        });
        mesh.Put(f, -0.25f, 1f, Back + 0.27f, Models.Radio);
        Row(mesh, f, 0.1f, 0.13f, Back + 0.27f, Models.Iodine, Models.FluMedicine, Models.Iodine, Models.Acid, Models.SprayPaint, Models.SprayPaint);
        mesh.Put(f, 1.1f, 1f, Back + 0.27f, Models.Mug, 30f);
    }

    /// <summary>What other people could not keep.</summary>
    private static void Pawn(MapMesh mesh, Frame f)
    {
        // A television on a chest closes one end.
        mesh.Box(f, 1.5f, 0f, 0.15f, 2.3f, 0.6f, 0.65f, Paint.CounterWood, true);
        mesh.At(Detail.Near, () => mesh.Box(f, 1.55f, 0.08f, 0.65f, 2.25f, 0.52f, 0.665f, Paint.DarkCounter, back: false));
        mesh.Put(f, 1.9f, 0.6f, 0.4f, Models.Television.Times(0.58f), 0f, true);
        mesh.At(Detail.Near, () =>
        {
            // A tray of rings and watches on dark velvet.
            mesh.Box(f, -0.35f, 1f, Back + 0.12f, 0.35f, 1.04f, Back + 0.46f, Paint.DarkCounter);
            mesh.Face(Vector3.UnitY, 0x3A1420, f.At(-0.32f, 1.042f, Back + 0.15f), f.At(0.32f, 1.042f, Back + 0.15f), f.At(0.32f, 1.042f, Back + 0.43f), f.At(-0.32f, 1.042f, Back + 0.43f));
            for (var i = 0; i < 10; i++)
                mesh.Turned(f.Moved(-0.26f + i % 5 * 0.13f, 1.042f, Back + 0.22f + i / 5 * 0.14f), i % 3 == 1 ? 0xC9CED0u : 0xD8B04Au, 8, false, new Ring(0f, 0.035f, 0.035f), new Ring(0.018f, 0.035f, 0.035f), new Ring(0.02f, 0.02f, 0.02f));
        });
        mesh.Put(f, -1f, 1f, Back + 0.28f, Models.Skateboard.Times(0.8f), 45f);
        mesh.Put(f, -0.56f, 1f, Back + 0.2f, Models.WallClock.Times(0.8f));
        mesh.Put(f, 0.6f, 1f, Back + 0.27f, Models.Radio);
        for (var i = 0; i < 3; i++) mesh.Put(f, 0.86f + i * 0.1f, 1f, Back + 0.27f, Models.GoldBar);
        mesh.Put(f, 1.25f, 1f, Back + 0.27f, Models.Flashlight);
    }

    /// <summary>A colour chart, tins and cans, and a mug.</summary>
    private static void PaintDesk(MapMesh mesh, Frame f)
    {
        mesh.At(Detail.Near, () =>
        {
            var colors = new uint[] { 0xB8322A, 0xD98A2B, 0xE0C23C, 0x3F7A4A, 0x2F6FA8, 0x6B3F8A };
            mesh.Box(f, -1.15f, 1f, Back + 0.12f, -0.45f, 1.015f, Back + 0.46f, 0xF4F2EA);
            for (var i = 0; i < 6; i++) mesh.Box(f, -1.11f + i % 3 * 0.22f, 1.015f, Back + 0.15f + i / 3 * 0.15f, -0.93f + i % 3 * 0.22f, 1.02f, Back + 0.27f + i / 3 * 0.15f, colors[i]);
        });
        Row(mesh, f, -0.2f, 0.15f, Back + 0.27f, Models.SprayPaint, Models.SprayPaint, Models.SprayPaint, Models.MotorOil, Models.MotorOil);
        mesh.Put(f, 1.15f, 1f, Back + 0.3f, Models.Mug, 30f);
    }

    /// <summary>A chair, a tray of tools, and two profiles on a board: before and after.</summary>
    private static void Surgeon(MapMesh mesh, Frame f)
    {
        mesh.Put(f, 1.95f, 0f, 0.7f, Models.BarberChair, 0f, true);
        mesh.At(Detail.Near, () =>
        {
            mesh.Box(f, -1.2f, 1f, Back + 0.18f, -0.46f, 1.5f, Back + 0.22f, Paint.Iron);
            for (var i = 0; i < 2; i++)
            {
                var x = -1.17f + i * 0.35f;
                mesh.Box(f, x, 1.03f, Back + 0.22f, x + 0.33f, 1.47f, Back + 0.225f, 0xEFF4F2, back: false);
                // Head, neck and shoulders. The first has more of a nose.
                Head(x + 0.17f, i == 0 ? 0.075f : 0.035f);
            }
            // Steel tools on a cloth.
            mesh.Box(f, 0.1f, 1f, Back + 0.12f, 0.62f, 1.012f, Back + 0.44f, 0x7FB0AC);
            for (var i = 0; i < 5; i++) mesh.Box(f, 0.15f + i * 0.09f, 1.012f, Back + 0.17f, 0.17f + i * 0.09f, 1.024f, Back + 0.34f + i % 2 * 0.05f, 0xC9CED0);
        });
        Row(mesh, f, -0.3f, 0.13f, Back + 0.26f, Models.Iodine, Models.FluMedicine, Models.Iodine);
        mesh.Put(f, 1.05f, 1f, Back + 0.24f, Models.Computer.Times(0.55f), 180f);

        void Head(float x, float nose)
        {
            const uint ink = 0x3C6E6C;
            const float z = Back + 0.225f;
            mesh.Box(f, x - 0.07f, 1.2f, z, x + 0.06f, 1.42f, z + 0.004f, ink, back: false);
            mesh.Box(f, x + 0.06f, 1.29f, z, x + 0.06f + nose, 1.33f, z + 0.004f, ink, back: false);
            mesh.Box(f, x - 0.035f, 1.12f, z, x + 0.03f, 1.2f, z + 0.004f, ink, back: false);
            mesh.Box(f, x - 0.13f, 1.06f, z, x + 0.12f, 1.12f, z + 0.004f, ink, back: false);
        }
    }

    /// <summary>Pots, bags of soil and a lamp: what grows is the customer's business.</summary>
    private static void Garden(MapMesh mesh, Frame f)
    {
        // The pots close one end, the way in is on the other side.
        mesh.Put(f, 1.95f, 0f, 0.5f, Models.MoisturePot, 0f, true);
        mesh.Put(f, 1.95f, 0f, 1.2f, Models.PlasticPot, 20f, true);
        mesh.At(Detail.Near, () =>
        {
            mesh.Grow(Plant.Leaves, f.At(1.95f, 0.4f, 0.5f), new(0.62f, 0.75f, 0.62f), 15f);
            mesh.Grow(Plant.Leaves, f.At(1.95f, 0.4f, 1.2f), new(0.5f, 0.5f, 0.5f), 70f);
        });
        // It hangs from the awning, as it does over a pot.
        mesh.Put(f, -0.95f, 2.1f, Back + 0.26f, Models.GrowLight, hung: true);
        Row(mesh, f, -0.5f, 0.33f, Back + 0.2f, Models.Soil, Models.LongLifeSoil);
        Row(mesh, f, 0.16f, 0.13f, Back + 0.26f, Models.Fertilizer, Models.SpeedGrow);
        Row(mesh, f, 0.5f, 0.2f, Back + 0.26f, Models.Jar, Models.Jar);
        mesh.Put(f, 1.08f, 1f, Back + 0.27f, Models.WateringCan, 90f);
    }

    /// <summary>A folding table under a lamp, that can disappear in a minute.</summary>
    private static void Market(MapMesh mesh, Frame f)
    {
        const float half = 0.95f, back = 1.35f, front = 1.81f, top = 0.84f;
        mesh.Box(f, -half, top - 0.04f, back, half, top, front, Paint.SheetMetal);
        mesh.Block(f.At(-half, 0f, front), f.At(half, 0f, front), f.At(half, top - 0.04f, front));
        mesh.Block(f.At(-half, 0f, front), f.At(half, top - 0.04f, front), f.At(-half, top - 0.04f, front));
        // For whoever walks: a full box, seen by nobody.
        mesh.BlockBox(f, -half, 0f, back, half, top, front);
        // A dark cloth down to the ground, with a piece of cardboard for a sign.
        mesh.Box(f, -half + 0.03f, 0.03f, front - 0.05f, half - 0.03f, top - 0.04f, front - 0.02f, 0x2A2C33);
        mesh.Print("shop market", f, 0.5f, 0.38f, -0.5f, 0.38f + 1f / Ads.SignShape, front + 0.005f);
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { -half + 0.03f, half - 0.07f }) mesh.Box(f, x, 0f, back + 0.02f, x + 0.04f, top - 0.04f, back + 0.06f, Paint.Iron);
            // A camping lamp.
            mesh.Turned(f.Moved(0.75f, top, back + 0.2f), Paint.Iron, 8, false, new Ring(0f, 0.08f, 0.08f), new Ring(0.05f, 0.08f, 0.08f));
            mesh.Turned(f.Moved(0.75f, top + 0.05f, back + 0.2f), Paint.LampGlass, 8, false, Surface.Lamp, new Ring(0f, 0.055f, 0.055f), new Ring(0.15f, 0.055f, 0.055f));
            mesh.Turned(f.Moved(0.75f, top + 0.2f, back + 0.2f), Paint.Iron, 8, false, new Ring(0f, 0.075f, 0.075f), new Ring(0.05f, 0.02f, 0.02f));
        });
        // Parcels without a name, and what nobody asks about.
        mesh.Put(f, -0.78f, top, back + 0.2f, Models.Parcel, 4f);
        mesh.Put(f, -0.5f, top, back + 0.2f, Models.Parcel, -6f);
        mesh.Put(f, -0.65f, top + Models.Parcel.Space.Y, back + 0.2f, Models.Parcel, 15f);
        for (var i = 0; i < 2; i++) mesh.Put(f, -0.25f + i * 0.1f, top, back + 0.22f, Models.GoldBar);
        mesh.Put(f, 0.07f, top, back + 0.22f, Models.Trimmers);
        mesh.Put(f, 0.27f, top, back + 0.22f, Models.Flashlight);
        mesh.Put(f, 0.45f, top, back + 0.22f, Models.Jar);
        mesh.Light(f.At(0.75f, 1.25f, back + 0.23f));
        mesh.Place(Prop.Crate, f.At(1.55f, 0f, 0.42f), Angle(f) + 6f);
        mesh.Place(Prop.GarbageBag, f.At(2.25f, 0f, 0.4f), 40f);
    }

    private static float Angle(Frame f) => MathF.Atan2(f.Out.X, f.Out.Z) * 180f / MathF.PI;
}
