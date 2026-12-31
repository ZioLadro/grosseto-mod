using GrossetoMod.Game;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>The faces on the phone, and the drawn icons.</summary>
internal static class Portrait
{
    private const int Size = 128;

    private static readonly Dictionary<string, (Sprite Sprite, Texture2D Film)> Faces = new();
    private static readonly HashSet<string> Taken = new();
    private static readonly Dictionary<string, float> Due = new();

    /// <summary>A grey outline until <see cref="Shoot"/>: the same sprite then shows the face, wherever the game has put it.</summary>
    public static Sprite Of(string saveId)
    {
        if (Faces.TryGetValue(saveId, out var face)) return face.Sprite;
        const int large = PhotoStudio.Size, times = large / Size;
        var small = Outline();
        var pixels = new Il2CppStructArray<Color>(large * large);
        for (var i = 0; i < pixels.Length; i++) pixels[i] = small[i / large / times * Size + i % large / times];
        var film = new Texture2D(large, large, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
        film.SetPixels(pixels);
        film.Apply();
        var sprite = Sprite.Create(film, new Rect(0f, 0f, large, large), new Vector2(0.5f, 0.5f));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        Faces[saveId] = (sprite, film);
        return sprite;
    }

    /// <summary>Once for each character, as soon as they are dressed. Faces do not change from save to save.</summary>
    public static void Shoot(string saveId, Il2CppScheduleOne.NPCs.NPC model)
    {
        if (!Faces.TryGetValue(saveId, out var face) || Taken.Contains(saveId)) return;
        // Hair and make-up arrive a moment after the clothes.
        if (!Due.TryGetValue(saveId, out var due)) Due[saveId] = due = Time.unscaledTime + 4f;
        if (Time.unscaledTime < due) return;
        Taken.Add(saveId);
        MelonLoader.MelonCoroutines.Start(PhotoStudio.TakeSoon(model, face.Film, e => MelonLoader.MelonLogger.Warning($"[GrossetoMod] No portrait of {saveId}: {e.Message}")));
    }

    /// <summary>A grey outline for a number that is not in the address book.</summary>
    public static Sprite Unknown() => ToSprite(Outline());

    private static Il2CppStructArray<Color> Outline()
    {
        var pixels = new Il2CppStructArray<Color>(Size * Size);
        for (var py = 0; py < Size; py++)
        for (var px = 0; px < Size; px++)
        {
            var x = (px + 0.5f) / Size * 2f - 1f;
            var y = (py + 0.5f) / Size * 2f - 1f;
            var person = Oval(x, y, 0f, -1.05f, 0.78f, 0.6f) || Oval(x, y, 0f, 0.12f, 0.42f, 0.5f);
            pixels[py * Size + px] = person ? new Color(0.42f, 0.45f, 0.5f) : new Color(0.75f, 0.77f, 0.8f);
        }
        return pixels;
    }

    /// <summary>A tin with a paw on the label.</summary>
    public static Sprite CatFood()
    {
        var pixels = new Il2CppStructArray<Color>(Size * Size);
        for (var py = 0; py < Size; py++)
        for (var px = 0; px < Size; px++)
        {
            var x = (px + 0.5f) / Size * 2f - 1f;
            var y = (py + 0.5f) / Size * 2f - 1f;
            var color = new Color(0f, 0f, 0f, 0f);
            var tin = new Color(0.72f, 0.74f, 0.78f);
            if (Math.Abs(x) < 0.72f && Math.Abs(y) < 0.45f || Oval(x, y, 0f, -0.45f, 0.72f, 0.2f)) color = Math.Abs(y + 0.05f) < 0.38f ? new Color(0.85f, 0.35f, 0.2f) : tin;
            if (Oval(x, y, 0f, 0.45f, 0.72f, 0.2f)) color = Oval(x, y, 0f, 0.45f, 0.62f, 0.14f) ? new Color(0.85f, 0.87f, 0.9f) : tin;
            if (Oval(x, y, 0f, -0.17f, 0.19f, 0.15f) || Oval(Math.Abs(x), y, 0.09f, 0.1f, 0.065f, 0.09f) || Oval(Math.Abs(x), y, 0.25f, 0.01f, 0.06f, 0.08f)) color = new Color(1f, 0.95f, 0.85f);
            pixels[py * Size + px] = color;
        }
        return ToSprite(pixels);
    }

    public static Sprite WeedScraps() => Draw((x, y) =>
    {
        // Loose leaves and stems in a small heap.
        var clear = new Color(0f, 0f, 0f, 0f);
        if (y < -0.62f || y > 0.5f - 1.1f * x * x) return clear;
        var pattern = Mathf.Sin(x * 23f + y * 9f) + Mathf.Sin(y * 27f - x * 13f) + Mathf.Sin((x + y) * 17f);
        if (pattern < -1.5f) return clear;
        if (pattern > 1.7f) return new Color(0.72f, 0.62f, 0.36f);
        return pattern > 0.2f ? new Color(0.45f, 0.62f, 0.27f) : new Color(0.3f, 0.46f, 0.19f);
    });

    public static Sprite SiftedScraps() => Draw((x, y) =>
    {
        // A smooth heap of fine grains.
        var top = 0.35f - 1.15f * x * x;
        if (y < -0.5f || y > top) return new Color(0f, 0f, 0f, 0f);
        var grain = Mathf.Sin(x * 71f + y * 37f) * Mathf.Sin(y * 83f - x * 29f);
        var light = 0.85f + 0.25f * (y + 0.5f) + (grain > 0.55f ? 0.18f : 0f);
        return new Color(0.58f * light, 0.55f * light, 0.27f * light);
    });

    public static Sprite Hash() => Draw((x, y) =>
    {
        // A slab seen from one corner: a lozenge for the top, and the two sides below it.
        const float Half = 0.42f, Height = 0.36f;
        var edge = Half * (1f - Math.Abs(x) / 0.85f);
        if (edge < 0f || y > 0.2f + edge || y < 0.2f - Height - edge) return new Color(0f, 0f, 0f, 0f);
        if (y > 0.2f - edge) return Math.Abs(y - 0.2f) < 0.05f && Math.Abs(x) < 0.4f ? new Color(0.47f, 0.29f, 0.13f) : new Color(0.62f, 0.4f, 0.19f);
        return x < 0f ? new Color(0.42f, 0.26f, 0.12f) : new Color(0.3f, 0.18f, 0.08f);
    });

    public static Sprite Pill(Core.Pills.PillLook look) => Draw((x, y) =>
    {
        // From above, a little from the front: the edge shows below.
        const float Top = 0.8f, Edge = 0.16f;
        var (r, g, b) = Core.Pills.PillLook.Paint(look.Color);
        float px = x / Top, py = (y - Edge / 2f) / Top;
        var light = px * px + py * py <= 1f ? Core.Pills.PillLook.Light(look.Stamp, px, py)
            : Math.Abs(px) <= 1f && y < 0f && (px * px + (y + Edge / 2f) / Top * ((y + Edge / 2f) / Top) <= 1f || y > -Edge / 2f) ? 0.7f : 0f;
        return light == 0f ? new Color(0f, 0f, 0f, 0f) : new Color(Math.Min(1f, r * light), Math.Min(1f, g * light), Math.Min(1f, b * light));
    });

    /// <summary>A clear bag of pale powder, closed at the top.</summary>
    public static Sprite Powder(Color powder, Color cap) => Draw((x, y) =>
    {
        if (Math.Abs(x) > 0.6f || y < -0.8f || y > 0.8f) return new Color(0f, 0f, 0f, 0f);
        if (y > 0.62f) return cap;
        if (y > 0.2f + 0.08f * Mathf.Sin(x * 5f)) return new Color(0.82f, 0.87f, 0.92f, 0.55f);
        var grain = Mathf.Sin(x * 67f + y * 41f) * Mathf.Sin(y * 79f - x * 31f);
        var light = 0.9f + 0.08f * (y + 0.8f) - (grain > 0.6f ? 0.1f : 0f);
        return new Color(powder.r * light, powder.g * light, powder.b * light);
    });

    /// <summary>A small round flask, half full.</summary>
    public static Sprite Flask(Color liquid) => Draw((x, y) =>
    {
        var round = x * x + (y + 0.25f) * (y + 0.25f);
        var neck = Math.Abs(x) < 0.17f && y is > 0.2f and < 0.75f;
        if (Math.Abs(x) < 0.26f && y is >= 0.7f and < 0.82f) return new Color(0.75f, 0.82f, 0.88f);
        if (round > 0.55f * 0.55f && !neck) return new Color(0f, 0f, 0f, 0f);
        if (y < -0.1f + 0.03f * Mathf.Sin(x * 9f) && round < 0.49f * 0.49f) return liquid * (x < -0.2f && y > -0.45f ? 1.25f : 1f) + new Color(0f, 0f, 0f, 1f);
        return round > 0.49f * 0.49f && !neck || neck && Math.Abs(x) > 0.11f ? new Color(0.75f, 0.82f, 0.88f, 0.9f) : new Color(0.8f, 0.88f, 0.95f, 0.45f);
    });

    /// <summary>A few rough lumps in a heap.</summary>
    public static Sprite Lumps(Color color) => Draw((x, y) =>
    {
        foreach (var (cx, cy, size, light) in new[] { (0.05f, 0.18f, 0.42f, 1.15f), (-0.36f, -0.3f, 0.4f, 1f), (0.36f, -0.3f, 0.4f, 0.85f) })
        {
            var turn = Mathf.Atan2(y - cy, x - cx);
            var edge = size * (0.88f + 0.09f * Mathf.Sin(turn * 5f + cx * 20f) + 0.05f * Mathf.Sin(turn * 9f));
            var far = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            if (far > edge) continue;
            var shade = light * (0.85f + 0.3f * (y - cy) / size) * (Mathf.Sin(x * 23f + cy * 9f) * Mathf.Sin(y * 19f) > 0.45f ? 0.86f : 1f);
            return new Color(Math.Min(1f, color.r * shade), Math.Min(1f, color.g * shade), Math.Min(1f, color.b * shade));
        }
        return new Color(0f, 0f, 0f, 0f);
    });

    /// <param name="paint">The color at a point; both coordinates go from -1 to 1.</param>
    private static Sprite Draw(Func<float, float, Color> paint)
    {
        var pixels = new Il2CppStructArray<Color>(Size * Size);
        for (var py = 0; py < Size; py++)
        for (var px = 0; px < Size; px++)
            pixels[py * Size + px] = paint((px + 0.5f) / Size * 2f - 1f, (py + 0.5f) / Size * 2f - 1f);
        return ToSprite(pixels);
    }

    private static Sprite ToSprite(Il2CppStructArray<Color> pixels)
    {
        var texture = new Texture2D(Size, Size) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static bool Oval(float x, float y, float cx, float cy, float rx, float ry)
    {
        var dx = (x - cx) / rx;
        var dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1f;
    }
}
