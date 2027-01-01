using System.Numerics;
using System.Text.Json;
using GrossetoMod.Core.Driver;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Tests;

internal static class DriverTests
{
    private const string Garage = "grossetomod_garage", Warehouse = "grossetomod_warehouse", Barn = "barn";

    private sealed class Van : IDriverOutput
    {
        public List<string> Said { get; } = new();
        public int Money { get; set; } = 1000;
        public int Loaded { get; set; }
        public int CrateRoom { get; set; } = 20;
        public VanArrival Next { get; set; } = VanArrival.There;
        public void Say(string textKey, params object[] args) => Said.Add(textKey);
        public bool TryPay(int dollars)
        {
            if (Money < dollars) return false;
            Money -= dollars;
            return true;
        }
        public VanArrival Arrive(string place) => Next;
        public bool Unload()
        {
            if (CrateRoom < 0) return false;
            Loaded -= Math.Min(Loaded, CrateRoom);
            return true;
        }
        public string Last => Said[^1];
    }

    private static (DriverDesk Desk, Van Van) Open(DriverState? state = null)
    {
        var van = new Van();
        return (new DriverDesk(state ?? new DriverState { Known = true }, new DriverRules(), van), van);
    }

    private static int At(int day, int hour, int minute = 0) => day * 1440 + hour * 60 + minute;

    public static void TheDriverWritesToWhoHasADock()
    {
        var (desk, van) = Open(new DriverState());
        Check.True(!desk.Order(true, Garage, At(3, 9)), "works before he is known");
        desk.Update(At(3, 9), 2, true);
        desk.Update(At(3, 9), 5, false);
        Check.Equal(0, van.Said.Count);
        desk.Update(At(3, 9), 3, true);
        desk.Update(At(3, 9), 3, true);
        Check.Equal("first", string.Join(" ", van.Said));
    }

    public static void GoodsGoFromADockToAnother()
    {
        var (desk, van) = Open();
        Check.True(desk.CanCall && !desk.CanSend && !desk.CanDismiss, "at rest");
        Check.True(desk.Order(true, Garage, At(3, 9)), "does not come");
        Check.Equal(800, van.Money);
        Check.True(!desk.CanCall && !desk.Order(true, Warehouse, At(3, 9)), "two orders at once");
        desk.Update(At(3, 9, 59), 5, true);
        Check.Equal("coming", van.Last);
        desk.Update(At(3, 10), 5, true);
        Check.True(desk.State.Stage == VanStage.Waiting && van.Last == "here.load", van.Last);
        // Empty for hours: he was called to load.
        desk.Update(At(3, 15), 5, true);
        Check.True(desk.State.Stage == VanStage.Waiting && desk.CanDismiss, "gone");
        van.Loaded = 4;
        Check.True(desk.CanSend && !desk.CanDismiss, "loaded");
        Check.True(desk.Order(false, Barn, At(3, 15)), "does not go");
        // The same day is paid once.
        Check.Equal(800, van.Money);
        Check.Equal(At(3, 18), desk.State.Arrive);
        desk.Update(At(3, 18), 5, true);
        Check.Equal("here.unload", van.Last);
        desk.Update(At(3, 20), 5, true);
        van.Loaded = 0;
        desk.Update(At(3, 20, 2), 5, true);
        Check.Equal(VanStage.Waiting, desk.State.Stage);
        desk.Update(At(3, 20, 3), 5, true);
        desk.Update(At(3, 20, 6), 5, true);
        Check.Equal(VanStage.Free, desk.State.Stage);
        // From the other town, and on another day.
        Check.True(desk.Order(true, Garage, At(4, 8)), "next day");
        Check.Equal(600, van.Money);
        Check.Equal(At(4, 11), desk.State.Arrive);
    }

    public static void WithoutMoneyHeDoesNotMove()
    {
        var (desk, van) = Open();
        van.Money = 199;
        Check.True(!desk.Order(true, Garage, At(3, 9)) && van.Last == "poor" && van.Money == 199 && desk.State.Stage == VanStage.Free, "moves for nothing");
    }

    public static void AFullDockMakesHimWait()
    {
        var (desk, van) = Open();
        desk.Order(true, Garage, At(3, 9));
        van.Next = VanArrival.OnTheWay;
        desk.Update(At(3, 10), 5, true);
        Check.Equal("coming", van.Last);
        van.Next = VanArrival.NoRoom;
        desk.Update(At(3, 10, 1), 5, true);
        desk.Update(At(3, 10, 2), 5, true);
        Check.Equal("coming full", string.Join(" ", van.Said));
        van.Next = VanArrival.There;
        desk.Update(At(3, 10, 3), 5, true);
        Check.Equal("here.load", van.Last);
    }

    public static void TheCrateForThePortIsFilledAndTheRestStaysInTheVan()
    {
        var (desk, van) = Open(new DriverState { Known = true, Stage = VanStage.Waiting, Place = Garage, Loading = true });
        Check.True(!desk.Order(true, DriverDesk.Port, At(3, 9)), "nothing is loaded at the port");
        van.Loaded = 9;
        desk.Order(false, DriverDesk.Port, At(3, 9));
        Check.True(van.Last == "going.port" && desk.State.Arrive == At(3, 10), van.Last);
        van.CrateRoom = -1;
        desk.Update(At(3, 10), 5, true);
        Check.Equal(VanStage.Driving, desk.State.Stage);
        van.CrateRoom = 5;
        desk.Update(At(3, 10, 1), 5, true);
        Check.True(van.Last == "port.rest" && van.Loaded == 4 && desk.State.Stage == VanStage.Free && desk.CanSend, van.Last);
        desk.Order(false, DriverDesk.Port, At(3, 11));
        desk.Update(At(3, 12), 5, true);
        Check.True(van.Last == "port.done" && !desk.CanSend, van.Last);
    }

