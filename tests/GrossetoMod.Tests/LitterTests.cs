using System.Numerics;
using GrossetoMod.Core.Map;

public static class LitterTests
{
    private static MapMesh Town => PoliceTests.Town.Value;

    public static void RubbishLiesWhereOneCanWalk()
    {
        Check.True(Town.Litter.Count > 1200, $"only {Town.Litter.Count} places");
        var solid = new Obstacles(Town.Solid);
        foreach (var p in Town.Litter)
        {
            Check.True(solid.Free(p), $"something stands at {p}");
            Check.True(Outline.Contains(Town.Outer, p), $"{p} is outside the walls");
            Check.True(Town.Fronts.All(f => Vector2.Distance(new(f.Clerk.X, f.Clerk.Z), p) > 2f), $"{p} is behind a counter");
        }
        // Everywhere, and not only on the Corso.
        foreach (var name in new[] { "Piazza Dante", "Corso Carducci", "Via Mazzini", "Via Garibaldi" })
        {
            var at = Town.Places.First(p => p.Name == name).At;
            Check.True(Town.Litter.Count(p => Vector2.Distance(new(at.X, at.Z), p) < 25f) >= 15, $"{name} is too clean");
        }
    }

    public static void AFifthComesBackEveryNight()
    {
        Check.Equal(220, Litter.Missing(220, 0, 900, true));
        Check.Equal(44, Litter.Missing(220, 0, 900, false));
        Check.Equal(20, Litter.Missing(220, 200, 900, false));
        Check.Equal(0, Litter.Missing(220, 260, 900, false));
        // The rubbish of Hyland Point is never thrown away to make room.
        Check.Equal(100, Litter.Missing(220, 0, Litter.Ceiling - 100, true));
        Check.Equal(0, Litter.Missing(220, 0, 2000, false));
        Check.Equal(1, Litter.Missing(3, 0, 0, false));
        Check.Equal(0, Litter.Missing(0, 0, 0, true));
    }

    public static void PiecesDoNotLieOnEachOther()
    {
        var there = Town.Litter.Take(60).ToList();
        var chosen = Litter.Pick(Town.Litter, 220, there, new Random(3));
        Check.Equal(220, chosen.Count);
        var all = there.Concat(chosen).ToList();
        foreach (var p in chosen) Check.Equal(1, all.Count(q => Vector2.Distance(p, q) < Litter.Apart));
        // No more than there is room for, and no endless search.
        Check.True(Litter.Pick(Town.Litter, 100000, there, new Random(3)).Count < Town.Litter.Count, "more than the places");
        Check.Equal(0, Litter.Pick(Array.Empty<Vector2>(), 5, there, new Random(3)).Count);
    }
}
