using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>Suit and other symbols drawn by formula, so no image files or special fonts are needed.</summary>
internal static class SuitSprites
{
    private const int Size = 96;
    private static readonly Sprite?[] Cache = new Sprite?[5];

    /// <param name="suit">0 clubs, 1 diamonds, 2 hearts, 3 spades, 4 an eye.</param>
    public static Sprite Get(int suit)
    {
        var cached = Cache[suit];
        if (cached != null) return cached;
        var pixels = new Il2CppStructArray<Color>(Size * Size);
        for (var py = 0; py < Size; py++)
        for (var px = 0; px < Size; px++)
        {
            // Four samples per pixel for smooth edges.
            var hits = 0;
            for (var s = 0; s < 4; s++)
            {
                var x = (px + 0.25f + 0.5f * (s % 2)) / Size * 2f - 1f;
                var y = (py + 0.25f + 0.5f * (s / 2)) / Size * 2f - 1f;
                if (Inside(suit, x, y)) hits++;
            }
            pixels[py * Size + px] = new Color(1f, 1f, 1f, hits / 4f);
        }
        var texture = new Texture2D(Size, Size) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        Cache[suit] = sprite;
        return sprite;
    }

    private static bool Inside(int suit, float x, float y) => suit switch
    {
        0 => Circle(x, y - 0.42f) || Circle(x - 0.42f, y + 0.14f) || Circle(x + 0.42f, y + 0.14f) || Stem(x, y),
        1 => Math.Abs(x) / 0.68f + Math.Abs(y) / 0.95f <= 1f,
        2 => Heart(x * 1.25f, y * 1.25f + 0.1f),
        4 => x * x + (y + 0.75f) * (y + 0.75f) <= 1.5f && x * x + (y - 0.75f) * (y - 0.75f) <= 1.5f && x * x + y * y is <= 0.045f or >= 0.13f,
        _ => Heart(x * 1.3f, -y * 1.4f + 0.3f) || Stem(x, y),
    };

    private static bool Circle(float x, float y) => x * x + y * y <= 0.4f * 0.4f;

    private static bool Heart(float x, float y)
    {
        var a = x * x + y * y - 1f;
        return a * a * a - x * x * y * y * y <= 0f;
    }

    private static bool Stem(float x, float y) =>
        y is >= -0.95f and <= 0f && Math.Abs(x) <= 0.07f + 0.3f * Math.Max(0f, -0.35f - y);
}
