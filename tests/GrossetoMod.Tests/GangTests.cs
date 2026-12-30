using System.Numerics;
using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Gang;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;

namespace GrossetoMod.Tests;

public static class GangTests
{
    private sealed class Phone : IGangOutput
    {
        public readonly List<string> Said = new();
        public readonly List<(int, int)> Lost = new();
        public void Say(string textKey, object[] args, bool canRefuse) => Said.Add(textKey);
        public void ClearReplies() { }
        public void Weaker(int before, int now) => Lost.Add((before, now));
    }

    private static int At(int day, int hour) => day * GameClock.Day + hour * 60;

    private static (GangDesk Desk, Phone Phone) Open(GangState? state = null)
    {
        var phone = new Phone();
        return (new GangDesk(state ?? new GangState(), new GangRules(), phone, new Random(1), () => new[] { new Product("ogkush", "OG Kush") }), phone);
    }

    private static (GangDesk Desk, Phone Phone) Truce()
    {
        var (desk, phone) = Open();
        desk.Sold(60);
        desk.Update(At(5, 12), 0);
        Check.True(desk.Answer(At(5, 22), true), "nobody was waiting");
        return (desk, phone);
    }

    public static void TheGangWritesByDayAndOnlyAfterEnoughSales()
    {
        var (desk, phone) = Open();
        desk.Sold(59);
        desk.Update(At(5, 12), 0);
        Check.Equal(Standing.Unknown, desk.State.Standing);
        desk.Sold(1);
        desk.Update(At(5, 23), 0);
        Check.Equal(0, phone.Said.Count);
        desk.Update(At(6, 9), 0);
        Check.Equal("invite", string.Join(",", phone.Said));
        Check.True(!desk.IsWaiting(At(6, 20)) && desk.IsWaiting(At(6, 21)) && desk.IsWaiting(At(7, 2)) && !desk.IsWaiting(At(7, 3)), "wrong hours");
    }

    public static void NotGoingMeansWarAfterThreeNights()
    {
        var (desk, phone) = Open(new GangState { Sold = 60 });
        desk.Update(At(5, 12), 0);
        Check.True(desk.IsWaiting(At(8, 2)), "the third night is not whole");
        desk.Update(At(8, 2), 0);
        Check.Equal(Standing.Invited, desk.State.Standing);
        desk.Update(At(8, 3), 0);
        Check.Equal(Standing.War, desk.State.Standing);
        Check.Equal("invite,ignored", string.Join(",", phone.Said));
    }

    public static void WhoPaysIsLeftAlone()
    {
        var (desk, phone) = Truce();
        for (var week = 0; week < 3; week++)
        {
            var day = 6 + week * 7;
            desk.Update(At(day, 10), 0);
            var asked = desk.State.Tribute!;
            Check.Equal(10, asked.Units);
            Check.Equal(0, desk.Collect(9));
            Check.Equal(10, desk.Collect(25));
            Check.Equal(0, desk.Collect(25));
            desk.Update(At(day + 6, 23), 0);
            Check.True(desk.State.Tribute == null, "asked twice in a week");
        }
        Check.True(!desk.AmbushReady(At(100, 12)), "an ambush during the truce");
        Check.Equal("invite,tribute,paid,tribute,paid,tribute,paid", string.Join(",", phone.Said));
    }

    public static void WhoDoesNotPayIsWarnedOnce()
    {
        var (desk, phone) = Truce();
        desk.Update(At(6, 10), 0);
        for (var hour = 10; hour < 24 * 5; hour++) desk.Update(At(6, hour), 0);
        Check.Equal(Standing.War, desk.State.Standing);
        Check.Equal("invite,tribute,late,unpaid", string.Join(",", phone.Said));
        Check.Equal(0, desk.Collect(100));
    }

    public static void TheLatePayerIsForgiven()
    {
        var (desk, _) = Truce();
        desk.Update(At(6, 10), 0);
        desk.Update(At(9, 22), 0);
        Check.True(desk.State.Tribute!.Late, "not late");
        Check.Equal(10, desk.Collect(10));
        Check.Equal(Standing.Truce, desk.State.Standing);
    }

    public static void TheTruceCanBeRefusedAndBroken()
    {
        var (desk, phone) = Open(new GangState { Sold = 60 });
        desk.Update(At(5, 12), 0);
        Check.True(!desk.Answer(At(5, 13), false), "answered to nobody");
        Check.True(desk.Answer(At(5, 22), false), "nobody was waiting");
        Check.Equal(Standing.War, desk.State.Standing);
        Check.True(!desk.AmbushReady(At(6, 9)) && desk.AmbushReady(At(6, 10)), "the first ambush is not twelve hours later");
        (desk, phone) = Truce();
        desk.Break(At(6, 12));
        Check.Equal(Standing.War, desk.State.Standing);
        Check.Equal("broken", phone.Said.Last());
    }

