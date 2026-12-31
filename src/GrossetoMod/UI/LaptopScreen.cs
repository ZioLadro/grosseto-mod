using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>The laptop's full-screen desktop, with the games of the casino, the video poker, what the police know and the apps of the phone.</summary>
internal sealed class LaptopScreen
{
    private const float DesktopWidth = 1720f, DesktopHeight = 950f, IconSize = 150f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private GameObject? _root;
    private Transform? _desktop;
    private TextMeshProUGUI? _clock;
    private Sfx? _sfx;
    private CasinoPieces? _pieces;
    private ILaptopWindow? _window;
    private readonly PhoneApps _phone = new();
    private readonly List<(PhoneApps.App App, GameObject Dot, TextMeshProUGUI Count)> _notices = new();
    private readonly Func<string> _wallpaper;
    private readonly Action<string> _keepWallpaper;
    private GameObject? _background;
    private float _handsBackBy;
    private readonly Func<AttentionNews?> _attention;
    private bool _backRequested;

    /// <param name="attention">Null leaves its icon out.</param>
    /// <param name="keepWallpaper">Remembers the choice of the player.</param>
    public LaptopScreen(MelonLogger.Instance log, Localizer texts, Func<AttentionNews?> attention, Func<string> wallpaper, Action<string> keepWallpaper)
    {
        (_wallpaper, _keepWallpaper) = (wallpaper, keepWallpaper);
        _attention = attention;
        _log = log;
        _texts = texts;
        _control = new PlayerControl(() => _backRequested = true);
    }

    public void Open()
    {
        if (_root != null) return;
        if (GameApi.PlayerIncapacitated || !_control.TryTake())
        {
            _log.Msg("Laptop screen refused: player busy or another screen is open");
            return;
        }
        _backRequested = false;
        try
        {
            Build();
            _log.Msg($"Laptop screen opened, cash {GameApi.Cash:0}");
        }
        catch (Exception e)
        {
            _log.Error($"The laptop screen could not open: {e}");
            Close();
        }
    }

    public void Update()
    {
        if (_root == null) return;
        if (GameApi.PlayerIncapacitated)
        {
            Close();
            return;
        }
        if (_handsBackBy > 0f)
        {
            // After an app the phone needs a moment to give the mouse back.
            if (_control.TryTake()) _handsBackBy = 0f;
            else if (Time.unscaledTime > _handsBackBy)
            {
                Close();
                return;
            }
        }
        _control.KeepMouseFree();
        // Handled here and not in the exit callback: closing removes our listener, which
        // must not happen while the game is walking through its list of listeners.
        if (_backRequested)
        {
            _backRequested = false;
            Back();
            if (_root == null) return;
        }
        _clock!.text = PhoneApps.Time ?? GameApi.Clock;
        _window?.Update();
        foreach (var (app, dot, count) in _notices)
        {
            var news = app.Notices != null && app.Notices.activeSelf;
            dot.SetActive(news);
            if (news) count.text = app.Count?.text ?? "";
        }
    }

    public void Close()
    {
        CloseWindow();
        _handsBackBy = 0f;
        _notices.Clear();
        _sfx?.Dispose();
        _sfx = null;
        if (_root != null)
        {
            Object.Destroy(_root);
            _log.Msg("Laptop screen closed");
        }
        _root = null;
        _control.Release();
    }

    /// <summary>Esc: from a window to the desktop, from the desktop to the game.</summary>
    private void Back()
    {
        if (_window != null) CloseWindow();
        else Close();
    }

    private void Open(Func<ILaptopWindow> build)
    {
        if (_window != null || _desktop == null) return;
        try
        {
            _window = build();
        }
        catch (Exception e)
        {
            _log.Error($"A window of the laptop could not open: {e}");
            Close();
        }
    }

    private void CloseWindow()
    {
        if (_window is PhoneWindow) _handsBackBy = Time.unscaledTime + 1.5f;
        _window?.Close();
        _window = null;
    }

