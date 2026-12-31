using GrossetoMod.Game;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>An app of the phone in a window of the laptop: wide or upright, like the app.</summary>
internal sealed class PhoneWindow : ILaptopWindow
{
    private const float Top = 6f, MostHigh = 888f, MostWide = 1660f;

    private readonly Transform _desktop;
    private readonly float _wide;
    private readonly PhoneApps _phone;
    private readonly Action _onClose;
    private GameObject? _root;
    private RectTransform? _app;

    /// <param name="wide">Of the desktop.</param>
    public PhoneWindow(Transform desktop, float wide, PhoneApps phone, Action onClose)
    {
        (_desktop, _wide, _phone, _onClose) = (desktop, wide, phone, onClose);
        Update();
    }

    public void Update()
    {
        // Esc, the phone's own button or an answer in the app may have closed it; one app may also open another.
        var shown = PhoneApps.PhoneOpen ? _phone.Shown : null;
        if (shown == null) _onClose();
        else if (shown != _app) Show(shown);
    }

    public void Close()
    {
        // First the app goes home: it must not be destroyed with the window.
        _phone.PutAway();
        if (_root != null) UnityEngine.Object.Destroy(_root);
    }

    private void Show(RectTransform app)
    {
        _phone.GiveBack();
        if (_root != null) UnityEngine.Object.Destroy(_root);
        var size = app.rect.size;
        const float bar = CasinoWindow.TitleHeight;
        var scale = Math.Min((MostHigh - bar) / size.y, MostWide / size.x);
        var (wide, high) = (size.x * scale, size.y * scale);
        (_root, var inside) = CasinoWindow.Window(_desktop, (_wide - wide) / 2f, Top, PhoneApps.ShownName, PhoneApps.CloseApp, wide, high + bar);
        _phone.Take(app, inside, scale);
        _app = app;
    }
}