    public static void TenAmbushesFinishTheGang()
    {
        var (desk, phone) = Open(new GangState { Standing = Standing.War });
        for (var i = 0; i < 12; i++) desk.AmbushWon();
        Check.Equal(0, desk.State.Influence);
        Check.Equal(10, phone.Lost.Count);
        Check.True(!desk.AmbushReady(At(500, 12)), "a beaten gang still attacks");
        (desk, phone) = Open(new GangState { Standing = Standing.Truce });
        desk.ClientWon();
        Check.Equal(GangState.Most, desk.State.Influence);
    }

    public static void AStrongerGangComesMoreOften()
    {
        var rules = new GangRules();
        Check.Equal(12 * 60, rules.AmbushDelay(1000, 0));
        Check.Equal(24 * 60, rules.AmbushDelay(1000, 1));
        Check.Equal(48 * 60, rules.AmbushDelay(0, 1));
        Check.Equal(40, rules.TributeUnits(10));
        for (var rank = 1; rank <= 10; rank++) Check.True(rules.TributeUnits(rank) >= rules.TributeUnits(rank - 1) && rules.TributeUnits(rank) % 5 == 0, $"rank {rank}");
    }

    public static void NoDeadlineGoesByWhileTheModuleIsOff()
    {
        var (desk, _) = Truce();
        desk.Update(At(6, 10), 0);
        var left = desk.State.Tribute!.Due - At(6, 10);
        var saved = JsonSerializer.Deserialize<GangState>(JsonSerializer.Serialize(desk.State))!;
        var (again, _) = Open(saved);
        again.Resume(At(20, 10));
        Check.Equal(left, saved.Tribute!.Due - At(20, 10));
        again.Update(At(20, 10), 0);
        Check.Equal(Standing.Truce, saved.Standing);
    }

    public static void TheAmbushesAreInTheOpenAndAwayFromEverythingElse()
    {
        var town = PoliceTests.Town.Value;
        Check.True(town.Places.Any(p => p.Name == GangPlan.MeetingPlace), "no meeting place");
        var free = new Obstacles(town.Solid);
        var kept = town.Places.Where(p => p.Name.EndsWith(", door") || p.Name.StartsWith("shop") || p.Name == PoliceHouse.PlaceName || p.Name == "Piazza Dante").ToList();
        for (var i = 0; i < GangPlan.Ambushes.Count; i++)
        {
            var (name, at) = GangPlan.Ambushes[i];
            Check.True(free.Free(at), $"{name}: inside a wall");
            foreach (var place in kept) Check.True(Vector2.Distance(new(place.At.X, place.At.Z), at) > GangPlan.Reach + 5f, $"{name}: at {place.Name}");
            for (var k = i + 1; k < GangPlan.Ambushes.Count; k++) Check.True(Vector2.Distance(at, GangPlan.Ambushes[k].At) > GangPlan.Reach, $"{name}: next to {GangPlan.Ambushes[k].Name}");
        }
    }

    public static void EveryMessageHasItsText()
    {
        foreach (var language in new[] { "it", "en" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")))!;
            foreach (var key in new[] { "invite", "ignored", "unpaid", "broken", "tribute", "late", "paid", "hello", "yes", "no", "yes.reply", "no.reply", "stop", "stop.reply", "ambush", "meet", "influence", "sign" })
                Check.True(texts.ContainsKey("gang." + key), $"{language}: gang.{key}");
        }
    }

    public static void TheNewsTravel()
    {
        Check.True(GangNews.TryDecode(new GangNews { Standing = Standing.War, Influence = 900, Before = 1000 }.Encode(), out var news) && news.Before == 1000, "lost");
        Check.True(!GangNews.TryDecode(new GangNews { Influence = 2000 }.Encode(), out _), "too strong");
        Check.True(!GangNews.TryDecode(new GangNews { Standing = (Standing)9 }.Encode(), out _), "unknown standing");
        Check.True(!GangNews.TryDecode(new GangNews { Before = -1 }.Encode(), out _), "before");
        Check.True(GangAsk.TryDecode(new GangAsk { Pays = false }.Encode(), out var ask) && ask.Pays == false, "answer");
        Check.True(!GangAsk.TryDecode(new byte[] { 1, 2 }, out _), "noise");
    }
}
