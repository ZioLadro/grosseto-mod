using GrossetoMod.Game;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>Short synthesised sounds. If audio cannot be created the game simply stays silent.</summary>
internal sealed class Sfx
{
    private const int Rate = 44100;

    private readonly AudioSource? _source;
    private readonly AudioClip? _card, _hold, _win, _lose;

    public Sfx(GameObject owner, MelonLogger.Instance log)
    {
        try
        {
            _source = owner.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            var noise = new System.Random(7);
            _card = Clip("card", 0.05f, t => ((float)noise.NextDouble() * 2f - 1f) * Fade(t, 0.05f) * 0.5f);
            _hold = Clip("hold", 0.06f, t => Tone(t, 880f) * Fade(t, 0.06f));
            _lose = Clip("lose", 0.22f, t => Tone(t, t < 0.1f ? 247f : 196f) * Fade(t, 0.22f));
            var notes = new[] { 523f, 659f, 784f, 1047f };
            _win = Clip("win", 0.48f, t => Tone(t, notes[Math.Min(3, (int)(t / 0.1f))]) * Fade(t, 0.48f));
        }
        catch (Exception e)
        {
            _source = null;
            log.Warning($"Laptop sounds unavailable: {e.Message}");
        }
    }

    /// <summary>Three knocks on wood. The caller plays it in the world.</summary>
    public static AudioClip Knock()
    {
        var clip = Clip("knock", 0.75f, t =>
        {
            var local = t % 0.25f;
            return ((float)Math.Sin(2.0 * Math.PI * 170.0 * local) + 0.5f * (float)Math.Sin(2.0 * Math.PI * 410.0 * local))
                * (float)Math.Exp(-local * 38f) * 0.6f;
        });
        clip.hideFlags = HideFlags.HideAndDontSave;
        return clip;
    }

    /// <summary>Two notes, seamless when repeated. The caller frees it.</summary>
    public static AudioClip SirenLoop() => Clip("siren", 1.2f, t =>
    {
        // Whole numbers of cycles in each half, so the joins do not click.
        var local = t % 0.6f;
        var angle = 2.0 * Math.PI * (t < 0.6f ? 435.0 : 580.0) * local;
        return ((float)Math.Sin(angle) + 0.35f * (float)Math.Sin(3.0 * angle)) * 0.45f;
    });

    public void Card() => Play(_card);
    public void Hold() => Play(_hold);
    public void Win() => Play(_win);
    public void Lose() => Play(_lose);

    private void Play(AudioClip? clip)
    {
        if (_source != null && clip != null) _source.PlayOneShot(clip, 0.35f * GameApi.MasterVolume);
    }

    /// <summary>Clips are not freed with the object that plays them.</summary>
    public void Dispose()
    {
        foreach (var clip in new[] { _card, _hold, _win, _lose })
            if (clip != null) UnityEngine.Object.Destroy(clip);
    }

    private static float Tone(float t, float frequency) => (float)Math.Sin(2.0 * Math.PI * frequency * t) * 0.5f;
    private static float Fade(float t, float length) => 1f - t / length;

    private static AudioClip Clip(string name, float seconds, Func<float, float> wave)
    {
        var samples = new Il2CppStructArray<float>((int)(Rate * seconds));
        for (var i = 0; i < samples.Length; i++) samples[i] = wave(i / (float)Rate);
        var clip = AudioClip.Create("Grosseto_" + name, samples.Length, 1, Rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
