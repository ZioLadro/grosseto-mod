using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Phone;

namespace GrossetoMod.Tests;

public static class BatteryTests
{
    private static readonly BatteryRules Rules = new();

    public static void TheBatteryLastsEightHoursAndWarnsThreeTimes()
    {
        var battery = new Battery(Rules, 1);
        var warnings = new List<(int Minute, double Limit)>();
        for (var minute = 1000; minute <= 1000 + 480; minute++)
        {
            Check.True(!battery.Dead, $"still on after {minute - 1000} minutes");
            if (battery.Advance(minute, false).Warning is { } limit) warnings.Add((minute - 1000, limit));
        }
        Check.True(battery.Dead && battery.Percent == 0, "off after eight hours");
        Check.Equal("384 0.2,432 0.1,480 0", string.Join(",", warnings.Select(w => FormattableString.Invariant($"{w.Minute} {w.Limit}"))));
        Check.True(battery.Advance(2000, false).Warning == null, "said once");
    }

    public static void AtHomeItChargesInTwoHours()
    {
        var battery = new Battery(Rules, 0);
        battery.Advance(0, true);
        Check.True(battery.Charging && battery.Dead, "plugged in, still off");
        battery.Advance(1, true);
        Check.True(!battery.Dead && battery.Percent == 1, "on again at once");
        battery.Advance(60, true);
        Check.Equal(50, battery.Percent);
        battery.Advance(120, true);
        battery.Advance(121, true);
        Check.True(battery.Percent == 100 && !battery.Charging, "full");
        // A night asleep away from home, and a clock that was put back.
        Check.Equal(0.0, battery.Advance(2000, false).Warning);
        Check.Equal(0, battery.Advance(1500, true).Passed);
        Check.True(battery.Dead, "nothing for a clock put back");
    }

    public static void ThePowerbankGivesOnlyWhatIsMissing()
    {
        var battery = new Battery(Rules, 0);
        Check.Equal(0, battery.Plug(100));
        Check.Equal(100, battery.Percent);
        Check.Equal(100, battery.Plug(100));
        battery.Advance(0, false);
        battery.Advance(240, false);
        Check.Equal(50, battery.Plug(100));
        Check.Equal(100, battery.Percent);
        var low = new Battery(Rules, 0);
        Check.Equal(0, low.Plug(30));
        Check.Equal(30, low.Percent);
    }

    public static void ThePowerbankFillsUpAgainInTwoHours()
    {
        double rest = 0;
        var gained = 0;
        for (var minute = 0; minute < 120; minute++) gained += Powerbank.Gain(Rules, 1, ref rest);
        Check.Equal(Powerbank.Full, gained);
    }

    public static void EachPlayerHasTheirOwnCharge()
    {
        var state = new BatteryState { Charges = { [BatteryState.Host] = 0.4, ["7"] = 3, ["8"] = double.NaN } };
        Check.Equal(0.4, state.Of(BatteryState.Host));
        Check.Equal(1.0, state.Of("7"));
        Check.Equal(1.0, state.Of("8"));
        Check.Equal(1.0, state.Of("9"));
    }

    public static void TheBatteryTravels()
    {
        Check.True(BatteryNews.TryDecode(new BatteryNews { Charge = 0.25 }.Encode(), out var news) && news.Charge == 0.25, "a charge");
        Check.True(BatteryNews.TryDecode(new BatteryNews().Encode(), out news) && news.Charge == null, "a question");
        Check.True(!BatteryNews.TryDecode(new BatteryNews { Charge = 2 }.Encode(), out _), "too much");
        Check.True(!BatteryNews.TryDecode(new byte[] { 1, 2 }, out _), "nonsense");
        Check.True(!BatteryNews.TryDecode("null"u8.ToArray(), out _), "nothing");
    }

    public static void ThePermanentNamesOfTheBatteryStay()
    {
        Check.Equal(134217728, (int)ModuleId.Battery);
        Check.Equal("grossetomod:powerbank", Powerbank.Id);
        Check.Equal("35,36", $"{(int)MessageType.BatteryAsk},{(int)MessageType.Battery}");
    }
}
