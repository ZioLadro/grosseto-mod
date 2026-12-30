using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;
using System.Numerics;

namespace GrossetoMod.Tests;

public static class CurfewTests
{
    private static int At(int day, int hour, int minute = 0) => day * GameClock.Day + hour * 60 + minute;

    public static void EveryPostIsAKnownPlace()
    {
        foreach (var post in CurfewPlan.Posts)
            foreach (var name in post.Places) Check.True(PoliceTests.Town.Value.Places.Any(p => p.Name == name), $"{post.Gate}: unknown place '{name}'");
    }

    public static void TheBoardStandsInTheOpen()
    {
        var town = PoliceTests.Town.Value;
        var at = PiazzaDante.Board;
        var taken = new Obstacles(town.Solid);
        for (var x = -1.25f; x <= 1.25f; x += 0.25f)
            for (var z = -1.25f; z <= 1.25f; z += 0.25f)
                Check.True(taken.Free(new Vector2(at.X + x, at.Z + z)), $"something {x} {z} from the board");
        foreach (var place in town.Places) Check.True(Vector3.Distance(place.At, at) > 2f, "in the way at " + place.Name);
    }

    public static void OneGateIsFreeAndItChangesEveryNight()
    {
        for (var day = 0; day < 9; day++)
        {
            var guarded = Enumerable.Range(0, CurfewPlan.Guards).Select(g => CurfewPlan.Of(g, At(day, 22))!.Gate).ToList();
            Check.Equal(CurfewPlan.Guards, guarded.Distinct().Count());
            var open = CurfewPlan.Open(At(day, 22)).Gate;
            Check.True(!guarded.Contains(open), "the free gate is guarded");
            Check.True(open != CurfewPlan.Open(At(day + 1, 22)).Gate, "the same gate two nights in a row");
        }
    }

    public static void AGuardKeepsThePostUntilDawn()
    {
        for (var day = 0; day < 6; day++)
            for (var g = 0; g < CurfewPlan.Guards; g++)
            {
                var gate = CurfewPlan.Of(g, At(day, 21))!.Gate;
                foreach (var minute in new[] { At(day, 23, 59), At(day + 1, 0), At(day + 1, 4, 59) }) Check.Equal(gate, CurfewPlan.Of(g, minute)?.Gate);
                Check.Equal<CurfewPlan.Post?>(null, CurfewPlan.Of(g, At(day + 1, 5)));
                Check.Equal<CurfewPlan.Post?>(null, CurfewPlan.Of(g, At(day, 20, 59)));
            }
        Check.Equal<CurfewPlan.Post?>(null, CurfewPlan.Of(CurfewPlan.Guards, At(2, 23)));
    }
}
