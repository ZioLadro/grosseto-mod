using GrossetoMod.Core.Drugs;

namespace GrossetoMod.Tests;

public static class HighTests
{
    public static void TheLightBeatsTwiceAndNeverJumps()
    {
        float most = 0f, before = Highs.Pulse(0f);
        var peaks = 0;
        for (var i = 1; i <= 2000; i++)
        {
            var now = Highs.Pulse(i / 1000f);
            Check.True(now is >= 0f and <= 1f, $"{now} at {i}");
            // Falling light would tire the eyes if it flickered: only the strokes are quick.
            Check.True(before - now < 0.01f, $"falls from {before} to {now} at {i}");
            Check.True(now - before < 0.03f, $"jumps from {before} to {now} at {i}");
            if (now > before && Highs.Pulse((i + 1) / 1000f) < now) peaks++;
            most = Math.Max(most, now);
            before = now;
        }
        Check.Equal(4, peaks);
        Check.True(most > 0.95f, $"weak: {most}");
    }

    public static void TheLightFollowsTheSoundOfTheGame()
    {
        // Where the strokes are in it, measured in the game.
        foreach (var heard in new[] { 0.05f, 0.78f, 1.5f, 2.23f, 2.97f, 3.72f, 4.43f, 5.17f })
        {
            var beat = Highs.BeatAt(heard, 5.851f);
            Check.True(beat is < 0.05f or > 0.95f, $"{beat} at {heard} s");
        }
        Check.Equal(0f, Highs.BeatAt(3f, 0f));
    }

    public static void TheEyesCloseNowAndThenButNeverQuite()
    {
        float least = 1f, before = Highs.Eyelids(0f);
        var drowsy = 0;
        for (var i = 1; i <= 2200; i++)
        {
            var now = Highs.Eyelids(i / 100f);
            Check.True(now is >= Highs.NodOpen - 0.001f and <= Highs.Drowsy + 0.001f, $"{now} at {i}");
            Check.True(MathF.Abs(now - before) < 0.01f, $"jumps at {i}");
            if (now > Highs.Drowsy - 0.001f) drowsy++;
            least = Math.Min(least, now);
            before = now;
        }
        Check.True(least < Highs.NodOpen + 0.01f, $"no nod: {least}");
        Check.True(drowsy > 1400, $"{drowsy / 100f} s awake of 22");
    }

    public static void NobodyIsStuckWhateverTheSettingsSay()
    {
        Check.Equal(1.1f, Highs.Speed(1.1f));
        Check.Equal(0.4f, Highs.Speed(0f));
        Check.Equal(1.6f, Highs.Speed(50f));
        Check.Equal(1f, Highs.Speed(float.NaN));
    }
}
