using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;

public static class ClientTests
{
    private const int Noon = 5 * GameClock.Day + 12 * 60;

    private static readonly Place Rv = new("rv", "RV");
    private static readonly Place Motel = new("motelroom", "Motel");

    internal static List<ClientProfile> Profiles() =>
        ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json")));

    private static ClientProfile Fedem => Profiles().First(p => p.Id == "fedem");

    public static void OnlyFriendsHaveAppointmentsAtHome()
    {
        var state = new ClientsState();
        var desk = new ClientDesk(state, 3, 8, 2, _ => 0);
        Check.True(desk.Home(Fedem, Noon, new[] { Rv }) == null, "a stranger at the door");
        state.HomeVisits.Add("fedem");
        Check.Equal(Rv, desk.Home(Fedem, Noon, new[] { Rv, Motel }));
        Check.True(desk.Home(Fedem, Noon, Array.Empty<Place>()) == null, "nowhere to go");
        state.VisitsSuspended.Add("fedem");
        Check.True(desk.Home(Fedem, Noon, new[] { Rv }) == null, "came although offended");
    }

    public static void SomeAppointmentsStayInTown()
    {
        var state = new ClientsState { HomeVisits = { "fedem" } };
        var random = new Random(4);
        var desk = new ClientDesk(state, 3, 8, 1000, random.Next);
        var home = Enumerable.Range(0, 1000).Count(_ => desk.Home(Fedem, Noon, new[] { Rv }) != null);
        Check.True(Math.Abs(home / 10.0 - Fedem.HomePercent) < 5 && Fedem.HomePercent == 50, $"{home} out of 1000");
    }

    public static void TheDaysLimitsStartAgainAtMidnight()
    {
        var state = new ClientsState { HomeVisits = { "fedem" } };
        var desk = new ClientDesk(state, 3, 8, 2, _ => 0);
        for (var i = 0; i < 8; i++)
        {
            Check.True(!desk.Full(Noon, 2), "full too early");
            desk.Asked(Noon);
        }
        Check.True(desk.Full(Noon, 0) && desk.Full(Noon, 3), "not full");
        Check.True(desk.Home(Fedem, Noon, new[] { Rv }) != null && desk.Home(Fedem, Noon, new[] { Rv }) != null && desk.Home(Fedem, Noon, new[] { Rv }) == null, "visits a day");
        state = JsonSerializer.Deserialize<ClientsState>(JsonSerializer.Serialize(state))!;
        desk = new ClientDesk(state, 3, 8, 2, _ => 0);
        Check.True(desk.Full(Noon + 600, 0) && !desk.Full(Noon + GameClock.Day, 0) && desk.Full(Noon + GameClock.Day, 3), "the day after");
        Check.True(desk.Home(Fedem, Noon + GameClock.Day, new[] { Rv }) != null, "no visits the day after");
    }

    public static void HoursFollowTheGame()
    {
        const int day = 3 * GameClock.Day;
        foreach (var (now, next) in new[] { (0, 720), (719, 720), (720, 1080), (1079, 1080), (1080, 2160), (1439, 2160) })
            Check.Equal(day + next, GameClock.NextWindow(day + now));
        Check.Equal("12:00 13:15 18:00 12:00 23:00", string.Join(" ", new[] { (600, 1200, 1800), (745, 1200, 1800), (1070, 1200, 1800), (1100, 1200, 1800), (1330, 1800, 2400) }
            .Select(x => GameClock.Format(GameClock.Meeting(day + x.Item1, x.Item2, x.Item3)))));
    }

    public static void SavesOfOlderVersionsAreRead()
    {
        var old = JsonSerializer.Deserialize<ClientsState>("{\"Version\":2,\"LastMinute\":9,\"NextRequest\":{\"gg\":5},\"VisitsOn\":{\"3\":1},\"Visits\":[{\"ClientId\":\"gg\",\"Stage\":2}],\"HomeVisits\":[\"gg\"],\"Saved\":[\"gg\"]}")!;
        Check.Equal(2, HomeVisits.Migrate(old, new[] { "fedem" }));
        Check.Equal("gg 3", $"{string.Join(",", old.HomeVisits)} {old.Version}");
        Check.Equal(ClientsState.Current, HomeVisits.Migrate(old, new[] { "fedem" }));
    }

    public static void PhoneMessagesRoundTripAndGarbageIsRefused()
    {
        Check.True(PhoneState.TryDecode(new PhoneState { Saved = { "gg" }, Lines = { "123", "" }, PartnerSold = 4 }.Encode(), out var read), "state unreadable");
        Check.Equal("gg 123, 4", $"{read.Saved.Single()} {string.Join(",", read.Lines)} {read.PartnerSold}");
        foreach (var bad in new[] { "", "null", "{", "[]", "{\"Lines\":null}", "{\"Saved\":[null]}", "{\"PartnerSold\":-1}" })
            Check.True(!PhoneState.TryDecode(System.Text.Encoding.UTF8.GetBytes(bad), out _), $"accepted state {bad}");
    }

