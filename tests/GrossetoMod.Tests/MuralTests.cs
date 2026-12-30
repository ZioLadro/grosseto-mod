using System.Text.Json;
using GrossetoMod.Core.Graffiti;
using GrossetoMod.Core.Net;

namespace GrossetoMod.Tests;

internal static class MuralTests
{
    private sealed class Phone : IMuralOutput
    {
        public List<string> Said { get; } = new();
        public int Paid { get; private set; }
        public void Say(string from, string textKey, object[] args, bool canAnswer) => Said.Add(textKey + (canAnswer ? "?" : ""));
        public void ClearAnswers(string from) => Said.Add("clear");
        public void Pay(int dollars) => Paid += dollars;
    }

    private static int At(int day, int hour) => day * 1440 + hour * 60;

    private static readonly PaintWall Wall = PaintWalls.All[2];

    private static (MuralDesk Desk, Phone Phone) Open(MuralState state)
    {
        var phone = new Phone();
        return (new MuralDesk(state, new MuralRules(), phone, new Random(3)), phone);
    }

    private static bool Ask(MuralDesk desk, int now, int rank = 0, int there = 0) => desk.Update(now, rank, true, () => new[] { "fedem" }, () => new[] { (Wall, there) });

    public static void NobodyAsksBeforeTheFirstWall()
    {
        var (desk, _) = Open(new MuralState());
        Check.True(!desk.Update(At(5, 12), 0, false, () => new[] { "fedem" }, () => new[] { (Wall, 0) }) && desk.State.Next == 0, "too early");
        Check.True(!Ask(desk, At(6, 12)) && desk.State.Next >= At(8, 12) && desk.State.Next <= At(10, 12), $"planned for {desk.State.Next}");
        Check.True(!Ask(desk, At(11, 8)) && !Ask(desk, At(11, 20)) && Ask(desk, At(12, 9)), "wrong hours");
    }

    public static void AnOrderIsAcceptedPaintedAndPaid()
    {
        var (desk, phone) = Open(new MuralState { Next = 1 });
        Check.True(Ask(desk, At(5, 12), 10), "no order");
        var order = desk.State.Order!;
        Check.True(order.Pay == 600 && order.Color is >= 1 and <= 8 && desk.Waiting == "fedem" && desk.Ordered == null, "order");
        Check.True(!desk.Answer("ciaccino", true, At(5, 13)) && desk.Answer("fedem", true, At(5, 13)) && !desk.Answer("fedem", false, At(5, 13)), "answer");
        Check.True(desk.Ordered == Wall && desk.Waiting == null && order.By == At(7, 13), "accepted");
        Check.True(!desk.Judge(new Coat(24, 100), At(5, 14), true) && !desk.Judge(new Coat(60, 49), At(5, 14), true) && !desk.Judge(new Coat(3, 3), At(5, 14), false) && phone.Paid == 0, "too little");
        Check.True(desk.Judge(new Coat(25, 50), At(5, 15), true) && !desk.Judge(new Coat(25, 50), At(5, 15), true) && phone.Paid == 600, "paid once");
        Check.Equal("ask? clear yes.reply more color done", string.Join(" ", phone.Said));
        Check.True(desk.State.Order == null && desk.State.Next >= At(7, 15), "the next one");
    }

    public static void OrdersDoNotWaitForEver()
    {
        var (desk, phone) = Open(new MuralState { Next = 1 });
        Ask(desk, At(5, 12));
        Ask(desk, At(5, 17));
        Check.True(desk.State.Order != null, "gone too soon");
        Ask(desk, At(5, 18));
        Check.True(desk.State.Order == null && !desk.Answer("fedem", true, At(5, 19)), "still there");
        desk.State.Next = 1;
        Ask(desk, At(8, 12));
        desk.Answer("fedem", false, At(8, 13));
        Check.True(desk.State.Order == null, "refused");
        desk.State.Next = 1;
        Ask(desk, At(12, 12));
        desk.Answer("fedem", true, At(12, 13));
        // Two days with the module off do not count.
        desk.State.Seen = At(12, 13);
        desk.Resume(At(14, 13));
        Ask(desk, At(16, 12));
        Check.True(desk.Ordered != null, "the time off counts");
        Ask(desk, At(16, 13));
        Check.True(desk.State.Order == null && phone.Paid == 0, "late");
        Check.Equal("ask? clear ask? clear no.reply ask? clear yes.reply late", string.Join(" ", phone.Said));
    }