    public static void WhereItStandsTheVanChangesUseWithoutATrip()
    {
        var (desk, van) = Open(new DriverState { Known = true, Stage = VanStage.Waiting, Place = Garage });
        van.Loaded = 2;
        Check.True(desk.Order(true, Garage, At(3, 9)) && desk.State.Stage == VanStage.Waiting && desk.State.Loading && van.Money == 1000, "drives round the block");
        Check.True(!desk.Order(true, Garage, At(3, 9)), "twice");
        van.Loaded = 0;
        Check.True(desk.Dismiss() && desk.State.Stage == VanStage.Free && van.Last == "bye" && !desk.Dismiss(), "does not leave");
    }

    public static void ASavedTripGoesOn()
    {
        var (desk, van) = Open();
        van.Loaded = 1;
        desk.State.Goods.Add("{\"ID\":\"ogkush\"}");
        desk.Order(false, Barn, At(3, 9));
        var saved = JsonSerializer.Deserialize<DriverState>(JsonSerializer.Serialize(desk.State))!;
        var (again, other) = Open(saved);
        other.Loaded = 1;
        again.Update(At(3, 11), 5, true);
        Check.Equal(0, other.Said.Count);
        again.Update(At(3, 12), 5, true);
        Check.True(other.Last == "here.unload" && saved.Goods.Count == 1 && saved.PaidDay == 3, "lost on the way");
    }

    public static void NewsOfTheVanFromOutsideAreChecked()
    {
        var news = new DriverNews { Van = 120, Seen = true, Open = true, CanSend = true };
        Check.True(DriverNews.TryDecode(news.Encode(), out var read) && read is { Van: 120, Seen: true, Open: true, CanSend: true, CanCall: false }, "lost on the way");
        Check.True(!DriverNews.TryDecode(new byte[] { 1, 2, 3 }, out _) && !DriverNews.TryDecode(JsonSerializer.SerializeToUtf8Bytes(new DriverNews { Van = -7 }), out _), "anything goes");
    }

    public static void TheVanGetsToEveryDockAndToTheCrate()
    {
        var town = PoliceTests.Town.Value;
        var walls = new Obstacles(town.Solid);
        var roads = new VanRoads(town.Roads!, walls);
        var port = DeadDrops.Port.Wall;
        var routes = Estates.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"))).SelectMany(e => e.Docks.Select((d, i) => (Name: $"{e.Deed.Code} {i}", Dock: (Vector3?)d, Route: roads.ToDock(new(d.X, d.Z), new(e.Front.Out.X, e.Front.Out.Z)))))
            .Append((Name: "port", Dock: null, Route: roads.Past(new(port.X, port.Z)))).ToList();
        Check.Equal(4, routes.Count);
        var wrong = new List<string>();
        foreach (var (name, dock, route) in routes)
        {
            void Look(string leg, Drive drive)
            {
                var seconds = 0f;
                for (; !drive.Arrived; seconds += 0.05f)
                {
                    Check.True(seconds < 300f, $"{name} {leg} never arrives");
                    var before = drive.Pose();
                    drive.Advance(0.05f);
                    var (middle, degrees) = drive.Pose();
                    if (MathF.Abs(MathF.IEEERemainder(degrees - before.Degrees, 360f)) > 9f) { wrong.Add($"{name} {leg}: spins at {middle}"); break; }
                    if (!VanRoads.Clear(walls, middle, degrees)) { wrong.Add($"{name} {leg}: hits something, van at {middle} {degrees:0}°"); break; }
                }
            }
            var coming = new Drive(route.In, 9f, VanRoads.Wheelbase);
            Look("in", coming);
            if (!coming.Arrived) continue;
            if (dock is { } d) Check.True(MathF.Abs(Vector2.Distance(coming.Pose().Middle, new(d.X, d.Z)) - VanRoads.DockToMiddle) < 0.15f, $"{name} is not in its place");
            else Check.True(Vector2.Distance(coming.Pose().Middle, new(port.X, port.Z)) is > 2f and < 8f, $"far from the crate: {coming.Pose().Middle}");
            var end = coming.Pose();
            if (route.Back is { } back)
            {
                var reverse = new Drive(back, 9f, VanRoads.Wheelbase, back.Length - VanRoads.Wheelbase, route.To, true);
                Check.True(Vector2.Distance(reverse.Pose().Middle, end.Middle) < 0.1f, $"{name} jumps when it backs out");
                Look("back", reverse);
                end = reverse.Pose();
            }
            var on = new Drive(route.Out, 9f, VanRoads.Wheelbase);
            Check.True(Vector2.Distance(end.Middle, on.Pose().Middle) < 0.4f, $"{name} jumps when it goes on: {end} to {on.Pose()}");
            Look("out", on);
            Check.True(route.In.Length > 120f && route.Out.Length > 120f, $"{name} begins too near: {route.In.Length:0} and {route.Out.Length:0} m");
        }
        Check.True(wrong.Count == 0, string.Join("; ", wrong));
    }
}
