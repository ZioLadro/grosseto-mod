using GrossetoMod.Game;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>A simple drawn face for the phone.</summary>
internal static class Portrait
{
    private const int Size = 128;

    public static Sprite Create(ClientLook look)
    {
        Color skin = look.Skin;
        var hair = look.Hair;
        var shirt = look.Clothes[0].Color;
        var background = new Color(0.78f, 0.84f, 0.82f);
        var dark = new Color(0.12f, 0.1f, 0.1f);
        var pixels = new Il2CppStructArray<Color>(Size * Size);
        for (var py = 0; py < Size; py++)
        for (var px = 0; px < Size; px++)
        {
            var x = (px + 0.5f) / Size * 2f - 1f;
            var y = (py + 0.5f) / Size * 2f - 1f;
            var color = background;
            if (Oval(x, y, 0f, -1.05f, 0.78f, 0.55f)) color = shirt;
            if (look.LongHair && Math.Abs(x) < 0.5f && y is > -0.55f and < 0.2f) color = hair;
            if (Math.Abs(x) < 0.17f && y is > -0.65f and < -0.2f) color = skin;
            if (Oval(x, y, 0f, 0.2f, 0.52f, 0.6f)) color = hair;
            if (Oval(x, y, 0f, 0.05f, 0.42f, 0.52f) && y < 0.38f - 0.25f * x) color = skin;
            if (look.Glasses == Glasses.Clear && Oval(Math.Abs(x), y, 0.17f, 0.1f, 0.13f, 0.12f) && !Oval(Math.Abs(x), y, 0.17f, 0.1f, 0.1f, 0.09f)) color = dark;
            if (Oval(Math.Abs(x), y, 0.17f, 0.1f, 0.04f, 0.045f)) color = dark;
            if (look.Glasses == Glasses.Dark && Oval(Math.Abs(x), y, 0.17f, 0.1f, 0.15f, 0.12f)) color = dark;
            if (look.Moustache && Oval(x, y, 0f, -0.13f, 0.17f, 0.045f)) color = hair;
            if (Oval(x, y, 0f, -0.17f, 0.18f, 0.11f) && y < -0.19f) color = new Color(0.62f, 0.22f, 0.2f);
            if (look.Hat is { } hat && ((Oval(x, y, 0f, 0.36f, 0.5f, 0.5f) && y > 0.36f)
                || Oval(x, y, 0f, 0.38f, look.WideBrim ? 0.85f : 0.58f, 0.08f))) color = hat;
            pixels[py * Size + px] = color;
        }
        return ToSprite(pixels);
    }

    /// <summary>A grey outline for a number that is not in the address book.</summary>
    public static Sprite Unknown()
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
        return ToSprite(pixels);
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
