namespace GrossetoMod.Core.Clients;

/// <summary>Absolute game minutes: day * 1440 + minutes since midnight.</summary>
public static class GameClock
{
    public const int Day = 1440;

    /// <param name="hhmm">The game's 24 hour time, for example 1830.</param>
    public static int Absolute(int day, int hhmm) => day * Day + hhmm / 100 * 60 + hhmm % 100;

    public static int DayOf(int minute) => minute / Day;

    public static string Format(int minute) => $"{minute % Day / 60:00}:{minute % 60:00}";

    /// <summary>The first quarter of an hour at or after the given minute, inside visiting hours.</summary>
    public static int NextVisitTime(int minute)
    {
        minute = (minute + 14) / 15 * 15;
        var time = minute % Day;
        var midnight = minute - time;
        if (time < 9 * 60) return midnight + 10 * 60;
        // The game's curfew starts at 21:00.
        return time > 20 * 60 ? midnight + Day + 10 * 60 : minute;
    }
}