    private void OpenApp(PhoneApps.App app)
    {
        if (_window != null || _desktop == null || _handsBackBy > 0f) return;
        // The phone takes the player's hands by itself, and gives them back when it closes.
        _control.Release();
        try
        {
            if (_phone.Open(app))
            {
                _window = new PhoneWindow(_desktop, DesktopWidth, _phone, CloseWindow);
                return;
            }
            // An app that cannot be moved, from another mod: it stays on the phone, which is already open.
            var onPhone = PhoneApps.PhoneOpen;
            _log.Msg($"App {app.Name} stays on the phone (open: {onPhone})");
            if (onPhone)
            {
                Close();
                return;
            }
        }
        catch (Exception e)
        {
            _log.Error($"The app {app.Name} could not open: {e}");
            _phone.PutAway();
        }
        _handsBackBy = Time.unscaledTime + 1.5f;
    }

    private void AppIcon(PhoneApps.App app, int column, int row)
    {
        var icon = Tile("App", app.Name, Look.Dark, column, row, () => OpenApp(app));
        icon.gameObject.AddComponent<UnityEngine.UI.Mask>();
        var picture = Ui.Box("Picture", icon, Color.white, 0f, 0f, IconSize, IconSize);
        picture.sprite = app.Icon;
        picture.raycastTarget = false;
        var (x, y) = PlaceOf(column, row);
        var dot = Look.Box("Notices", _desktop!, Look.Hex(0xFF4949), x + IconSize - 30f, y - 16f, 46f, 46f, 23f, Look.Disc);
        dot.raycastTarget = false;
        _notices.Add((app, dot.gameObject, Look.Text(dot.transform, "", 26f, Color.white, 0f, 0f, 46f, 46f, font: Look.Bold)));
    }

    private void Paint(string wallpaper)
    {
        if (_background != null) Object.Destroy(_background);
        _background = Wallpapers.Draw(wallpaper, _desktop!, DesktopWidth, DesktopHeight);
    }

    private static (float X, float Y) PlaceOf(int column, int row) => (60f + column * 210f, 50f + row * 230f);

    /// <summary>Like the apps on the phone: a rounded tile with a soft shadow and the name under it.</summary>
    private Transform Tile(string name, string title, Color color, int column, int row, Action open)
    {
        var (x, y) = PlaceOf(column, row);
        Look.Shade(_desktop!, x, y, IconSize, IconSize, 16f);
        var icon = Look.Box(name, _desktop!, color, x, y, IconSize, IconSize, 30f);
        Ui.MakeClickable(icon, open);
        // Readable on any wallpaper.
        Look.Shade(_desktop!, x + 6f, y + 166f, IconSize - 12f, 22f, 18f, 0.45f);
        Look.Outline(Look.Text(_desktop!, title, 24f, Color.white, x - 30f, y + 160f, IconSize + 60f, 34f));
        return icon.transform;
    }

    private Transform Icon(string name, string textKey, Color color, int column, Func<ILaptopWindow> build) => Tile(name, _texts.Get(textKey), color, column, 0, () => Open(build));