    public static void TheColourAlreadyThereIsNeverAsked()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var desk = new MuralDesk(new MuralState { Next = 1 }, new MuralRules(), new Phone(), new Random(seed));
            var there = 1 + seed % 8;
            Ask(desk, At(5, 12), 0, there);
            Check.True(desk.State.Order!.Color is >= 1 and <= 8 && desk.State.Order.Color != there, $"{desk.State.Order.Color} on {there}");
        }
        Check.True(new MuralRules().Pay(0) == 150 && new MuralRules().Pay(5) == 380 && new MuralRules().Pay(99) == 600, "pay");
        var (empty, _) = Open(new MuralState { Next = 1 });
        Check.True(!empty.Update(At(5, 12), 0, true, () => Array.Empty<string>(), () => new[] { (Wall, 0) }) && empty.State.Next == At(5, 13), "nobody to ask");
    }

    public static void PaintIsMeasuredAsItIsSeen()
    {
        Check.Equal(new Coat(0, 0), Coat.Of(Array.Empty<Line>(), 300, 300, 5));
        // A band as high as 32 points out of 300, from side to side.
        var band = Coat.Of(new[] { new Line(0, 150, 300, 150, 5, 32) }, 300, 300, 5);
        Check.True(band.Surface is >= 9 and <= 12 && band.OfColor == 100, $"{band}");
        // Painted over, the colour below does not count.
        var over = Coat.Of(new[] { new Line(0, 150, 300, 150, 5, 32), new Line(0, 150, 300, 150, 3, 32) }, 300, 300, 5);
        Check.True(over.Surface == band.Surface && over.OfColor == 0, $"{over}");
        var half = Coat.Of(new[] { new Line(0, 150, 300, 150, 5, 32), new Line(0, 50, 300, 50, 3, 32) }, 300, 300, 5);
        Check.True(half.OfColor is >= 45 and <= 55, $"{half}");
        var dot = Coat.Of(new[] { new Line(10, 10, 10, 10, 5, 10) }, 450, 300, 5);
        Check.True(!dot.IsEnough, $"{dot}");
        // What the Maremmani write would not be enough either.
        foreach (var wall in PaintWalls.All)
        {
            var zigzag = Enumerable.Range(0, wall.Height / 60).Select(i => new Line(20, 30 + i * 60, wall.Width - 20, 30 + i * 60, 5, 24));
            Check.True(Coat.Of(zigzag, wall.Width, wall.Height, 5).IsEnough, $"{wall.Key}: a few wide strokes are not enough");
        }
    }

    public static void MuralsTravelAndHaveTheirTexts()
    {
        Check.True(MuralNews.TryDecode(new MuralNews().Encode(), out var none) && none.Wall == null, "none");
        Check.True(MuralNews.TryDecode(new MuralNews { Wall = Wall.Key, Color = 5 }.Encode(), out var news) && news.Wall == Wall.Key && news.Color == 5, "order");
        Check.True(!MuralNews.TryDecode(new MuralNews { Wall = "duomo", Color = 5 }.Encode(), out _) && !MuralNews.TryDecode(new MuralNews { Wall = Wall.Key }.Encode(), out _), "nonsense");
        foreach (var language in new[] { "it", "en" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")))!;
            foreach (var key in new[] { "ask", "yes", "no", "yes.reply", "no.reply", "more", "color", "done", "late", "bank" }) Check.True(texts.ContainsKey("mural." + key), $"{language}: mural.{key}");
            for (var color = 1; color <= MuralDesk.Colors; color++) Check.True(texts.ContainsKey(new ColorName(color).TextKey), $"{language}: {color}");
            Check.True(texts.ContainsKey("map.mural"), language);
        }
    }
}
