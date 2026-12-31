using System.Numerics;
using System.Text;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Sting;

/// <summary>Checkpoints, calls by radio, officers in plain clothes.</summary>
public static class PolicingTests
{
    private const int Noon = 12 * 60;
    private static MapMesh Town => PoliceTests.Town.Value;
    private static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    public static void TheCheckpointMovesEveryDay()
    {
        var gates = Enumerable.Range(0, 90).Select(day => CheckpointPlan.GateAt(day * GameClock.Day + Noon)).ToList();
        for (var i = 1; i < gates.Count; i++) Check.True(gates[i] != gates[i - 1], $"the same gate on day {i}");
        Check.True(gates.GroupBy(g => g).All(g => g.Count() == 30) && gates.Distinct().Count() == 3, "one gate more than the others");
        Check.True(CheckpointPlan.GateAt(8 * 60 - 1) == null && CheckpointPlan.GateAt(8 * 60) != null && CheckpointPlan.GateAt(20 * 60 - 1) != null && CheckpointPlan.GateAt(20 * 60) == null, "hours");
    }

    public static void EveryCheckpointLeavesTheWayFree()
    {
        Check.Equal(3, Town.Checkpoints.Count);
        var solid = new Obstacles(Town.Solid);
        foreach (var point in Town.Checkpoints)
        {
            var barriers = point.Things.Where(t => t.Kind == Prop.PoliceBarrier).Select(t =>
            {
                var yaw = t.Degrees * MathF.PI / 180f;
                return (Middle: Flat(t.At), Along: new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw)));
            }).ToList();
            Check.Equal("2 4", $"{barriers.Count} {point.Things.Count(t => t.Kind == Prop.Cone)}");
            Check.True(barriers.All(b => Enumerable.Range(-35, 71).All(i => solid.Free(b.Middle + b.Along * i * 0.05f) && solid.Free(b.Middle + b.Along * i * 0.05f + new Vector2(b.Along.Y, -b.Along.X) * 0.15f))), $"{point.Gate}: a barrier in a wall");
            var ends = barriers.Select(b => new[] { -1f, 1f }.Select(s => b.Middle + b.Along * s * Checkpoint.BarrierLong / 2f).ToArray()).ToList();
            var (first, second) = (from a in ends[0] from b in ends[1] orderby Vector2.Distance(a, b) select (a, b)).First();
            Check.True(MathF.Abs(Vector2.Distance(first, second) - Checkpoint.Lane) < 0.01f, $"{point.Gate}: the lane is {Vector2.Distance(first, second)}");
            Check.True(solid.Fits((first + second) / 2f, point.Ahead, Checkpoint.Lane / 2f), $"{point.Gate}: something in the lane");
            for (var i = 0; i < CheckpointPlan.Officers; i++)
            {
                var name = CheckpointPlan.PostOf(point.Gate, i).Places.Single();
                var stand = Town.Places.Single(p => p.Name == name).At;
                Check.True(Enumerable.Range(0, 8).All(k => solid.Free(Flat(stand) + new Vector2(MathF.Cos(k * MathF.PI / 4f), MathF.Sin(k * MathF.PI / 4f)) * 0.5f)), $"{name}: no room");
                Check.True(Vector2.Distance(Flat(stand), point.Start + point.Ahead * point.Deep / 2f) < 13f, $"{name}: too far to stop anybody");
            }
            Check.True(point.Deep > 2f, $"{point.Gate}: only {point.Deep} m");
        }
    }

    public static void WhoGoesThroughAGateIsStopped()
    {
        foreach (var point in Town.Checkpoints)
        {
            var right = new Vector2(point.Ahead.Y, -point.Ahead.X);
            for (var x = -1.6f; x <= 1.6f; x += 0.4f)
            {
                var seen = Enumerable.Range(-20, 80).Count(i => point.Stops(Shapes.Ground(point.Start + point.Ahead * i * 0.25f + right * x, 0.1f)));
                Check.True(seen >= 8, $"{point.Gate}: runs through unseen");
            }
            Check.True(!point.Stops(Shapes.Ground(point.Start + point.Ahead, Rampart.Height)), $"{point.Gate}: stops who walks on the walls");
        }
    }

    public static void TheRadioCallTakesTimeAndCanBeCut()
    {
        RadioNews Run(RadioCall call, float from, float to, bool chased, bool officer)
        {
            var last = RadioNews.None;
            for (var t = from; t < to; t += 0.25f)
                if (call.Tick(t, chased, officer, 10f) is var news && news != RadioNews.None) last = news;
            return last;
        }
        var call = new RadioCall();
        Check.Equal(RadioNews.None, Run(call, 0f, 10f, true, true));
        Check.Equal(RadioNews.Starts, Run(call, 10f, 13f, true, true));
        Check.Equal(RadioNews.Through, Run(call, 13f, 15f, true, true));
        Check.Equal(RadioNews.None, Run(call, 15f, 100f, true, true));
        Check.Equal(RadioNews.None, Run(call, 100f, 101f, false, false));
        Check.Equal(RadioNews.Starts, Run(call, 101f, 112f, true, true));
        Check.Equal(RadioNews.Cut, Run(call, 112f, 113f, true, false));
        Check.Equal(RadioNews.None, Run(call, 113f, 122f, true, true));
        Check.Equal(RadioNews.Starts, Run(call, 122f, 124f, true, true));
        Check.Equal(RadioNews.Cut, Run(call, 124f, 125f, false, true));
        Check.Equal(RadioNews.None, Run(new RadioCall(), 0f, 60f, true, false));
    }

    public static void StrangersComeAsOftenAsAsked()
    {
        var visits = Enumerable.Range(0, 2000).Select(day => StrangerPlan.Of(77, day, 75, 40)).ToList();
        var come = visits.Where(v => v != null).Select(v => v!).ToList();
        Check.True(Math.Abs(come.Count / 20.0 - 75) < 4, $"{come.Count} of 2000 days");
        Check.True(Math.Abs(come.Count(v => v.Police) * 100.0 / come.Count - 40) < 4, "too many or too few officers");
        Check.True(come.All(v => v.From >= 10 * 60 && v.Until <= 24 * 60 && v.Quantity is >= 1 and <= 4), "hours or quantity");
        Check.True(come.Select(v => v.Place).Distinct().Count() == StrangerPlan.Places.Count && come.Select(v => v.Who).Distinct().Count() == StrangerPlan.Strangers, "always the same");
        Check.True(Enumerable.Range(0, 50).All(d => StrangerPlan.Of(77, d, 75, 40) == visits[d] && StrangerPlan.Of(77, d, 0, 40) == null), "changes when asked again");
        var day = visits.FindIndex(v => v != null);
        var state = new StrangerState { Seed = 77 };
        var at = day * GameClock.Day + visits[day]!.From;
        Check.True(StrangerPlan.Now(state, at, 75, 40) != null && StrangerPlan.Now(state, at - 1, 75, 40) == null && StrangerPlan.Now(state, at + StrangerPlan.Stays, 75, 40) == null, "hours");
        state.DoneDay = day;
        Check.True(StrangerPlan.Now(state, at, 75, 40) == null, "back after being served");
        Check.Equal(175, StrangerPlan.Price(35f, 4));
    }

    public static void StrangersHaveRoomAndWords()
    {
        var solid = new Obstacles(Town.Solid);
        foreach (var place in StrangerPlan.Places)
        {
            var spot = TownHomes.Spot(Town, place, StrangerPlan.SpotNumber);
            Check.True(solid.Free(Flat(spot)), $"{place}: no room");
            Check.True(Enumerable.Range(0, 20).All(n => Vector3.Distance(spot, TownHomes.Spot(Town, place, n)) > 0.5f), $"{place}: stands in a client");
        }
        foreach (var language in new[] { "it", "en" })
        {
            var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")));
            foreach (var key in new[] { "stranger.name", "stranger.bye", "stranger.thanks", "stranger.police", "police.radio", "officer.9", "officer.10" }) Check.True(texts.ContainsKey(key), $"{language}: {key}");
            foreach (var key in new[] { "stranger.hello", "stranger.sell" }) Check.True(new[] { "{0}", "{1}", "{2}" }.All(texts[key].Contains), $"{language}: {key}");
        }
    }

    public static void PacksAreNeverOpened()
    {
        string Of(int units, params (int, int)[] packs) => Packs.Choose(packs, units) is { } taken ? string.Join(" ", taken) : "no";
        Check.Equal("3", Of(3, (1, 5)));
        Check.Equal("2 1", Of(7, (1, 5), (5, 1)));
        Check.Equal("no", Of(3, (5, 2)));
        Check.Equal("no", Of(4, (1, 3)));
        Check.Equal("no", Of(1));
        Check.Equal("0 4", Of(4, (20, 1), (1, 9)));
    }

    public static void StrangerMessagesRoundTripAndGarbageIsRefused()
    {
        Check.True(StrangerNews.TryDecode(new StrangerNews { Who = 2, Police = true, ProductId = "ogkush", Quantity = 3, Price = 130 }.Encode(), out var news) && news is { Who: 2, Police: true, Price: 130 }, "news");
        Check.True(StrangerAsk.TryDecode(new StrangerAsk { Seller = "abc" }.Encode(), out var ask) && ask.Seller == "abc" && StrangerAsk.TryDecode(new StrangerAsk().Encode(), out _), "ask");
        foreach (var bad in new[] { "", "null", "[]", "{\"Who\":3}", "{\"Quantity\":-1}", "{\"Price\":-5}", "{\"ProductId\":null}" }) Check.True(!StrangerNews.TryDecode(Encoding.UTF8.GetBytes(bad), out _), $"accepted {bad}");
        Check.True(!StrangerAsk.TryDecode(Encoding.UTF8.GetBytes("{\"Seller\":\"\"}"), out _), "accepted nobody");
    }
}
