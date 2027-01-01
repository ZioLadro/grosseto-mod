using GrossetoMod.Core.Clients;

/// <summary>A year with every client a friend, see <see cref="PlayedTown"/>.</summary>
public static class BalanceTests
{
    private const int Weeks = 52;

    public static void AYearOfAppointmentsIsReasonable()
    {
        var town = new PlayedTown(7, 0.8, new Place("rv", "RV"));
        for (var minute = 7 * 60; minute < Weeks * 7 * GameClock.Day; minute += 5) town.Step(minute);
        double PerWeek(int total) => total / (double)Weeks;
        var (home, inTown) = (PerWeek(town.Sold.Values.Sum(s => s.Home)), PerWeek(town.Sold.Values.Sum(s => s.Town)));
        Console.WriteLine($"  {home:0.0} at the door and {inTown:0.0} in town a week, ${PerWeek(town.Sold.Values.Sum(s => s.Money)):0}; "
            + string.Join(", ", town.Sold.Select(s => $"{s.Key} {PerWeek(s.Value.Home + s.Value.Town):0.0}")));
        Check.True(town.MostOpen <= 3 && town.MostPerDay <= 8, "limits exceeded");
        Check.True(home is > 4 and <= 14, $"{home} visits a week");
        Check.True(home + inTown is > 20 and < 56, $"{home + inTown} appointments a week");
        Check.True(town.Sold.Values.All(s => s.Home + s.Town > Weeks * 0.5), "somebody hardly ever writes");
    }
}
