using GrossetoMod.Core.Phone;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI.Phone;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>
/// The battery on the game's own phone: in the bar at the top of the home screen, next to the network, in the same font; and
/// the black screen of a phone that is off.
/// </summary>
internal sealed class PhoneFace
{
    private const float Wide = 50f, High = 26f, Edge = 4f;
    private static readonly Color Low = Look.Hex(0xFF4949), Full = Look.Hex(0x5BD32B);
    private static Sprite? _outline, _bolt, _notice;

    private readonly string _hint;
    private GameObject? _bar, _off;
    private TextMeshProUGUI? _percent;
    private Image? _level, _charging;
    private CanvasGroup? _icons;
    private (int, bool, bool)? _shown;

    /// <param name="hint">Under the empty battery.</param>
    public PhoneFace(string hint) => _hint = hint;

    /// <summary>White on a coloured tile, like the icons of the apps.</summary>
    public static Sprite Notice => _notice != null ? _notice : _notice = Draw(96, 96, (x, y) =>
    {
        var body = Math.Abs(x + 0.06f) < 0.58f && Math.Abs(y) < 0.32f;
        var hollow = Math.Abs(x + 0.06f) < 0.48f && Math.Abs(y) < 0.22f;
        var nub = x is > 0.52f and < 0.66f && Math.Abs(y) < 0.13f;
        var left = x is > -0.48f and < -0.28f && Math.Abs(y) < 0.16f;
        return body && !hollow || nub || left ? Color.white : Look.Hex(0xE0533D);
    });

    public void Show(Battery battery)
    {
        if (_bar == null && !Build()) return;
        var now = (battery.Percent, battery.Charging, battery.Dead);
        if (_shown == now) return;
        _shown = now;
        _percent!.text = battery.Percent + "%";
        _level!.color = battery.Charging ? Full : battery.Charge <= Battery.Warnings[0] ? Low : Color.white;
        _level.rectTransform.sizeDelta = new Vector2(Math.Max(2f, (Wide - 5f - 2f * Edge - 2f) * battery.Percent / 100f), High - 2f * Edge - 2f);
        _charging!.gameObject.SetActive(battery.Charging);
        _off!.SetActive(battery.Dead);
        _icons!.interactable = !battery.Dead;
    }

    public void Discard()
    {
        if (_bar != null) Object.Destroy(_bar);
        if (_off != null) Object.Destroy(_off);
        if (_icons != null) Object.Destroy(_icons);
        (_bar, _off, _icons, _shown) = (null, null, null, null);
    }

