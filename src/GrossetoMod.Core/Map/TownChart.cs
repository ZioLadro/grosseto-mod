using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>The town seen from above, for the map on the phone. Same colours as the game's own map.</summary>
public sealed class TownChart
{
    /// <summary>Side of the picture in pixels, as large as the game's map.</summary>
    public const int Size = 2048;
    /// <summary>Centre and half the side of the piece of ground on it, as far as the player can walk.</summary>
    public static readonly Vector2 Middle = OldTown.Middle;
    public const float Half = 224f;

    private const int Finer = 2;
    private const uint
        Fields = 0x4A6335, Garden = 0x55703D, Leaf = 0x3F562E, Road = 0x4C4C4C, Ground = 0x6E6E6E, Lane = 0x8C8C8C, Square = 0x9A9A9A,
        House = 0x383838, Gap = 0x4A4A4A, Outer = 0x434343, Landmark = 0x5B4638, LandmarkEdge = 0x7A5F4B, Wall = 0x6B4632, Walk = 0x8A6A4E, Home = 0x2F6FA8;

    /// <param name="Main">Always readable; the others only from close by.</param>
    public sealed record Spot(string Name, Vector2 At, bool Main);

    /// <summary>From the bottom left, row by row, 0xRRGGBB.</summary>
    public uint[] Pixels { get; }
    public IReadOnlyList<Spot> Spots { get; }

    private TownChart(uint[] pixels, IReadOnlyList<Spot> spots) => (Pixels, Spots) = (pixels, spots);

    /// <summary>Where a point of the town lies on the picture: 0,0 is the middle, the edges are half a unit away.</summary>
    public static Vector2 Place(Vector2 town) => (town - Middle) / (Half * 2f);

    public static TownChart Draw(string layoutJson)
    {
        var layout = MapLayout.Read(layoutJson, OldTown.Scale);
        var rampart = Rampart.Plan(layout);
        var sheet = new Sheet(Size * Finer);

        sheet.Fill(Whole(), Fields);
        bool Inside(Vector2 p) => Outline.Contains(layout.OuterWall, p);
        foreach (var street in layout.Streets)
            sheet.Line(street.Line, street.Foot ? 1.5f : street.Width, street.Foot ? Ground : Road);
        foreach (var lot in layout.Backdrop) Building(lot, Outer, Gap);

        sheet.Fill(layout.OuterWall, Ground);
        foreach (var green in layout.Greens.Where(g => Outline.Area(g.Outline) <= 2500f && Inside(Outline.Center(g.Outline)))) sheet.Fill(green.Outline, Garden);
        foreach (var street in layout.Streets.Where(s => s.Line.Any(Inside)))
            sheet.Line(street.Line, street.Foot ? 1.5f : street.Width, Lane, Inside);
        foreach (var square in layout.Squares.Where(s => Inside(Outline.Center(s.Outline)))) sheet.Fill(square.Outline, Square);
        foreach (var stretch in rampart.Stretches)
        {
            sheet.Fill(stretch.Foot, Wall);
            sheet.Fill(stretch.Top, Walk);
        }
        foreach (var passage in rampart.Passages)
            sheet.Line(new[] { passage.Middle(-1f), passage.Middle(passage.Length + 1f) }, 3f, Lane);
        foreach (var ramp in rampart.Ramps)
            sheet.Line(new[] { ramp.At + ramp.Out * Rampart.RampWidth / 2f, ramp.At + ramp.Along * Rampart.RampLength + ramp.Out * Rampart.RampWidth / 2f }, Rampart.RampWidth, Lane);
        foreach (var tree in layout.Trees) sheet.Dot(tree, 1.3f, Leaf);
        foreach (var lot in layout.Buildings.Where(b => !OldTown.InTheWay(b, rampart)))
        {
            if (lot.Id == Flat.HouseId) Building(lot, Home, Gap);
            else if (Monuments.Owns(lot.Id) || lot.Name.StartsWith("Cattedrale") || lot.Name.StartsWith("Chiesa") || lot.Name == "Palazzo Aldobrandeschi") Building(lot, Landmark, LandmarkEdge);
            else Building(lot, House, Gap);
        }
        return new TownChart(sheet.Shrink(Finer), Names(layout));

        void Building(MapLayout.Lot lot, uint color, uint edge)
        {
            sheet.Fill(lot.Outline, color);
            sheet.Line(lot.Outline.Append(lot.Outline[0]).ToList(), 0.3f, edge);
        }
    }

