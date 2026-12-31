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

    /// <summary>A sound of the game, or ours if it is missing.</summary>
    public void Play(AudioClip? clip, Action? instead = null)
    {
        if (clip == null) instead?.Invoke();
        else if (_source != null) _source.PlayOneShot(clip, 0.5f);
    }

    public void Loop(AudioClip? clip)
    {
        if (_source == null || clip == null) return;
        _source.clip = clip;
        _source.loop = true;
        _source.volume = 0.5f;
        _source.Play();
    }

    public void StopLoop()
    {
        if (_source == null) return;
        _source.Stop();
        _source.loop = false;
        _source.volume = 1f;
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

    /// <summary>The caller frees it.</summary>
    /// <param name="low">The long, hoarse voice of a siamese.</param>
    public static AudioClip Meow(bool low)
    {
        var length = low ? 0.95f : 0.65f;
        double angle = 0;
        return Clip("meow", length, t =>
        {
            var progress = t / length;
            // Up quickly, then slowly down; the mouth opens and closes with it.
            var bend = progress < 0.25f ? progress / 0.25f : 1f - (progress - 0.25f) / 0.75f * 0.8f;
            var frequency = (low ? 330f : 520f) + (low ? 230f : 300f) * bend + 9f * (float)Math.Sin(2.0 * Math.PI * 7.0 * t);
            angle += 2.0 * Math.PI * frequency / Rate;
            var open = (float)Math.Sin(Math.PI * Math.Min(1f, progress * 1.1f));
            var wave = Math.Sin(angle) + 0.7 * open * Math.Sin(2 * angle) + 0.45 * open * Math.Sin(3 * angle) + (low ? 0.35 : 0.12) * Math.Sin(4 * angle);
            var volume = Math.Min(1f, t / 0.05f) * Math.Min(1f, (length - t) / 0.18f);
            return (float)wave * volume * 0.28f;
        });
    }

    /// <summary>The caller frees it.</summary>
    public static AudioClip Purr()
    {
        var noise = new System.Random(3);
        var smooth = 0f;
        return Clip("purr", 3.2f, t =>
        {
            smooth += (((float)noise.NextDouble() * 2f - 1f) - smooth) * 0.06f;
            var beat = 0.5f + 0.5f * (float)Math.Sin(2.0 * Math.PI * 25.0 * t);
            // In and out with the breath.
            var breath = 0.65f + 0.35f * (float)Math.Sin(2.0 * Math.PI * 0.62 * t);
            return (smooth * 2.2f + 0.25f * (float)Math.Sin(2.0 * Math.PI * 52.0 * t)) * beat * breath * Math.Min(1f, Math.Min(t, 3.2f - t) / 0.3f);
        });
    }

    /// <summary>Dry leaves over a wire mesh. The caller frees it.</summary>
    public static AudioClip Swish()
    {
        var noise = new System.Random(11);
        var last = 0f;
        return Clip("swish", 0.28f, t =>
        {
            var next = (float)noise.NextDouble() * 2f - 1f;
            var high = next - last;
            last = next;
            return high * 0.35f * (float)Math.Sin(Math.PI * t / 0.28f);
        });
    }

    /// <summary>A heavy plate that comes down. The caller frees it.</summary>
    public static AudioClip Thud()
    {
        var noise = new System.Random(5);
        return Clip("thud", 0.3f, t => ((float)Math.Sin(2.0 * Math.PI * (95.0 - 120.0 * t) * t) + 0.25f * ((float)noise.NextDouble() * 2f - 1f) * (float)Math.Exp(-t * 60f)) * (float)Math.Exp(-t * 14f) * 0.8f);
    }

    /// <summary>Air that escapes. The caller frees it.</summary>
    public static AudioClip Hiss()
    {
        var noise = new System.Random(9);
        return Clip("hiss", 0.7f, t => ((float)noise.NextDouble() * 2f - 1f) * 0.3f * Fade(t, 0.7f) * Math.Min(1f, t / 0.05f));
    }

    /// <summary>The motor of a vacuum cleaner, seamless when repeated. The caller frees it.</summary>
    public static AudioClip Motor()
    {
        const float length = 1f, join = 0.1f;
        var noise = new System.Random(13);
        var air = Enumerable.Range(0, (int)(Rate * (length + join)) + 1).Select(_ => (float)noise.NextDouble() * 2f - 1f).ToArray();
        return Clip("motor", length, t =>
        {
            var i = (int)(t * Rate);
            // The end of the noise fades into its beginning. The notes have whole cycles.
            var blow = t < join ? air[i] * (t / join) + air[i + (int)(Rate * length)] * (1f - t / join) : air[i];
            return 0.12f * blow + 0.2f * (float)Math.Sin(2.0 * Math.PI * 118.0 * t) + 0.12f * (float)Math.Sin(2.0 * Math.PI * 236.0 * t) + 0.05f * (float)Math.Sin(2.0 * Math.PI * 590.0 * t);
        });
    }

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
