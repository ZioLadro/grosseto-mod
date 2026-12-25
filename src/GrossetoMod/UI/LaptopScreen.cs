using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>The laptop's full-screen desktop, with one icon: the video poker.</summary>
internal sealed class LaptopScreen
{
    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private GameObject? _root;
    private Transform? _desktop;
    private Text? _clock;
    private Sfx? _sfx;
    private VideoPokerView? _poker;
    private bool _backRequested;

    public LaptopScreen(MelonLogger.Instance log, Localizer texts)
    {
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
        // Handled here and not in the exit callback: closing removes our listener, which
        // must not happen while the game is walking through its list of listeners.
        if (_backRequested)
        {
            _backRequested = false;
            Back();
            if (_root == null) return;
        }
        _clock!.text = GameApi.Clock;
        _poker?.Update();
    }

    public void Close()
    {
        ClosePoker();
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

    /// <summary>Esc: from the poker to the desktop, from the desktop to the game.</summary>
    private void Back()
    {
        if (_poker != null) ClosePoker();
        else Close();
    }

    private void OpenPoker()
    {
        if (_poker != null || _desktop == null) return;
        _poker = new VideoPokerView(_desktop, 40f, 20f, _texts, _sfx!, ClosePoker);
    }

    private void ClosePoker()
    {
        _poker?.Close();
        _poker = null;
    }

    private void Build()
    {
        const float width = 1720f, height = 950f, bar = 50f;
        _root = Ui.Canvas("GrossetoLaptopScreenUI");
        _sfx = new Sfx(_root, _log);
        Ui.Fill("Backdrop", _root.transform, new Color(0f, 0f, 0f, 0.92f));
        Ui.Centered("Bezel", _root.transform, new Color(0.1f, 0.1f, 0.12f), width + 50f, height + 50f);
        _desktop = Ui.Centered("Desktop", _root.transform, new Color(0.13f, 0.36f, 0.35f), width, height).transform;

        var icon = Ui.Box("PokerIcon", _desktop, new Color(0.97f, 0.96f, 0.92f), 60f, 50f, 84f, 104f);
        Ui.MakeClickable(icon, OpenPoker);
        var suit = Ui.Box("Suit", icon.transform, new Color(0.78f, 0.1f, 0.12f), 14f, 24f, 56f, 56f);
        suit.sprite = SuitSprites.Get(2);
        suit.raycastTarget = false;
        Ui.Label(_desktop, _texts.Get("desktop.poker"), 22, Color.white, 22f, 160f, 160f, 30f);

        var taskbar = Ui.Box("Taskbar", _desktop, new Color(0.07f, 0.09f, 0.12f), 0f, height - bar, width, bar);
        Ui.Button(taskbar.transform, _texts.Get("desktop.shutdown"), 20, new Color(0.5f, 0.16f, 0.17f), 0f, 0f, 150f, bar, Close);
        _clock = Ui.Label(taskbar.transform, "", 20, Color.white, width - 180f, 0f, 160f, bar, TextAnchor.MiddleRight);
    }
}
