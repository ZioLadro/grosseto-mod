using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>The backgrounds of the desktop: plain colours, the phone's own, and pictures that the game has in memory.</summary>
internal static class Wallpapers
{
    public const string Default = "color:495A6C";
    private const string Phone = "phone", Color = "color:", Picture = "picture:";
    private const string PhonePattern = "Guilloche";

    private static readonly string[] Colors = { "495A6C", "22534F", "2F4F8F", "5B3A3A", "262626" };

    /// <summary>With the part to show, from the lower left corner: some of the paintings have empty edges.</summary>
    private static readonly Dictionary<string, Rect> Pictures = new()
    {
        ["3-city"] = Whole, ["Region_Northtown"] = Whole, ["Region_Westville"] = Whole, ["Region_Downtown"] = Whole, ["Region_Docks"] = Whole, ["Region_Suburbia"] = Whole, ["Region_Uptown"] = Whole,
        ["Screenshot_21-14-19"] = Whole, ["Screenshot_21-14-39"] = Whole, ["Screenshot_21-16-33"] = Whole, ["GrossetoFromAbove"] = Whole,
        ["beach day art"] = new Rect(0f, 0.12f, 1f, 0.72f), ["duck art"] = new Rect(0f, 0.12f, 1f, 0.72f),
    };

    private static readonly Dictionary<string, Texture2D> Found = new();

    private static Rect Whole => new(0f, 0f, 1f, 1f);

    /// <summary>Those that can be shown now.</summary>
    public static List<string> All()
    {
        Found.Clear();
        // Not in memory until somebody asks for it.
        CornerMap.FromAbove();
        foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            if (texture.name == PhonePattern || Pictures.ContainsKey(texture.name)) Found[texture.name] = texture;
        var all = Colors.Select(c => Color + c).ToList();
        if (Found.ContainsKey(PhonePattern)) all.Add(Phone);
        all.AddRange(Pictures.Keys.Where(Found.ContainsKey).Select(n => Picture + n));
        return all;
    }

    /// <summary>Fills a rectangle. What is not known, or not in memory, becomes the plain default.</summary>
    /// <returns>What was drawn, to take away before the next one.</returns>
    public static GameObject Draw(string wallpaper, Transform parent, float width, float height)
    {
        var root = Ui.Child("Wallpaper", parent, 0f, 0f, width, height);
        root.SetAsFirstSibling();
        if (Found.Count == 0 || Found.Values.Any(t => t == null) || wallpaper.StartsWith(Picture) && !Found.ContainsKey(wallpaper[Picture.Length..])) All();
        if (wallpaper == Phone && Found.TryGetValue(PhonePattern, out var pattern))
        {
            Ui.Box("Color", root, Look.Hex(0x676767), 0f, 0f, width, height).raycastTarget = false;
            Look.Picture("Pattern", root, pattern, Cover(Whole, pattern, width, height), 0f, 0f, width, height).color = Look.Hex(0x535353);
        }
        else if (wallpaper.StartsWith(Picture) && Found.TryGetValue(wallpaper[Picture.Length..], out var picture))
            Look.Picture("Picture", root, picture, Cover(Pictures[picture.name], picture, width, height), 0f, 0f, width, height);
        else
        {
            var plain = wallpaper.StartsWith(Color) && int.TryParse(wallpaper[Color.Length..], System.Globalization.NumberStyles.HexNumber, null, out var rgb) ? Look.Hex(rgb) : Look.Desk;
            Ui.Box("Color", root, plain, 0f, 0f, width, height).raycastTarget = false;
        }
        return root.gameObject;
    }

    /// <summary>The largest middle part with the shape of the rectangle.</summary>
    private static Rect Cover(Rect part, Texture texture, float width, float height)
    {
        // The paintings are stored square, whatever the shape of their frame.
        var shape = part.height < 1f ? 1.4f : texture.width * part.width / (texture.height * part.height);
        var wanted = width / height;
        var (w, h) = shape > wanted ? (part.width * wanted / shape, part.height) : (part.width, part.height * shape / wanted);
        return new Rect(part.x + (part.width - w) / 2f, part.y + (part.height - h) / 2f, w, h);
    }
}

/// <summary>The window where one chooses the background.</summary>
internal sealed class WallpaperView : ILaptopWindow
{
    private const int Columns = 5;
    private readonly GameObject _root;
    private readonly Dictionary<string, Image> _frames = new();

    public WallpaperView(Transform desktop, float x, float y, Core.Localization.Localizer texts, string chosen, Action<string> choose, Action onClose)
    {
        (_root, var inside) = CasinoWindow.Window(desktop, x, y, texts.Get("desktop.wallpaper"), onClose);
        Ui.Box("Back", inside, Look.Desk, 0f, 0f, CasinoWindow.Width, CasinoWindow.Height - CasinoWindow.TitleHeight);
        const float wide = 296f, high = 164f, gap = 22f, left = 36f, top = 30f;
        var all = Wallpapers.All();
        for (var i = 0; i < all.Count; i++)
        {
            var wallpaper = all[i];
            var (tileX, tileY) = (left + i % Columns * (wide + gap), top + i / Columns * (high + gap));
            Look.Shade(inside, tileX, tileY, wide, high, 12f);
            var frame = Look.Box("Tile", inside, Color.white, tileX - 5f, tileY - 5f, wide + 10f, high + 10f, 14f);
            Ui.MakeClickable(frame, () =>
            {
                Mark(wallpaper);
                choose(wallpaper);
            }).transition = Selectable.Transition.None;
            _frames[wallpaper] = frame;
            var mask = Look.Box("Mask", frame.transform, Color.white, 5f, 5f, wide, high, 10f);
            mask.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Wallpapers.Draw(wallpaper, mask.transform, wide, high);
        }
        Mark(chosen);
    }

    public void Update() { }

    public void Close() => UnityEngine.Object.Destroy(_root);

    private void Mark(string chosen)
    {
        foreach (var (wallpaper, frame) in _frames) frame.color = wallpaper == chosen ? Look.Chosen : Look.Panel;
    }
}
