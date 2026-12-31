using System.Numerics;
using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;

public static class RoomTests
{
    private static readonly string Layout = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"));
    private static readonly MapMesh Town = PoliceTests.Town.Value;
    private static readonly IReadOnlyList<IEstate> Homes = Estates.Read(Layout);
    private static readonly Covering[] Kinds = Enum.GetValues<Covering>();

    public static void PricesStayInTheRange()
    {
        foreach (var room in Rooms.All)
        foreach (var kind in Kinds)
        {
            var offered = Rooms.For(room, kind).ToList();
            Check.True(offered.Count >= 3, $"{room.Key} {kind}: only {offered.Count} choices");
            foreach (var finish in offered) Check.True(Rooms.PriceOf(room, finish, 100) is >= Rooms.Cheapest and <= Rooms.Dearest, $"{room.Key} {finish.Id}: {Rooms.PriceOf(room, finish, 100)}");
        }
        var hall = Rooms.Find("warehouse")!;
        var metal = Rooms.For(hall, Covering.Walls).First(f => f.Id == "metal");
        Check.Equal(2000, Rooms.PriceOf(hall, metal, 100));
        Check.Equal(1000, Rooms.PriceOf(hall, metal, 50));
        Check.Equal(0, Rooms.PriceOf(hall, metal, 0));
    }

    public static void ChoicesLookDifferentAndHaveAName()
    {
        Check.Equal(Rooms.All.Count, Rooms.All.Select(r => r.Key).Distinct().Count());
        Check.Equal(Rooms.Catalogue.Count, Rooms.Catalogue.Select(f => (f.Kind, f.Id)).Distinct().Count());
        // A room and a name are enough to ask for something.
        Check.Equal(Rooms.Catalogue.Count, Rooms.Catalogue.Select(f => f.Id).Distinct().Count());
        foreach (var room in Rooms.All)
        foreach (var kind in Kinds.Where(k => k != Covering.Lamps))
            Check.Equal(Rooms.For(room, kind).Count(), Rooms.For(room, kind).Select(f => string.Join(",", Rooms.Paints(room, f))).Distinct().Count());
        foreach (var finish in Rooms.Catalogue.Where(f => f.Kind != Covering.Lamps))
            Check.True(Paint.Indoors(Paint.StuffOf(finish.Color)) && (finish.Kind == Covering.Floor || Paint.Indoors(Paint.StuffOf(finish.Dado))), finish.Id + " is not made of indoor materials");
        var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", "it.json")));
        foreach (var key in Rooms.Catalogue.Select(f => $"finish.{f.Kind}.{f.Id}").Concat(Rooms.All.Select(r => "room." + r.Key)).Concat(Kinds.Select(k => "room." + k)))
            Check.True(texts.ContainsKey(key), "no text " + key);
    }

    public static void TheTownIsDrawnAsItWasBuilt()
    {
        var empty = new Dictionary<string, string>();
        foreach (var room in Rooms.All)
        foreach (var kind in Kinds.Where(k => k != Covering.Lamps))
        foreach (var (mark, color) in Rooms.Paints(room, RoomLooks.Now(empty, room, kind)))
        {
            var faces = Town.Triangles.Where(t => t.Mark == mark).ToList();
            Check.True(faces.Count > 0, $"{room.Key} {kind}: no faces");
            Check.True(faces.All(t => Town.Colors[t.Color] == color && t.Surface == Surface.Plain), $"{room.Key} {kind}: drawn with another colour");
        }
        foreach (var room in Rooms.All) Check.True(Homes.First(h => h.Deed.Code == room.Estate).White == RoomLooks.Now(empty, room, Covering.Lamps).White, room.Key + ": the lamps change by themselves");
    }

    public static void MarkedFacesAreInTheirRoom()
    {
        foreach (var room in Rooms.All)
        {
            var home = Homes.First(h => h.Deed.Code == room.Estate);
            var alone = Rooms.Of(room.Estate).Count() == 1;
            foreach (var mark in new[] { Rooms.Mark(room.Key), Rooms.Mark(room.Key, floor: true) }.Concat(room.HasDado ? new[] { Rooms.Mark(room.Key, dado: true) } : Array.Empty<int>()))
            foreach (var t in Town.Triangles.Where(t => t.Mark == mark))
            foreach (var p in new[] { t.A, t.B, t.C })
            {
                float x = Vector3.Dot(p - home.Front.Origin, home.Front.Right), depth = -Vector3.Dot(p - home.Front.Origin, home.Front.Out);
                Check.True(x > home.Left - 1f && x < home.Right + 1f && depth > -0.01f && depth < home.Depth + 0.6f, $"{room.Key}: a face out of the house at {x:0.0} {depth:0.0}");
                if (!alone) Check.True(room.Key == "living" ? depth < 5.8f : depth > 5.6f, $"{room.Key}: a face of the other room, depth {depth:0.00}");
            }
        }
    }

