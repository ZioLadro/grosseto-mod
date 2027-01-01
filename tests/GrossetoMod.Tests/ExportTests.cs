using System.Numerics;
using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Export;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Tests;

internal static class ExportTests
{
    private sealed class Port : IExportOutput
    {
        public List<string> Said { get; } = new();
        public int Left { get; private set; }
        public bool Busy { get; set; }
        public void Say(string textKey, object[] args, bool canAnswer) => Said.Add(textKey + (canAnswer ? "?" : ""));
        public void ClearAnswers() => Said.Add("clear");
        public bool Leave(int dollars)
        {
            if (Busy) return false;
            Left += dollars;
            return true;
        }
    }

    private static readonly ExportGoods Weed = new("ogkush", "OG Kush", 40f), Coke = new("coke", "Coca", 150f);

    private static int At(int day, int hour) => day * 1440 + hour * 60;

    private static (ExportDesk Desk, Port Port) Open(ExportState state, ExportRules? rules = null, int seed = 3, params ExportGoods[] goods)
    {
        var port = new Port();
        return (new ExportDesk(state, rules ?? new ExportRules(SeizedPercent: 0), port, new Random(seed), () => goods.Length == 0 ? new[] { Weed } : goods), port);
    }

    public static void ThePortWritesToWhoIsKnown()
    {
        var (desk, port) = Open(new ExportState());
        desk.Update(At(5, 12), 2, true);
        desk.Update(At(5, 12), 5, false);
        Check.Equal(0, desk.State.Next);
        desk.Update(At(5, 12), 3, true);
        Check.True(desk.State.Next > At(5, 12) && desk.State.Next <= At(6, 1), $"planned for {desk.State.Next}");
        desk.Update(At(6, 8), 3, true);
        desk.Update(At(6, 20), 3, true);
        Check.Equal(0, port.Said.Count);
        desk.Update(At(7, 9), 3, true);
        Check.Equal("first?", string.Join(" ", port.Said));
        Check.True(desk.State.Order is { Units: 100, ProductId: "ogkush", Accepted: false } && desk.Wanted == null, "order");
    }

    public static void ALoadIsFilledShippedAndPaid()
    {
        var (desk, port) = Open(new ExportState { Next = 1, Done = 1 });
        desk.Update(At(5, 12), 10, true);
        Check.Equal(0, desk.Ship(500, 4, 0, At(5, 12)));
        Check.True(desk.Answer(true, At(5, 13)) && !desk.Answer(false, At(5, 13)), "answer");
        Check.True(desk.Wanted is { Units: 200 } order && order.By == At(9, 13), "accepted");
        Check.Equal(0, desk.Ship(199, 4, 0, At(6, 12)));
        Check.Equal(200, desk.Ship(230, 4, 0, At(6, 12)));
        Check.Equal(0, desk.Ship(230, 4, 0, At(6, 12)));
        var load = desk.State.Load!;
        Check.Equal(6800, load.Pay);
        Check.True(load.Back >= At(8, 12) && load.Back <= At(10, 12), "days at sea");
        desk.Update(load.Back - 1, 10, true);
        Check.Equal(0, port.Left);
        port.Busy = true;
        desk.Update(load.Back, 10, true);
        desk.Update(load.Back + 1, 10, true);
        Check.True(port.Left == 0 && desk.State.Owed == 6800, "the crate was open");
        port.Busy = false;
        desk.Update(load.Back + 2, 10, true);
        desk.Update(load.Back + 3, 10, true);
        Check.True(port.Left == 6800 && desk.State is { Owed: 0, PaidThere: true, Done: 2 }, "paid once");
        Check.Equal("ask? clear yes.reply left paid", string.Join(" ", port.Said));
        // Nothing new as long as the money is there.
        desk.Update(At(30, 12), 10, true);
        Check.True(desk.State.Order == null, "asked with the money in the crate");
        desk.State.PaidThere = false;
        desk.Update(At(30, 14), 10, true);
        Check.True(desk.State.Order != null, "never again");
    }

    public static void ASeizedLoadPaysNothing()
    {
        var (desk, port) = Open(new ExportState { Next = 1 }, new ExportRules(SeizedPercent: 100));
        desk.Update(At(5, 12), 5, true);
        desk.Answer(true, At(5, 12));
        desk.Ship(200, 2, 0, At(5, 13));
        Check.True(desk.State.Load!.Seized, "settled when it leaves");
        desk.Update(At(9, 14), 5, true);
        Check.True(port.Left == 0 && desk.State is { Load: null, Owed: 0, Done: 0 } && port.Said[^1] == "seized" && desk.State.Next >= At(12, 14), "seized");
    }

    public static void NobodyWaitsForEver()
    {
        var (desk, port) = Open(new ExportState { Next = 1 });
        desk.Update(At(5, 12), 5, true);
        desk.Update(At(5, 20), 5, true);
        Check.True(desk.State.Order == null && !desk.Answer(true, At(5, 21)) && desk.State.Next >= At(8, 20), "no answer");
        desk.State.Next = 1;
        desk.Update(At(10, 12), 5, true);
        desk.Answer(false, At(10, 12));
        Check.True(desk.State.Order == null && port.Said[^1] == "no.reply", "refused");
        desk.State.Next = 1;
        desk.Update(At(20, 12), 5, true);
        desk.Answer(true, At(20, 12));
        desk.Update(At(24, 11), 5, true);
        Check.True(desk.Wanted != null, "too soon");
        desk.Update(At(24, 12), 5, true);
        Check.True(desk.State.Order == null && port.Said[^1] == "late", "late");
    }