    public static void EveryClientHasEveryText()
    {
        var messages = new Dictionary<string, int> { ["confirmed"] = 2, ["door"] = 1, ["sold"] = 0, ["stoodUp"] = 0, ["rejected"] = 0, ["offer1"] = 3, ["offer2"] = 3, ["offer3"] = 3 };
        foreach (var language in new[] { "it", "en" })
        {
            var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")));
            foreach (var profile in Profiles())
            foreach (var (key, values) in messages)
            {
                Check.True(texts.TryGetValue($"{profile.Id}.{key}", out var text), $"{language}: missing {profile.Id}.{key}");
                for (var i = 0; i < 4; i++)
                    Check.True(text!.Contains($"{{{i}}}") == i < values, $"{language}: {profile.Id}.{key}, wrong use of {{{i}}}");
            }
        }
    }

    public static void NoTextGivesTheClientAway()
    {
        // From an unknown number the name would spoil the guessing.
        foreach (var language in new[] { "it", "en" })
        {
            var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")));
            foreach (var profile in Profiles())
            foreach (var (key, text) in texts.Where(t => t.Key.StartsWith(profile.Id + ".") && t.Key != profile.Id + ".introduce"))
                Check.True(!System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{profile.Id}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase), $"{language}: {key} tells the name");
            foreach (var profile in Profiles())
            {
                Check.True(texts[profile.Id + ".introduce"].Contains(profile.Id, StringComparison.OrdinalIgnoreCase), $"{language}: {profile.Id} never says who they are");
                foreach (var news in Enum.GetNames<RelationNews>()) Check.True(texts.ContainsKey($"{profile.Id}.{news.ToLowerInvariant()}"), $"{language}: {profile.Id} has no {news}");
                Check.True(texts[profile.Id + ".newNumber"].Contains("{0}"), $"{language}: {profile.Id} does not say the usual number");
            }
        }
    }

    public static void TwentyClientsAsPlanned() => Check.Equal(
        "b8,bacco,bistecca,blackmouth,ciaccino,cinghio,contessa,dude,fedem,gg,gyallus,horseman,lampo,morellino,nebbia,spigola,tordo,tramontana,zanzara,zladro",
        string.Join(",", Profiles().Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal)));

    public static void EveryClientCanBeReachedThroughIntroductions()
    {
        var profiles = Profiles();
        var known = profiles.Where(p => p.IntroducedBy == "").Select(p => p.Id).ToHashSet();
        Check.Equal("ciaccino,fedem,gg", string.Join(",", known.Order()));
        while (profiles.Any(p => known.Contains(p.IntroducedBy) && known.Add(p.Id))) { }
        Check.Equal(profiles.Count, known.Count);
    }

    public static void HashIsAskedForMostOfTheTime()
    {
        var taste = new HashTaste(0.7, 0.15);
        Check.Equal(700, Enumerable.Range(0, 1000).Count(i => taste.Choose(true, true, i / 1000.0) == true));
        Check.True(taste.Choose(true, false, 0) == null && taste.Choose(false, true, 0) == null, "a choice between one thing only");
        Check.True(HashTaste.None.Choose(true, true, 0) == null, "a choice without a taste");
    }

    public static void HashIsPaidMoreOnce()
    {
        var taste = new HashTaste(1, 0.15);
        Check.Equal("185 215 40 100", FormattableString.Invariant($"{taste.Payment(185, false)} {taste.Payment(185, true)} {taste.Payment(35, true)} {HashTaste.None.Payment(100, true)}"));
    }

    private static readonly Lazy<MapMesh> Town = PoliceTests.Town;

    public static void EveryClientHasADoorOfTheirOwn()
    {
        var homes = TownHomes.Assign(Town.Value, Profiles());
        Check.Equal(20, homes.Count);
        foreach (var (id, door) in homes)
        {
            Check.True(Math.Abs(door.At.Y) < 0.01f && Math.Abs(door.Out.Length() - 1f) < 0.01f, $"{id}: door at {door.At}, out {door.Out}");
            Check.True(System.Numerics.Vector3.Distance(door.Street, door.At) < 15f, $"{id}: the door is not on a street");
            Check.True(homes.All(h => h.Key == id || System.Numerics.Vector3.Distance(h.Value.At, door.At) > 3f), $"{id} shares a doorstep");
            var near = Town.Value.Places.First(p => p.Name == Profiles().First(c => c.Id == id).Home);
            Check.True(System.Numerics.Vector3.Distance(near.At, door.At) < 60f, $"{id} lives {System.Numerics.Vector3.Distance(near.At, door.At):0} m away from {near.Name}");
        }
    }

    public static void EveryRoundGoesToKnownPlacesInOrder()
    {
        var places = Town.Value.Places.Select(p => p.Name).ToHashSet();
        foreach (var profile in Profiles())
        {
            // Minutes after leaving home, so that nights are not a special case.
            int After(int hhmm) => (GameClock.Absolute(1, hhmm) - GameClock.Absolute(0, profile.LeavesHome)) % GameClock.Day;
            for (var i = 0; i < profile.Stops.Length; i++)
            {
                Check.True(places.Contains(profile.Stops[i].At), $"{profile.Id}: unknown place {profile.Stops[i].At}");
                Check.True(i == 0 || After(profile.Stops[i].From) > After(profile.Stops[i - 1].From), $"{profile.Id}: stop {i} is out of order");
            }
            Check.True(After(profile.BackHome) > After(profile.Stops[^1].From), $"{profile.Id} is never at the last stop");
            Check.Equal(GameClock.Day, After(profile.BackHome) + profile.MinutesAtHome);
            Check.True(profile.OrderTime % 100 < 60 && profile.OrderTime < 2400, $"{profile.Id}: order time");
        }
        foreach (var meeting in Meeting.All) Check.True(places.Contains(meeting.Place), $"unknown meeting place {meeting.Place}");
        Check.Equal(Meeting.All.Count, Meeting.All.Select(m => m.Id).Distinct().Count());
        foreach (var language in new[] { "it", "en" })
        {
            var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")));
            foreach (var meeting in Meeting.All) Check.True(texts.ContainsKey($"meeting.{meeting.Key}.name") && texts.ContainsKey($"meeting.{meeting.Key}.where"), $"{language}: no text for {meeting.Place}");
        }
    }

    public static void ClientsAtTheSamePlaceDoNotOverlap()
    {
        var spots = Enumerable.Range(0, 20).Select(n => TownHomes.Spot(Town.Value, "Piazza Dante", n)).ToList();
        for (var i = 0; i < spots.Count; i++)
        for (var j = 0; j < i; j++)
            Check.True(System.Numerics.Vector3.Distance(spots[i], spots[j]) > 0.5f, $"{i} and {j} stand in one another");
    }

    public static void OnlyFriendsComeHome()
    {
        var state = new ClientsState();
        var rule = new HomeVisits(3f, 2.5f);
        // Every change is told once, and only when it happens.
        foreach (var (relation, news, comes) in new[]
        {
            (2.9f, "", false), (3f, "Visits", true), (3f, "", true), (2.5f, "", true), (2.4f, "Suspended", false), (2.4f, "", false),
            (2.9f, "", false), (3.1f, "Back", true), (3.1f, "", true), (4.9f, "", true),
        })
        {
            Check.Equal(news, string.Join(",", rule.Follow(state, "fedem", relation)));
            Check.Equal(comes, HomeVisits.Comes(state, "fedem"));
        }
        Check.Equal(0, rule.Follow(state, "gg", 1f).Count);
        Check.True(!HomeVisits.Comes(state, "gg"), "a stranger comes");
    }

    public static void TheNumberBecomesANameForEver()
    {
        var state = new ClientsState();
        var rule = new HomeVisits(3f, 2.5f);
        rule.Follow(state, "fedem", 4.99f);
        Check.Equal(0, state.Saved.Count);
        Check.Equal("Introduce", string.Join(",", rule.Follow(state, "fedem", 5f)));
        state = JsonSerializer.Deserialize<ClientsState>(JsonSerializer.Serialize(state))!;
        foreach (var relation in new[] { 5f, 2f, 0f, 5f })
            Check.True(!rule.Follow(state, "fedem", relation).Contains(RelationNews.Introduce) && state.Saved.Single() == "fedem", $"forgotten at {relation}");
        // From nothing to everything at once: both messages, the name last.
        Check.Equal("Visits,Introduce", string.Join(",", rule.Follow(state, "gg", 5f)));
    }

    public static void OldSavesKeepTheirVisits()
    {
        var old = JsonSerializer.Deserialize<ClientsState>("{\"Version\":1,\"LastMinute\":5000,\"NextRequest\":{\"gg\":6000}}")!;
        Check.Equal(1, HomeVisits.Migrate(old, new[] { "fedem", "gg" }));
        Check.Equal("fedem,gg", string.Join(",", old.HomeVisits));
        var rule = new HomeVisits(3f, 2.5f);
        Check.True(rule.Follow(old, "gg", 2.5f).Count == 0 && HomeVisits.Comes(old, "gg"), "stopped too early");
        rule.Follow(old, "gg", 2.4f);
        rule.Follow(old, "dude", 2.8f);
        Check.True(!HomeVisits.Comes(old, "gg") && !HomeVisits.Comes(old, "dude"), "wrong visitors");
        Check.Equal(ClientsState.Current, HomeVisits.Migrate(old, new[] { "dude" }));
        Check.Equal("2.5 2.7 1.9", FormattableString.Invariant($"{rule.Carried(2f):0.0} {rule.Carried(2.7f):0.0} {rule.Carried(1.9f):0.0}"));
        Check.True(HomeVisits.Migrate(new ClientsState(), new[] { "dude" }) == ClientsState.Current && !HomeVisits.Comes(old, "dude"), "converted twice");
    }

}