    public static void TheSamplesHangWhereTheyAreReached()
    {
        foreach (var home in Homes)
        {
            Check.Equal(Rooms.Of(home.Deed.Code).Any(), home.Samples != null);
            if (home.Samples is not { } board) continue;
            float Along(Vector3 p) => Vector3.Dot(p - home.Front.Origin, home.Front.Right);
            var x = Along(board.Origin);
            Check.True(Math.Abs(x - home.Door.X) > home.Door.Y / 2f + Estates.SamplesWide, home.Deed.Code + ": over the door");
            Check.True(home.Idle.All(i => Math.Abs(Along(i) - x) > 0.6f), home.Deed.Code + ": somebody waits in front of the samples");
            // On a wall, not on a window: the wall behind it goes on from side to side.
            foreach (var (dx, dy) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
            {
                var corner = board.At(dx * Estates.SamplesWide, dy * Estates.SamplesHigh);
                Check.True(Town.Triangles.Any(t => t.Mark != 0 && Math.Abs(Vector3.Dot(Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A)), board.Out) - 1f) < 0.01f && Math.Abs(Vector3.Dot(t.A - corner, board.Out)) < 0.02f && Holds(t, corner, board)), home.Deed.Code + ": no wall behind the samples");
            }
            foreach (var m in Town.Models.Where(m => Vector3.Distance(m.At, board.Origin) < 3f))
            {
                var from = m.At - board.Origin;
                float aside = Math.Abs(Vector3.Dot(from, board.Right)), off = Vector3.Dot(from, board.Out);
                var clear = aside > m.Model.Space.X / 2f + Estates.SamplesWide || m.At.Y > board.Origin.Y + Estates.SamplesHigh || m.At.Y + m.Model.Space.Y < board.Origin.Y - Estates.SamplesHigh || off > 1f || off < -0.2f;
                Check.True(clear, $"{home.Deed.Code}: {m.Model.Source} covers the samples");
            }
        }
    }

    private static bool Holds(MapMesh.Triangle t, Vector3 p, Frame f)
    {
        Vector2 Flat(Vector3 v) => new(Vector3.Dot(v - f.Origin, f.Right), Vector3.Dot(v - f.Origin, f.Up));
        static float Side(Vector2 p, Vector2 a, Vector2 b) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
        Vector2 a = Flat(t.A), b = Flat(t.B), c = Flat(t.C), q = Flat(p);
        float x = Side(q, a, b), y = Side(q, b, c), z = Side(q, c, a);
        return x >= -1e-4f && y >= -1e-4f && z >= -1e-4f || x <= 1e-4f && y <= 1e-4f && z <= 1e-4f;
    }

    public static void TheHostDecidesTheWorks()
    {
        var looks = new Dictionary<string, string>();
        var room = Rooms.Find("living")!;
        Check.Equal(WorkAnswer.Done, RoomLooks.Decide(looks, true, 300f, 100, room, "paper", out var paper));
        Check.Equal(WorkAnswer.NoMoney, RoomLooks.Decide(looks, true, 299f, 100, room, "paper", out _));
        Check.Equal(WorkAnswer.NotOwned, RoomLooks.Decide(looks, false, 9999f, 100, room, "paper", out _));
        Check.Equal(WorkAnswer.AlreadyThere, RoomLooks.Decide(looks, true, 9999f, 100, room, "cream", out _));
        foreach (var id in new[] { null, "", "gold", "green_dado" }) Check.Equal(WorkAnswer.NoSuchThing, RoomLooks.Decide(looks, true, 9999f, 100, room, id, out _));
        Check.Equal(WorkAnswer.NoSuchThing, RoomLooks.Decide(looks, true, 9999f, 100, null, "paper", out _));
        RoomLooks.Set(looks, room, paper!);
        Check.Equal("paper", RoomLooks.Now(looks, room, Covering.Walls).Id);
        Check.Equal("boards", RoomLooks.Now(looks, room, Covering.Floor).Id);
        Check.Equal(WorkAnswer.AlreadyThere, RoomLooks.Decide(looks, true, 9999f, 100, room, "paper", out _));
        // Back to what it was: also paid.
        Check.Equal(WorkAnswer.Done, RoomLooks.Decide(looks, true, 9999f, 100, room, "cream", out _));
    }

    public static void UnknownLooksAreAsBuilt()
    {
        var room = Rooms.Find("living")!;
        foreach (var id in new[] { "gold", "steel", "", "green_dado", null! })
            Check.Equal("cream", RoomLooks.Now(new Dictionary<string, string> { ["living/Walls"] = id }, room, Covering.Walls).Id);
    }

    public static void AGuestSeesTheRoomsOfTheHost()
    {
        var host = new Dictionary<string, string> { ["living/Walls"] = "paper", ["garage/Floor"] = "steel" };
        var room = Rooms.Find("living")!;
        var sent = new FlatNews { Code = "a", Looks = RoomLooks.Of(host, room).ToDictionary(p => p.Key, p => p.Value), WorkPercent = 50, Work = WorkAnswer.NoMoney, WorkPrice = 150 };
        Check.True(FlatNews.TryDecode(sent.Encode(), out var news), "news lost");
        Check.True(news.Looks.Count == 1 && news.WorkPercent == 50 && news.Work == WorkAnswer.NoMoney && news.WorkPrice == 150, "news changed");
        var guest = new Dictionary<string, string> { ["living/Floor"] = "steel", ["living/Walls"] = "metal", ["bedroom/Floor"] = "tiles" };
        RoomLooks.Copy(news.Looks, guest, room);
        Check.True(guest.Count == 2 && guest["living/Walls"] == "paper" && guest["bedroom/Floor"] == "tiles", "wrong rooms: " + string.Join(" ", guest));
        Check.True(FlatRequest.TryDecode(new FlatRequest { Code = "a", Room = "living", Finish = "paper" }.Encode(), out var request) && request.Room == "living" && request.Finish == "paper", "request changed");
        foreach (var text in new[] { "{\"Looks\":null}", "{\"Looks\":{\"a\":null}}", "{\"WorkPercent\":-1}", "{\"WorkPercent\":5000}", "{\"Work\":99}", "{\"WorkPrice\":-3}" })
            Check.True(!FlatNews.TryDecode(System.Text.Encoding.UTF8.GetBytes(text), out _), "accepted " + text);
    }
}
