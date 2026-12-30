using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Gives the shop windows of the town to the real shops of Grosseto: each shop once, where it really is or at least in its street.</summary>
public static class RealShops
{
    /// <summary>In real metres further away it would be in another street.</summary>
    private const float Farthest = 40f * OldTown.Scale;

    /// <summary>Windows of one house next to each other are one shop, up to this many.</summary>
    private const int Widest = 3;

    private const float NextTo = 4.2f, Pavement = 1.5f;

    private sealed record Premises(List<ShopWindow> Windows, Vector2 At, string Street);

    public static string SignOf(string name) => "sign " + name;

    /// <param name="hidden">Where nobody can stand.</param>
    public static void Open(MapMesh mesh, MapLayout layout, Func<Vector2, bool> hidden)
    {
        var free = Find(mesh, layout, hidden);
        var shops = new Dictionary<Premises, Signs.Sign>();
        void Give(Premises to, Signs.Sign shop)
        {
            shops[to] = shop;
            free.Remove(to);
        }

        var left = Signs.All.ToDictionary(s => s.Name);
        var pairs = from shop in layout.Shops where left.ContainsKey(shop.Name)
                    from p in free let far = Vector2.Distance(shop.At, p.At) where far < Farthest orderby far select (shop.Name, p);
        foreach (var (name, p) in pairs.ToList())
            if (!shops.ContainsKey(p) && left.Remove(name, out var shop)) Give(p, shop);

        // The others as far as possible from each other, first in their own street.
        float Room(Premises p) => shops.Count == 0 ? 0f : shops.Keys.Min(o => Vector2.Distance(o.At, p.At));
        foreach (var shop in Signs.All.Where(s => s.Street != "" && left.ContainsKey(s.Name)))
            if (free.Where(p => p.Street == shop.Street).MaxBy(Room) is { } there)
            {
                left.Remove(shop.Name);
                Give(there, shop);
            }
        foreach (var shop in Signs.All.Where(s => left.ContainsKey(s.Name)))
            if (free.MaxBy(Room) is { } anywhere) Give(anywhere, shop);

        mesh.Shops.AddRange(shops.Select(s => (s.Value.Name, s.Key.At)));
        foreach (var (p, shop) in shops)
        {
            var middle = p.Windows[p.Windows.Count / 2];
            mesh.ShopDoors[shop.Name] = new MapMesh.Door(middle.Wall.Frame.At(middle.Center, 0f, 0f), middle.Wall.Frame.Out);
        }
        var drawn = new HashSet<ShopWindow>();
        mesh.At(Detail.Near, () =>
        {
            foreach (var (p, shop) in shops)
                for (var i = 0; i < p.Windows.Count; i++)
                {
                    Raised(mesh, p.Windows[i], w => w.Draw(shop, i == p.Windows.Count / 2));
                    drawn.Add(p.Windows[i]);
                }
            foreach (var w in mesh.Windows.Where(w => !drawn.Contains(w.Window))) Raised(mesh, w.Window, x => x.DrawEmpty());
        });
    }

    private static void Raised(MapMesh mesh, ShopWindow window, Action<ShopWindow> draw)
    {
        var before = mesh.Rise;
        mesh.Rise = mesh.Windows.First(w => ReferenceEquals(w.Window, window)).Rise;
        draw(window);
        mesh.Rise = before;
    }

    /// <summary>What gives onto a street or a square: more than half of the windows look onto closed courtyards.</summary>
    private static List<Premises> Find(MapMesh mesh, MapLayout layout, Func<Vector2, bool> hidden)
    {
        var found = new List<Premises>();
        foreach (var wall in mesh.Windows.Where(w => w.Rise == 0f).Select(w => w.Window).GroupBy(w => w.Wall))
        {
            var row = new List<ShopWindow>();
            void Close()
            {
                if (row.Count > 0) found.Add(new Premises(row, Before(row[row.Count / 2]), StreetOf(layout, Before(row[row.Count / 2]))!));
                row = new List<ShopWindow>();
            }
            foreach (var w in wall.OrderBy(w => w.Center))
            {
                if (hidden(Before(w)) || StreetOf(layout, Before(w)) == null) continue;
                if (row.Count == Widest || row.Count > 0 && w.Center - row[^1].Center > NextTo) Close();
                row.Add(w);
            }
            Close();
        }
        return found;
    }

    private static Vector2 Before(ShopWindow w)
    {
        var p = w.Wall.Frame.At(w.Center, 0f, 1f);
        return new Vector2(p.X, p.Z);
    }

    /// <summary>Null in a courtyard.</summary>
    public static string? StreetOf(MapLayout layout, Vector2 at)
    {
        if (layout.Squares.FirstOrDefault(s => s.Name != "" && Outline.Contains(s.Outline, at)) is { } square) return square.Name;
        var (far, name) = layout.Streets.Select(s => (Vector2.Distance(Streets.Nearest(at, s.Line), at) - s.Width / 2f, s.Name)).MinBy(s => s.Item1);
        return far < Pavement ? name : null;
    }
}