    private void Cards(Transform icon, params int[] cards)
    {
        const float wide = 68f, high = 96f;
        for (var i = 0; i < cards.Length; i++)
        {
            var card = Ui.Box("Card", icon, Color.white, 0f, 0f, wide, high);
            card.sprite = cards[i] < 0 ? _pieces!.Back : _pieces!.Card(cards[i]);
            card.raycastTarget = false;
            var from = i - (cards.Length - 1) / 2f;
            card.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            card.rectTransform.anchoredPosition = new Vector2(75f + from * 72f / cards.Length, -75f - Math.Abs(from) * 5f);
            card.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -from * 24f / cards.Length);
        }
    }

    private void Build()
    {
        const float width = DesktopWidth, height = DesktopHeight, bar = 50f, x = 40f, y = 20f;
        _root = Ui.Canvas("GrossetoLaptopScreenUI");
        _sfx = new Sfx(_root, _log);
        _pieces = new CasinoPieces(_log);
        Look.Prepare();
        Ui.Fill("Backdrop", _root.transform, new Color(0f, 0f, 0f, 0.92f));
        Look.Shape(Ui.Centered("Bezel", _root.transform, Look.Hex(0x1C1E21), width + 60f, height + 60f), Look.Round, 26f);
        _desktop = Ui.Centered("Desktop", _root.transform, Look.Desk, width, height).transform;
        Paint(_wallpaper());

        // The cards on the icons, numbered as in the pack.
        var cloth = Look.Hex(0x2F7A48);
        Cards(Icon("PokerIcon", "desktop.poker", cloth, 0, () => new VideoPokerView(_desktop, x, y, _pieces, _texts, _sfx, CloseWindow)), 34, 38, 42, 46, 50);
        Cards(Icon("BlackjackIcon", "blackjack.title", Look.Red, 1, () => new BlackjackView(_desktop, x, y, _pieces, _texts, _sfx, CloseWindow)), 51, 39);
        Cards(Icon("BusIcon", "bus.title", Look.Blue, 2, () => new RideTheBusView(_desktop, x, y, _pieces, _texts, _sfx, CloseWindow)), 26, 15, -1);
        var slot = Icon("SlotIcon", "slot.title", Look.Hex(0xE0B400), 3, () => new SlotView(_desktop, x, y, _pieces, _texts, _sfx, CloseWindow));
        Look.Box("Reel", slot, Color.black, 29f, 15f, 92f, 120f, 10f).raycastTarget = false;
        Look.Picture("Symbol", slot, _pieces.Reel, SlotView.PartOf(Core.Casino.SlotSymbol.Seven), 35f, 19f, 80f, 112f);
        if (_attention() != null)
        {
            var police = Icon("PoliceIcon", "desktop.attention", Look.Hex(0x2F4F8F), 4, () => new AttentionView(_desktop, x, y, _texts, _attention, CloseWindow));
            var eye = Ui.Box("Eye", police, Color.white, 30f, 30f, 90f, 90f);
            eye.sprite = SuitSprites.Get(4);
            eye.raycastTarget = false;
        }

        var paper = Icon("WallpaperIcon", "desktop.wallpaper", Look.Hex(0x3E8E8A), _attention() != null ? 5 : 4, () => new WallpaperView(_desktop, x, y, _texts, _wallpaper(), chosen =>
        {
            _keepWallpaper(chosen);
            Paint(chosen);
        }, CloseWindow));
        // A small framed landscape.
        Look.Box("Frame", paper, Color.white, 25f, 37f, 100f, 76f, 10f).raycastTarget = false;
        Look.Box("Sky", paper, Look.Hex(0x8CC4E8), 32f, 44f, 86f, 62f, 6f).raycastTarget = false;
        Look.Box("Sun", paper, Look.Gold, 92f, 50f, 18f, 18f, 9f, Look.Disc).raycastTarget = false;
        Look.Box("Hill", paper, Look.Hex(0x2F7A48), 32f, 80f, 86f, 26f, 6f).raycastTarget = false;

        var apps = PhoneApps.All();
        for (var i = 0; i < apps.Count; i++) AppIcon(apps[i], i % 7, 1 + i / 7);

        var taskbar = Ui.Box("Taskbar", _desktop, Look.Bar, 0f, height - bar, width, bar);
        Look.Button(taskbar.transform, _texts.Get("desktop.shutdown"), 18f, Look.Stop, 8f, 7f, 150f, bar - 14f, Close, 8f);
        _clock = Look.Text(taskbar.transform, "", 22f, Color.white, width - 424f, 0f, 400f, bar, TextAlignmentOptions.Right);
    }
}