    private static List<Spot> Names(MapLayout layout)
    {
        var spots = new List<Spot>();
        void Add(string name, Vector2 at, bool main) => spots.Add(new Spot(name, at, main));
        void House(string plan, string name, bool main)
        {
            if (layout.Buildings.FirstOrDefault(b => b.Name == plan) is { } lot) Add(name, Outline.Center(lot.Outline), main);
        }
        Add("Piazza Dante", new Vector2(-3f, 7f), true);
        House("Cattedrale di San Lorenzo", "Duomo", true);
        House("Chiesa di San Francesco", "San Francesco", true);
        if (layout.Points.TryGetValue("Pozzo della Fortezza", out var fortress)) Add("Fortezza", fortress, true);
        foreach (var gate in layout.Gates) Add(gate.Name, (gate.From + gate.To) / 2f, gate.Name != "Porta alla Fortezza");
        foreach (var name in new[] { "Palazzo Aldobrandeschi", "Palazzo Comunale", "Teatro degli Industri", "Cassero Senese", "Cassero del Sale", "Museo archeologico e d'arte della Maremma", "Museo di storia naturale della Maremma", "Chiesa della Misericordia", "Chiesa di San Pietro" })
            House(name, name.Replace(" e d'arte della Maremma", "").Replace(" della Maremma", ""), false);
        foreach (var (name, at) in layout.Points.Where(p => p.Key.StartsWith("Bastione") || p.Key.StartsWith("Pozzo d") && p.Key != "Pozzo della Fortezza")) Add(name, at, false);
        foreach (var name in new[] { "Corso Carducci", "Via Mazzini", "Via Garibaldi" })
            if (layout.Streets.Where(s => s.Name == name).OrderByDescending(s => (s.Line[^1] - s.Line[0]).Length()).FirstOrDefault() is { } street)
                Add(name, street.Line[street.Line.Count / 2], false);
        return spots;
    }

    private static Vector2[] Whole() => new[] { Middle + new Vector2(-Half, -Half), Middle + new Vector2(Half, -Half), Middle + new Vector2(Half, Half), Middle + new Vector2(-Half, Half) };

    /// <summary>A plain painter: shapes in town metres, one colour per dot.</summary>
    private sealed class Sheet
    {
        private readonly int _side;
        private readonly byte[] _dots;
        private readonly List<uint> _colors = new();

        public Sheet(int side) => (_side, _dots) = (side, new byte[side * side]);

        public void Fill(IReadOnlyList<Vector2> outline, uint color, Func<Vector2, bool>? wanted = null)
        {
            var index = Index(color);
            var p = outline.Select(v => (Place(v) + new Vector2(0.5f)) * _side).ToArray();
            int first = Math.Max(0, (int)MathF.Floor(p.Min(v => v.Y))), last = Math.Min(_side - 1, (int)MathF.Ceiling(p.Max(v => v.Y)));
            var cuts = new List<float>();
            for (var y = first; y <= last; y++)
            {
                var middle = y + 0.5f;
                cuts.Clear();
                for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                    if (p[i].Y > middle != p[j].Y > middle) cuts.Add(p[i].X + (p[j].X - p[i].X) * (middle - p[i].Y) / (p[j].Y - p[i].Y));
                cuts.Sort();
                for (var k = 0; k + 1 < cuts.Count; k += 2)
                {
                    int from = Math.Max(0, (int)MathF.Ceiling(cuts[k] - 0.5f)), to = Math.Min(_side - 1, (int)MathF.Ceiling(cuts[k + 1] - 0.5f) - 1);
                    for (var x = from; x <= to; x++)
                        if (wanted == null || wanted(Back(x, y))) _dots[y * _side + x] = index;
                }
            }
        }

        /// <summary>A ribbon with round joints.</summary>
        public void Line(IReadOnlyList<Vector2> line, float width, uint color, Func<Vector2, bool>? wanted = null)
        {
            for (var i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                if ((b - a).Length() < 0.01f) continue;
                var along = Vector2.Normalize(b - a);
                var side = new Vector2(along.Y, -along.X) * width / 2f;
                // Only the streets that cross the walls need the slow test.
                var test = wanted == null || wanted(a - side) && wanted(a + side) && wanted(b - side) && wanted(b + side) ? null : wanted;
                Fill(new[] { a + side, b + side, b - side, a - side }, color, test);
                if (width > 1f && i > 0) Dot(a, width / 2f, color, test);
            }
        }

        public void Dot(Vector2 at, float radius, uint color, Func<Vector2, bool>? wanted = null) =>
            Fill(Enumerable.Range(0, 12).Select(i => at + new Vector2(MathF.Cos(i * MathF.PI / 6f), MathF.Sin(i * MathF.PI / 6f)) * radius).ToArray(), color, wanted);

        /// <summary>Several dots become one pixel: soft edges.</summary>
        public uint[] Shrink(int times)
        {
            var side = _side / times;
            var pixels = new uint[side * side];
            for (var y = 0; y < side; y++)
            for (var x = 0; x < side; x++)
            {
                uint r = 0, g = 0, b = 0;
                for (var i = 0; i < times * times; i++)
                {
                    var color = _colors[_dots[(y * times + i / times) * _side + x * times + i % times]];
                    r += color >> 16;
                    g += (color >> 8) & 255;
                    b += color & 255;
                }
                var n = (uint)(times * times);
                pixels[y * side + x] = r / n << 16 | g / n << 8 | b / n;
            }
            return pixels;
        }

        private Vector2 Back(int x, int y) => (new Vector2(x + 0.5f, y + 0.5f) / _side - new Vector2(0.5f)) * (Half * 2f) + Middle;

        private byte Index(uint color)
        {
            var i = _colors.IndexOf(color);
            if (i >= 0) return (byte)i;
            _colors.Add(color);
            return (byte)(_colors.Count - 1);
        }
    }
}
