namespace GrossetoMod.Core.Drugs;

/// <summary>What the drugs of this mod do to those who take them, as far as it is numbers.</summary>
public enum High { None, Hash, Mdma, Heroin }

public static class Highs
{
    /// <summary>Seconds between one nod and the next, and how long the eyes take to close and open again.</summary>
    public const float NodEvery = 11f, NodLasts = 3.2f;
    /// <summary>How far the eyes stay open in a nod: one must still see where one goes.</summary>
    public const float NodOpen = 0.42f, Drowsy = 0.78f;

    /// <summary>In the recording of the game: how many beats, and the silence before the first.</summary>
    private const float Beats = 8f, Silence = 0.05f;

    /// <summary>Where one is between two beats of the sound of the game, whose two strokes are 0.27 of a beat apart.</summary>
    public static float BeatAt(float time, float length) => length <= 0f ? 0f : (time - Silence) / length * Beats is var beat ? beat - MathF.Floor(beat) : 0f;

    /// <summary>The light of a heart that beats: up at once with each of its two strokes, then slowly down.</summary>
    /// <param name="beat">0 to 1, from one beat to the next.</param>
    /// <returns>0 to 1.</returns>
    public static float Pulse(float beat)
    {
        beat -= MathF.Floor(beat);
        static float Stroke(float after) => after < 0f ? 0f : after < 0.06f ? after / 0.06f : MathF.Exp(-(after - 0.06f) * 7f);
        // The tail of the last beat, or there would be a step between one and the next.
        return Math.Min(1f, Math.Max(Math.Max(Stroke(beat), 0.7f * Stroke(beat - 0.27f)), 0.7f * Stroke(beat + 0.73f)));
    }

    /// <summary>How open the eyes are, after so many seconds of heroin.</summary>
    public static float Eyelids(float seconds)
    {
        var at = seconds % NodEvery - (NodEvery - NodLasts);
        if (seconds < 0f || at < 0f) return Drowsy;
        return Drowsy - (Drowsy - NodOpen) * (1f - MathF.Cos(at / NodLasts * MathF.Tau)) / 2f;
    }

    /// <summary>For walking and working: what the settings say, but nobody may end up stuck or flying.</summary>
    public static float Speed(float wanted) => float.IsFinite(wanted) ? Math.Clamp(wanted, 0.4f, 1.6f) : 1f;
}
