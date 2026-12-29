using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Every shop of the real town gets one sign, on the shop window nearest to where it really is.</summary>
public static class RealShops
{
    /// <summary>In real metres further away it would be in another street.</summary>
    private const float Farthest = 40f * OldTown.Scale;

    public static string SignOf(string name) => "sign " + name;

    /// <param name="mesh">With all its shop windows: only the ones without a name of their own change.</param>
    public static void Name(MapMesh mesh, MapLayout layout)
    {
        var generic = Ads.Shops.Select(s => s.Name).ToHashSet();
        var windows = Enumerable.Range(0, mesh.Pictures.Count).Where(i => generic.Contains(mesh.Pictures[i].Name)).ToList();
        Vector2 At(int i) => new((mesh.Pictures[i].A.X + mesh.Pictures[i].B.X) / 2f, (mesh.Pictures[i].A.Z + mesh.Pictures[i].B.Z) / 2f);
        var pairs = from shop in layout.Shops from i in windows let far = Vector2.Distance(shop.At, At(i)) where far < Farthest orderby far select (shop.Name, i);
        var (named, taken) = (new HashSet<string>(), new HashSet<int>());
        foreach (var (name, i) in pairs.ToList())
        {
            if (named.Contains(name) || taken.Contains(i)) continue;
            named.Add(name);
            taken.Add(i);
            mesh.Pictures[i] = mesh.Pictures[i] with { Name = SignOf(name) };
        }
    }
}
