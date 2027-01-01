using GrossetoMod.Core.Gear;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;

public static class GearTests
{
    private static bool[] Full(params int[] slots) => Enumerable.Range(0, Bags.Most).Select(slots.Contains).ToArray();

    public static void TheThreeBagsHoldTwoFourAndSix()
    {
        Check.Equal("2,4,6", string.Join(",", Bags.All.Select(b => b.Slots)));
        Check.Equal(Bags.Most, Bags.All.Max(b => b.Slots));
        Check.Equal("grossetomod:fannypack,grossetomod:backpack,grossetomod:duffelbag", string.Join(",", Bags.All.Select(b => b.Id)));
        foreach (var bag in Bags.All) Check.Equal(bag, Bags.Of(bag.Id));
        Check.True(Bags.Of(null) == null && Bags.Of("belt") == null, "not a bag");
    }

    public static void ABagOpensItsSlotsAndNothingIsEverShutIn()
    {
        Check.Equal(0, Bags.Open(null, Full()));
        foreach (var bag in Bags.All) Check.Equal(bag.Slots, Bags.Open(bag, Full()));
        Check.Equal(4, Bags.Open(Bags.Backpack, Full(0, 3)));
        // The bag was lost, or a smaller one is worn: what is left can still be taken out.
        Check.Equal(5, Bags.Open(null, Full(4)));
        Check.Equal(6, Bags.Open(Bags.FannyPack, Full(1, 5)));
    }

    public static void MoreSlotsTakeLongerToSearch()
    {
        Check.Equal(8f, Bags.SearchSeconds(8f, 0));
        Check.Equal(10f, Bags.SearchSeconds(8f, 2));
        Check.Equal(14f, Bags.SearchSeconds(8f, 6));
        Check.Equal(14f, Bags.SearchSeconds(8f, 60));
    }

    public static void TheVacuumPullsWhatIsInFront()
    {
        var v = new Suction(60, 3f, 25f);
        Check.True(v.Pulls(2.9f, 24f) && v.Pulls(0.8f, 80f), "in front, or at the feet");
        Check.True(!v.Pulls(3.1f, 0f) && !v.Pulls(2f, 40f) && !v.Pulls(0.5f, 120f), "too far, aside, behind");
        Check.True(v.Speed(0.5f) > v.Speed(2.5f) && v.Speed(9f) > 0f, "harder from close");
    }

    public static void TheVacuumFillsUp()
    {
        var v = new Suction(60, 3f, 25f);
        Check.Equal(60, v.Room(0));
        Check.Equal(0, v.Room(65));
        Check.Equal(50, v.Percent(30));
        Check.Equal(100, v.Percent(65));
    }

    public static void TheSubmachineGunGoesOnOnlyWhileItIsHeld()
    {
        Check.True(BurstGun.Goes(true, true, 1), "held, with rounds");
        Check.True(!BurstGun.Goes(false, true, 25) && !BurstGun.Goes(true, false, 25) && !BurstGun.Goes(true, true, 0), "let go, a screen is open, empty");
        Check.True(BurstGun.Starts(5f) && !BurstGun.Starts(new BurstGun(200, 22f).Cooldown), "one burst is one alarm");
    }

    public static void TheSubmachineGunIsStrongerThanThePistolButNotByRound()
    {
        // The game's pistol: 60 a round, 7 rounds, one every 0.4 seconds. People have 100.
        var gun = new BurstGun(660, 22f);
        Check.True(gun.Damage < 60f && gun.Damage / gun.Cooldown > 60f / 0.4f, "weaker rounds, more of them");
        Check.True(gun.Damage / gun.Cooldown < 2f * 60f / 0.4f, "not twice as strong");
        Check.True(BurstGun.Rounds * gun.Cooldown is > 2f and < 3f, "a magazine lasts between two and three seconds");
    }

    public static void ThePermanentNamesOfTheGearStay()
    {
        Check.Equal(1048576, (int)ModuleId.Bags);
        Check.Equal(2097152, (int)ModuleId.Vacuum);
        Check.Equal("grossetomod:vacuum", Suction.Id);
        Check.Equal(9, Bags.GamePockets);
        Check.Equal(4194304, (int)ModuleId.Smg);
        Check.Equal("grossetomod:smg,grossetomod:smgmag,25", $"{BurstGun.Id},{BurstGun.MagazineId},{BurstGun.Rounds}");
        var hello = new Hello("0.58.0", ModuleId.Bags | ModuleId.Smg | ModuleId.Vacuum | ModuleId.Battery | ModuleId.Map, true);
        Check.True(Hello.TryDecode(hello.Encode(), out var back) && back!.Modules == hello.Modules, "the new modules travel");
    }
}
