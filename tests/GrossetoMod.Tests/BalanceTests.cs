using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Sting;

/// <summary>A year with every client a friend, see <see cref="PlayedTown"/>.</summary>
public static class BalanceTests
{
    private const int Weeks = 52;

    public static void AYearOfAppointmentsIsReasonable()
    {
        var town = new PlayedTown(7, 0.8, new Place("rv", "RV"));
        var raids = 0;
        for (var minute = 7 * 60; minute < Weeks * 7 * GameClock.Day; minute += 5)
        {
            town.Step(minute);
            if (!town.Sting.RaidDue(minute)) continue;
            town.Sting.RaidDone(0, Array.Empty<LostGoods>(), minute);
            town.Sting.ReportRead();
            raids++;
        }
        double PerWeek(int total) => total / (double)Weeks;
        var (home, inTown) = (PerWeek(town.Sold.Values.Sum(s => s.Home)), PerWeek(town.Sold.Values.Sum(s => s.Town)));
        Console.WriteLine($"  {home:0.0} at the door and {inTown:0.0} in town a week, ${PerWeek(town.Sold.Values.Sum(s => s.Money)):0}, {PerWeek(town.Traps):0.00} traps, {PerWeek(raids):0.00} raids; "
            + string.Join(", ", town.Sold.Select(s => $"{s.Key} {PerWeek(s.Value.Home + s.Value.Town):0.0}")));
        Check.True(town.MostOpen <= 3 && town.MostPerDay <= 8, "limits exceeded");
        Check.True(home is > 4 and <= 14, $"{home} visits a week");
        Check.True(home + inTown is > 20 and < 56, $"{home + inTown} appointments a week");
        Check.True(town.Sold.Values.All(s => s.Home + s.Town > Weeks * 0.5), "somebody hardly ever writes");
        Check.True(PerWeek(raids) is > 0.1 and < 1.75, $"{PerWeek(raids)} raids a week");
    }
}
