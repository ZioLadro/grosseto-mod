using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>
/// The game's own fonts and shapes, taken from memory while it runs, for the screens that must look like its own.
/// Positions as in <see cref="Ui"/>. If a piece is missing the screen still works, only plainer.
/// </summary>
internal static class Look
{
    public const string Plain = "OpenSans-SemiBold SDF", Slanted = "OpenSans-SemiBoldItalic SDF", Bold = "OpenSans-Bold SDF", Pixels = "VPPixel-Simplified SDF";
    public const string Round = "Rectangle_RoundedEdges", RoundTop = "Rectangle_RoundedEdges_Top", Frame = "Outline_RoundedEdges 1", Shadow = "Rect shade", Disc = "Circle";

    // The old computer of the laundering station.
    public static readonly Color Desk = Hex(0x495A6C), Bar = Hex(0x404B57), Panel = Hex(0x3D4B57), Line = Hex(0x485B70), Mist = Hex(0x9FB5CC), Pale = Hex(0xC9E3FD), Orange = Hex(0xFFA23D), Stop = Hex(0xE7412F);
    // The tables of the casino.
    public static readonly Color Money = Hex(0x54E717), NoMoney = Hex(0xE73417), Gold = Hex(0xFFC75A), Grey = Hex(0xBCBCBC), Red = Hex(0x873131), Dark = Hex(0x262626), Blue = Hex(0x2E80DB), Chosen = Hex(0x00B6FF), Lost = Hex(0xF33636);

    private static readonly Dictionary<string, TMP_FontAsset> Fonts = new();
    private static readonly Dictionary<string, Sprite> Sprites = new();
    private static Material? _outlined, _outlinedPlain;

    public static Color Hex(int rgb, float alpha = 1f) => new((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);

    /// <summary>Looks for what is not known yet, or was unloaded meanwhile. Call before building a screen.</summary>
    public static void Prepare()
    {
        if (new[] { Plain, Slanted, Bold, Pixels }.Any(n => !Fonts.TryGetValue(n, out var f) || f == null))
            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) Fonts[font.name] = font;
        if (_outlined == null) _outlined = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == "OpenSans-SemiBoldItalic Atlas Outlined");
        if (_outlinedPlain == null) _outlinedPlain = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == "OpenSans-SemiBold SDF More Outlined");
        var shapes = new HashSet<string> { Round, RoundTop, Frame, Shadow, Disc };
        if (shapes.All(n => Sprites.TryGetValue(n, out var s) && s != null)) return;
        foreach (var sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            if (shapes.Contains(sprite.name)) Sprites[sprite.name] = sprite;
    }

    public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, float x, float y, float width, float height,
        TextAlignmentOptions align = TextAlignmentOptions.Center, string font = Plain)
    {
        var label = Ui.Child("Label", parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        if (Fonts.TryGetValue(font, out var found) && found != null) label.font = found;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;
        label.text = text;
        return label;
    }

    /// <summary>Only for <see cref="Slanted"/> and <see cref="Plain"/> text.</summary>
    public static TextMeshProUGUI Outline(TextMeshProUGUI label)
    {
        var material = label.font != null && label.font.name == Plain ? _outlinedPlain : _outlined;
        if (material != null) label.fontSharedMaterial = material;
        return label;
    }

    /// <param name="radius">Of the corners, in pixels.</param>
    public static Image Box(string name, Transform parent, Color color, float x, float y, float width, float height, float radius = 12f, string shape = Round)
    {
        var image = Ui.Box(name, parent, color, x, y, width, height);
        Shape(image, shape, radius);
        return image;
    }

    public static void Shape(Image image, string shape, float radius)
    {
        if (!Sprites.TryGetValue(shape, out var sprite) || sprite == null) return;
        image.sprite = sprite;
        image.type = sprite.border.x > 0f ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = Math.Max(0.1f, sprite.border.x * 100f / sprite.pixelsPerUnit / Math.Max(1f, radius));
    }

    /// <summary>The soft dark edge that the game puts under its panels and icons.</summary>
    public static void Shade(Transform parent, float x, float y, float width, float height, float edge = 24f, float alpha = 0.6f)
    {
        if (!Sprites.TryGetValue(Shadow, out var sprite) || sprite == null) return;
        Box("Shade", parent, new Color(0f, 0f, 0f, alpha), x - edge, y - edge, width + 2f * edge, height + 2f * edge, edge * 2f, Shadow).raycastTarget = false;
    }

    /// <summary>Darker under the mouse and when pressed, grey when it cannot be used, slanted capitals: like the buttons of the game.</summary>
    public static (Button Button, TextMeshProUGUI Label) Button(Transform parent, string text, float size, Color color, float x, float y, float width, float height, Action onClick, float radius = 10f)
    {
        var box = Box("Button", parent, Color.white, x, y, width, height, radius);
        var button = Ui.MakeClickable(box, onClick);
        Tint(button, color);
        return (button, Text(box.transform, text.ToUpperInvariant(), size, Color.white, 0f, 0f, width, height, font: Slanted));
    }

    public static void Tint(Button button, Color color)
    {
        Color Times(float by) => new(color.r * by, color.g * by, color.b * by, color.a);
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = color;
        colors.highlightedColor = Times(0.88f);
        colors.pressedColor = Times(0.73f);
        colors.disabledColor = new Color(color.r * 0.6f + 0.1f, color.g * 0.6f + 0.1f, color.b * 0.6f + 0.1f, color.a * 0.5f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
    }

    public static Slider Slider(Transform parent, int steps, float x, float y, float width, Action<int> onChange)
    {
        const float knob = 26f, high = 12f;
        var back = Box("Slider", parent, Hex(0x4C4C4B), x, y, width, high, high / 2f);
        var area = Ui.Child("Area", back.transform, knob / 2f, 0f, width - knob, high);
        var handle = Box("Handle", area, Color.white, 0f, 0f, knob, knob, knob / 2f, Disc);
        var slider = back.gameObject.AddComponent<Slider>();
        slider.targetGraphic = handle;
        slider.handleRect = handle.rectTransform;
        handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        handle.rectTransform.anchoredPosition = Vector2.zero;
        handle.rectTransform.sizeDelta = new Vector2(knob, knob - high);
        var colors = slider.colors;
        colors.normalColor = colors.selectedColor = Hex(0x7D7D7D);
        colors.highlightedColor = Hex(0x9A9A9A);
        colors.pressedColor = Hex(0xBCBCBC);
        slider.colors = colors;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.wholeNumbers = true;
        slider.minValue = 1f;
        slider.maxValue = steps;
        slider.onValueChanged.AddListener((UnityAction<float>)(v => onChange((int)Math.Round(v))));
        return slider;
    }

    public static RawImage Picture(string name, Transform parent, Texture? texture, Rect part, float x, float y, float width, float height)
    {
        var image = Ui.Child(name, parent, x, y, width, height).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = texture;
        image.uvRect = part;
        if (texture == null) image.enabled = false;
        return image;
    }
}