    public static void NoTimeGoesByWhileTheModuleIsOff()
    {
        var (desk, _) = Open(new ExportState { Next = 1 });
        desk.Update(At(5, 12), 5, true);
        desk.Answer(true, At(5, 12));
        var saved = JsonSerializer.Deserialize<ExportState>(JsonSerializer.Serialize(desk.State))!;
        var (again, _) = Open(saved);
        again.Resume(At(25, 12));
        Check.Equal(At(29, 12), again.Wanted!.By);
        again.Ship(200, 2, 0, At(25, 13));
        again.Update(At(25, 13), 5, true);
        var left = again.State.Load!.Back - At(25, 13);
        again.Resume(At(40, 13));
        Check.Equal(left, again.State.Load.Back - At(40, 13));
    }

    public static void LoadsAreOfARightSize()
    {
        var rules = new ExportRules();
        for (var rank = 3; rank <= 10; rank++)
            for (var value = 5f; value < 900f; value += 5f)
                if (rules.Units(value, rank) is { } units)
                {
                    Check.True(units is >= 40 and <= 200 && units % 10 == 0, $"{units} units at ${value}");
                    Check.True(units * value <= rules.ValueMost, "too rich");
                }
        Check.True(rules.Units(150f, 3) == null && rules.Units(150f, 10) == 80 && rules.Units(0f, 10) == null && rules.Units(float.NaN, 10) == null, "limits");
        Check.True(ExportRules.Percent(0) == 70 && ExportRules.Percent(4) == 85 && ExportRules.Percent(2.5) == 80 && ExportRules.Percent(-1) == 70 && ExportRules.Percent(9) == 85, "percent");
        Check.True(rules.Seized(0) == 10 && rules.Seized(100) == 25 && new ExportRules(SeizedPercent: 0).Seized(100) == 0, "seized");
        // In jars of five, twenty to a slot, or one by one.
        Check.True(ExportRules.UnitsMost <= DeadDrops.PortSlots * 20, "a load does not fit in the crate");
    }

    /// <summary>The best of players, who accepts all and fills the crate on the day, against a town full of friends.</summary>
    public static void ClientsAreStillWorthMore()
    {
        const int weeks = 200;
        var port = new Port();
        var desk = new ExportDesk(new ExportState(), new ExportRules(), port, new Random(11), () => new[] { Weed, Coke });
        int seized = 0, loads = 0;
        for (var now = At(1, 7); now < weeks * 7 * 1440; now += 10)
        {
            desk.State.PaidThere = false;
            desk.Update(now, 10, true);
            desk.Answer(true, now);
            if (desk.Wanted is not { } order || desk.Ship(order.Units, 4, 0, now) == 0) continue;
            loads++;
            if (desk.State.Load!.Seized) seized++;
        }
        var town = new PlayedTown(7, 0.8, new Place("rv", "RV"));
        for (var minute = 7 * 60; minute < 52 * 7 * 1440; minute += 5) town.Step(minute);
        double abroad = port.Left / (double)weeks, here = town.Sold.Values.Sum(s => s.Money) / 52.0;
        Console.WriteLine($"  ${abroad:0} a week abroad in {loads / (double)weeks:0.00} loads, {seized * 100 / loads}% seized, against ${here:0} in town");
        Check.True(abroad > 2000 && abroad < here * 0.8, $"${abroad} abroad, ${here} in town");
        Check.True(seized * 100 / loads is >= 5 and <= 16, "seized too often, or never");
    }

    public static void NewsFromOthersAreChecked()
    {
        Check.True(ExportNews.TryDecode(new ExportNews().Encode(), out _), "nothing wanted");
        Check.True(ExportNews.TryDecode(new ExportNews { Product = "OG Kush", Units = 60, By = 900 }.Encode(), out var news) && news is { Product: "OG Kush", Units: 60, By: 900 }, "lost");
        Check.True(!ExportNews.TryDecode(new ExportNews { Product = "OG Kush", Units = 900 }.Encode(), out _), "too many");
        Check.True(!ExportNews.TryDecode(new ExportNews { Product = "", Units = 60 }.Encode(), out _) && !ExportNews.TryDecode(new byte[] { 1, 2 }, out _), "broken");
        var state = new ExportState { Order = new ExportOrder { ProductName = "OG Kush", Units = 60, By = 5 } };
        Check.True(ExportNews.Of(state).Product == null, "a request without an answer is not in the journal");
    }

    public static void TheCratesStandByTheRoad()
    {
        static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
        var town = PoliceTests.Town.Value;
        var spot = DeadDrops.Port;
        Check.True(town.Places.Any(p => p.Name == PortCrates.PlaceName), "no place");
        Check.Equal(5, town.Models.Count(m => Vector2.Distance(Flat(m.At), Flat(spot.Wall)) < 1.2f));
        Check.True(town.Props.All(p => Vector2.Distance(Flat(p.At), Flat(spot.Wall)) > 2.5f) && town.Doors.All(d => Vector3.Distance(d.At, spot.Wall) > 2.5f), "in the way");
        var solid = new Obstacles(town.Solid);
        Check.True(Enumerable.Range(3, 7).All(k => solid.Free(Flat(spot.Wall + spot.Out * k * 0.5f))), "cannot be reached");
        // Room for a van at the side of the road.
        Check.True(Enumerable.Range(0, 7).All(k => solid.Free(Flat(spot.Wall + spot.Out * (4f + k * 0.4f)))), "no room for a van");
    }

    public static void EveryLineHasItsText()
    {
        foreach (var language in new[] { "it", "en" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")))!;
            foreach (var key in new[] { "crate", "first", "ask", "yes", "no", "yes.reply", "no.reply", "late", "left", "seized", "paid", "quest", "quest.about", "quest.fill", "quest.sea", "quest.money" })
                Check.True(texts.ContainsKey("export." + key), $"{language}: export.{key}");
        }
    }
}
