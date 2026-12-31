namespace GrossetoMod.Core.Clients;

/// <summary>Absolute game minutes: day * 1440 + minutes since midnight.</summary>
public static class GameClock
{
    public const int Day = 1440;

    /// <param name="hhmm">The game's 24 hour time, for example 1830.</param>
    public static int Absolute(int day, int hhmm) => day * Day + hhmm / 100 * 60 + hhmm % 100;

    public static int DayOf(int minute) => minute / Day;

    /// <summary>When to expect somebody with an appointment between two hours of the game: soon, if they have begun.</summary>
    /// <param name="end">2400 for midnight.</param>
    public static int Meeting(int minute, int start, int end)
    {
        const int walk = 45, quarter = 15;
        var time = minute % Day;
        var (from, to) = (Absolute(0, start), Absolute(0, end));
        if (time < from || time >= to) return from;
        return Math.Min((time + walk + quarter - 1) / quarter * quarter, to);
    }

    public static string Format(int minute) => $"{minute % Day / 60:00}:{minute % 60:00}";

    /// <summary>
    /// When the next of the game's afternoons (12:00) or evenings (18:00) begins. Always the very next one, or the game
    /// would take the appointment for one of the hours going on.
    /// </summary>
    public static int NextWindow(int minute)
    {
        var time = minute % Day;
        var midnight = minute - time;
        return time < 12 * 60 ? midnight + 12 * 60 : time < 18 * 60 ? midnight + 18 * 60 : midnight + Day + 12 * 60;
    }
}