    private bool Build()
    {
        if (!PlayerSingleton<HomeScreen>.InstanceExists) return false;
        var home = PlayerSingleton<HomeScreen>.Instance;
        var network = home.timeText.transform.parent.Find("Data")?.GetComponent<TextMeshProUGUI>();
        var icons = home.transform.Find("AppIconsScrollView");
        if (network == null || icons == null) return false;
        Look.Prepare();
        _shown = null;

        // The network is written against the right end: everything goes before it.
        _bar = new GameObject("GrossetoBattery");
        var bar = _bar.AddComponent<RectTransform>();
        bar.SetParent(network.transform.parent, false);
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(1f, 0.5f);
        bar.anchoredPosition = new Vector2(-62f, 0f);
        bar.sizeDelta = new Vector2(170f, 40f);
        var outline = Piece(bar, Outline, Color.white, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(Wide, High));
        _level = Piece(outline.transform, null, Color.white, new Vector2(0f, 0.5f), new Vector2(Edge + 1f, 0f), Vector2.zero);
        _charging = Piece(outline.transform, Bolt, Color.white, new Vector2(0.5f, 0.5f), new Vector2(-2f, 0f), new Vector2(18f, 24f));
        _percent = Object.Instantiate(network.gameObject, bar).GetComponent<TextMeshProUGUI>();
        _percent.name = "Percent";
        var text = _percent.rectTransform;
        text.anchorMin = text.anchorMax = text.pivot = new Vector2(1f, 0.5f);
        text.anchoredPosition = new Vector2(-Wide - 8f, 0f);
        text.sizeDelta = new Vector2(110f, 40f);

        var off = Piece(home.transform, null, Color.black, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        (off.rectTransform.anchorMin, off.rectTransform.anchorMax) = (Vector2.zero, Vector2.one);
        off.raycastTarget = true;
        off.transform.SetAsLastSibling();
        var empty = Piece(off.transform, Outline, Look.Hex(0x6E6E6E), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(Wide, High) * 4.4f);
        Piece(empty.transform, null, Low, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(18f, (High - 2f * Edge - 2f) * 4.4f));
        var hint = Object.Instantiate(network.gameObject, off.transform).GetComponent<TextMeshProUGUI>();
        hint.name = "Hint";
        hint.text = _hint;
        hint.color = Look.Hex(0x8C8C8C);
        hint.alignment = TextAlignmentOptions.Top;
        hint.enableWordWrapping = true;
        var place = hint.rectTransform;
        place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
        place.anchoredPosition = new Vector2(0f, -110f);
        place.sizeDelta = new Vector2(480f, 160f);
        _off = off.gameObject;
        _icons = icons.gameObject.AddComponent<CanvasGroup>();
        return true;
    }

    private static Image Piece(Transform parent, Sprite? sprite, Color color, Vector2 anchor, Vector2 at, Vector2 size)
    {
        var made = new GameObject("Piece");
        var place = made.AddComponent<RectTransform>();
        place.SetParent(parent, false);
        place.anchorMin = place.anchorMax = place.pivot = anchor;
        (place.anchoredPosition, place.sizeDelta) = (at, size);
        var image = made.AddComponent<Image>();
        (image.sprite, image.color, image.raycastTarget) = (sprite, color, false);
        return image;
    }

    /// <summary>The body with its tip on the right.</summary>
    private static Sprite Outline => _outline != null ? _outline : _outline = Draw(200, 104, (x, y) =>
    {
        // In the units of the bar.
        float px = (x + 1f) / 2f * Wide, py = y * High / 2f;
        const float body = Wide - 5f;
        bool In(float inset, float corner)
        {
            float dx = Math.Abs(px - body / 2f) - (body / 2f - inset - corner), dy = Math.Abs(py) - (High / 2f - inset - corner);
            return Math.Max(dx, 0f) * Math.Max(dx, 0f) + Math.Max(dy, 0f) * Math.Max(dy, 0f) <= corner * corner && dx <= corner && dy <= corner;
        }
        return In(0f, 6f) && !In(3f, 3f) || px is > body + 1f and < Wide && Math.Abs(py) < 5f ? Color.white : new Color(1f, 1f, 1f, 0f);
    });

    private static Sprite Bolt => _bolt != null ? _bolt : _bolt = Draw(72, 96, (x, y) =>
    {
        // Two triangles, and a dark edge that parts it from the level behind.
        bool In(float grow) => Slab(x, y, grow) || Slab(-x, -y, grow);
        return In(0f) ? Color.white : In(0.16f) ? new Color(0.15f, 0.15f, 0.15f) : new Color(0f, 0f, 0f, 0f);
    });

    /// <summary>The upper half of the bolt.</summary>
    private static bool Slab(float x, float y, float grow)
    {
        (float X, float Y) a = (0.28f, 0.84f), b = (-0.62f, -0.1f), c = (0.12f, -0.1f);
        float Side((float X, float Y) p, (float X, float Y) q) => ((q.X - p.X) * (y - p.Y) - (q.Y - p.Y) * (x - p.X)) / (float)Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y));
        return Side(a, b) > -grow && Side(b, c) > -grow && Side(c, a) > -grow;
    }

    /// <param name="paint">From -1 to 1, y upwards.</param>
    private static Sprite Draw(int wide, int high, Func<float, float, Color> paint)
    {
        const int finer = 3;
        var pixels = new Il2CppStructArray<Color>(wide * high);
        for (var py = 0; py < high; py++)
        for (var px = 0; px < wide; px++)
        {
            var (sum, alpha) = (Vector3.zero, 0f);
            for (var i = 0; i < finer * finer; i++)
            {
                var c = paint((px + (i % finer + 0.5f) / finer) / wide * 2f - 1f, (py + (i / finer + 0.5f) / finer) / high * 2f - 1f);
                sum += new Vector3(c.r, c.g, c.b) * c.a;
                alpha += c.a;
            }
            pixels[py * wide + px] = alpha <= 0f ? new Color(1f, 1f, 1f, 0f) : new Color(sum.x / alpha, sum.y / alpha, sum.z / alpha, alpha / (finer * finer));
        }
        var film = new Texture2D(wide, high, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        film.SetPixels(pixels);
        film.Apply();
        var sprite = Sprite.Create(film, new Rect(0f, 0f, wide, high), new Vector2(0.5f, 0.5f));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
