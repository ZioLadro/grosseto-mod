using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Police;

/// <summary>When the cars of the station go round the walls: one for some hours of the day, both for most of the night.</summary>
public static class CarPlan
{
    public const int Most = 2;

    /// <summary>The car that also goes to the raids. It stays in the yard by day.</summary>
    public const int RaidCar = 0;

    /// <param name="minute">Absolute, see <see cref="GameClock"/>.</param>
    public static bool IsOut(int car, int minute)
    {
        var time = minute % GameClock.Day;
        return car switch
        {
            0 => time >= 22 * 60 || time < 3 * 60 + 30,
            1 => time is >= 10 * 60 and < 12 * 60 or >= 16 * 60 and < 18 * 60 || time >= 20 * 60 + 30 || time < 4 * 60 + 30,
            _ => false,
        };
    }
}
