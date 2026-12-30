using System.Numerics;
using GrossetoMod.Core.Map;

public static class SmallMapTests
{
    private static readonly Lazy<string> Json = new(() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json")));
    private static readonly Lazy<MapMesh> Town = new(() => OldTown.Build(Json.Value));
    private static readonly Lazy<uint[]> View = new(() => AerialView.Take(Town.Value, 2));
    private static readonly Lazy<TownNames> Names = new(() =>
    {
        var layout = OldTown.Plan(Json.Value);
        return new TownNames(layout, TownChart.Names(layout), Town.Value.Shops);
    });

    private static Vector3 At(Vector2 town)
    {
        var p = (TownChart.Place(town) + new Vector2(0.5f)) * AerialView.Size;
        var sum = Vector3.Zero;
        for (var i = 0; i < 25; i++)
        {
            var c = View.Value[((int)p.Y + i / 5 - 2) * AerialView.Size + (int)p.X + i % 5 - 2];
            sum += new Vector3(c >> 16 & 255, c >> 8 & 255, c & 255) / 25f;
        }
        return sum;
    }

    public static void ThePictureFromAboveLiesWhereTheTownDoes()
    {
        var flat = new Flat(OldTown.Plan(Json.Value));
        var roof = At(new Vector2(flat.Inside.X, flat.Inside.Z));
        Check.True(roof.X > roof.Y * 1.25f, $"no tiles above the flat: {roof}");
        var square = At(new Vector2(6f, 6f));
        Check.True(MathF.Abs(square.X - square.Z) < 30f, $"the square is not grey: {square}");
        var field = At(TownChart.Middle + new Vector2(-150f, 185f));
        Check.True(field.Y > field.Z * 1.2f, $"no grass outside the walls: {field}");
    }

    public static void NoShadowComesFromNowhere()
    {
        // Thousands of little things in one place. A row that only touches a tip once ran across the whole town.
        var mesh = new MapMesh();
        var (middle, half) = (TownChart.Middle, TownChart.Half);
        mesh.Face(Vector3.UnitY, 0x808080, new Vector3(middle.X - half, 0f, middle.Y - half), new Vector3(middle.X + half, 0f, middle.Y - half), new Vector3(middle.X + half, 0f, middle.Y + half), new Vector3(middle.X - half, 0f, middle.Y + half));
        var random = new Random(5);
        Vector3 Near(float y) => new(middle.X + (float)random.NextDouble() * 10f, y, middle.Y + (float)random.NextDouble() * 10f);
        for (var i = 0; i < 6000; i++) mesh.Face(Vector3.UnitY, 0x808080, Near(4f), Near(4.5f), Near(5f));
        var view = AerialView.Take(mesh, 2);
        var ground = view[0];
        for (var y = 0; y < AerialView.Size; y += 1)
        for (var x = 0; x < AerialView.Size; x += 16)
            if (x < AerialView.Size / 2 - 2 || x > AerialView.Size / 2 + 150) Check.True(view[y * AerialView.Size + x] == ground, $"something at {x},{y}");
    }

    public static void ThePackedPictureLooksTheSame()
    {
        const int side = 64;
        var pixels = new uint[side * side];
        for (var i = 0; i < pixels.Length; i++) pixels[i] = (uint)(i % side * 3) << 16 | (uint)(i / side * 3) << 8 | 90;
        var packed = AerialView.Pack(pixels, side, 1);
        Check.Equal(AerialView.PackedLength(side), packed.Length);
        // 16 x 16 blocks, then 8, 4, 2, 1 and the two smallest copies.
        Check.Equal((256 + 64 + 16 + 4 + 1 + 1 + 1) * 8, packed.Length);
        for (var i = 0; i < pixels.Length; i++)
        {
            int x = i % side, y = i / side, block = (y / 4 * (side / 4) + x / 4) * 8;
            ushort a = BitConverter.ToUInt16(packed, block), b = BitConverter.ToUInt16(packed, block + 2);
            var step = BitConverter.ToUInt32(packed, block + 4) >> (y % 4 * 4 + x % 4) * 2 & 3;
            Check.True(a >= b, "a block with a hole in it");
            var color = step switch { 0 => AerialView.Long(a), 1 => AerialView.Long(b), 2 => Vector3.Lerp(AerialView.Long(a), AerialView.Long(b), 1f / 3f), _ => Vector3.Lerp(AerialView.Long(a), AerialView.Long(b), 2f / 3f) };
            Check.True(Vector3.Distance(color, new Vector3(x * 3, y * 3, 90)) < 16f, $"{x},{y} became {color}");
        }
    }

    public static void TheKeyGoesThroughTheZoomsAndOff()
    {
        var seen = new List<int> { 1 };
        for (var i = 0; i < 4; i++) seen.Add(SmallMap.Next(seen[^1]));
        Check.Equal("1,2,3,0,1", string.Join(",", seen));
        Check.Equal(0, SmallMap.Next(99));
    }

    public static void WhatIsAheadIsUp()
    {
        void Near(Vector2 wanted, Vector2 got) => Check.True(Vector2.Distance(wanted, got) < 0.01f, $"{got} instead of {wanted}");
        var here = new Vector2(10f, 20f);
        Near(new Vector2(0f, 6f), SmallMap.Place(here + new Vector2(0f, 3f), here, 0f, 2f));
        // Looking east, the east is ahead and the north on the left.
        Near(new Vector2(0f, 6f), SmallMap.Place(here + new Vector2(3f, 0f), here, 90f, 2f));
        Near(new Vector2(-6f, 0f), SmallMap.Place(here + new Vector2(0f, 3f), here, 90f, 2f));
        Near(new Vector2(50f, 25f), SmallMap.OnEdge(new Vector2(200f, 100f), 50f));
        Near(new Vector2(20f, 10f), SmallMap.OnEdge(new Vector2(20f, 10f), 50f));
    }

    public static void NamesOnTheSmallMapDoNotCover()
    {
        SmallMap.Label Of(int id, Rank rank, float x, float y) => new(id, rank, new Vector2(x, y), new Vector2(60f, 14f));
        var none = new HashSet<int>();
        // The important one wins, the one off the edge stays out.
        Check.Equal("1,3", string.Join(",", SmallMap.Choose(new[] { Of(0, Rank.Shop, 0f, 0f), Of(1, Rank.Main, 10f, 5f), Of(2, Rank.Street, 95f, 0f), Of(3, Rank.Street, 0f, 60f) }, none, 100f, 10)));
        // Between two alike, the one that is already there.
        Check.Equal("5", string.Join(",", SmallMap.Choose(new[] { Of(4, Rank.Shop, 0f, 0f), Of(5, Rank.Shop, 20f, 0f) }, new HashSet<int> { 5 }, 100f, 10)));
        Check.Equal(2, SmallMap.Choose(Enumerable.Range(0, 9).Select(i => Of(i, Rank.Shop, 0f, i * 20f - 80f)), none, 100f, 2).Count);
    }

    public static void EveryStreetAndShopHasItsName()
    {
        var names = Names.Value.All;
        Check.True(names.Count(n => n.Rank == Rank.Shop) > 180, "shops are missing");
        Check.True(names.Where(n => n.Rank == Rank.Street).Select(n => n.Text).Distinct().Count() > 50, "streets are missing");
        foreach (var name in new[] { "Piazza Dante", "Duomo", "Corso Carducci", "Piazza del Sale", "Palazzo Aldobrandeschi" })
            Check.True(names.Any(n => n.Text == name), $"{name} is missing");
        foreach (var name in names) Check.True(MathF.Abs(TownChart.Place(name.At).X) < 0.5f && MathF.Abs(TownChart.Place(name.At).Y) < 0.5f, $"{name.Text} is off the map");
        foreach (var g in names.Where(n => n.Rank != Rank.Street).GroupBy(n => n.Text)) Check.True(g.Count() == 1, $"{g.Key} is there twice");
    }

    public static void ThePlayerKnowsWhereTheyAre()
    {
        Check.Equal("Piazza Dante", Names.Value.Where(new Vector2(6f, 6f), 0f));
        var layout = OldTown.Plan(Json.Value);
        var corso = layout.Streets.First(s => s.Name == "Corso Carducci").Line;
        var at = corso[corso.Count / 2];
        Check.True(Names.Value.Where(at, 0f) is { Length: > 0 }, "nowhere, in the middle of the Corso");
        var top = Rampart.Plan(layout).Stretches[0].Top;
        var up = Names.Value.Where(Outline.Center(top), Rampart.Height);
        Check.True(up == "Mura Medicee" || up!.StartsWith("Bastione"), $"on the walls it says {up}");
    }
}
