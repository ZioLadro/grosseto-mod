using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>The exchange at the door.</summary>
internal sealed class DoorSaleScreen
{
    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private GameObject? _root;
    private Sfx? _sfx;
    private bool _closeRequested;
    private Action? _deliver;
    private Action<string>? _show;
    private float _askedAt;
    private bool _asking;

    public bool IsOpen => _root != null;

    public DoorSaleScreen(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
        _control = new PlayerControl(() => _closeRequested = true);
    }

    /// <param name="ask">Asks the host for the deal. The answer comes through <see cref="Answer"/>.</param>
    /// <param name="onSold">Called once the goods are gone and the money is in, with the lowest quality given.</param>
    /// <param name="onGivenUp">The host agreed, but the goods were no longer there.</param>
    public void Open(string clientName, DoorVisit visit, Action ask, Action<int> onSold, Action onGivenUp, Action onSentAway)
    {
        if (_root != null || GameApi.PlayerIncapacitated || !_control.TryTake()) return;
        _closeRequested = false;
        try
        {
            Build(clientName, visit, ask, onSold, onGivenUp, onSentAway);
        }
        catch (Exception e)
        {
            _log.Error($"The sale screen could not open: {e}");
            Close();
        }
    }

    /// <param name="visitorWaiting">False when the client has given up in the meantime.</param>
    public void Update(bool visitorWaiting)
    {
        if (_asking && Time.unscaledTime - _askedAt > SaleDesk.AnswerSeconds)
        {
            _asking = false;
            _show?.Invoke("sale.silent");
        }
        if (_root != null && (_closeRequested || !visitorWaiting || GameApi.PlayerIncapacitated)) Close();
    }

    /// <summary>The host's answer. False if nobody is waiting for it any more: nothing has changed hands.</summary>
    public bool Answer(bool granted)
    {
        if (_root == null || !_asking) return false;
        _asking = false;
        if (granted) _deliver?.Invoke();
        else _show?.Invoke("sale.taken");
        return true;
    }

    public void Close()
    {
        _asking = false;
        _deliver = null;
        _show = null;
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _sfx?.Dispose();
        _sfx = null;
        _control.Release();
    }

    private void Build(string clientName, DoorVisit visit, Action ask, Action<int> onSold, Action onGivenUp, Action onSentAway)
    {
        const float width = 900f, height = 470f;
        var pale = new Color(0.88f, 0.9f, 0.94f);
        var stock = new ProductStock(visit.ProductId);
        var plan = stock.Plan(visit.Quantity, visit.MinQuality);

        _root = Ui.Canvas("GrossetoDoorSaleUI");
        _sfx = new Sfx(_root, _log);
        Ui.Fill("Backdrop", _root.transform, new Color(0f, 0f, 0f, 0.55f));
        var window = Ui.Centered("Window", _root.transform, new Color(0.1f, 0.12f, 0.16f), width, height).transform;
        Ui.Label(window, _texts.Get("sale.title", clientName), 34, Color.white, 0f, 20f, width, 50f, style: FontStyle.Bold);
        Ui.Label(window, _texts.Get("sale.order", visit.Quantity, visit.ProductName), 26, pale, 0f, 95f, width, 36f);
        Ui.Label(window, _texts.Get("sale.quality", _texts.Get("quality." + visit.MinQuality)), 26, pale, 0f, 137f, width, 36f);
        Ui.Label(window, _texts.Get("sale.price", visit.Price), 32, new Color(0.45f, 0.85f, 0.5f), 0f, 185f, width, 44f, style: FontStyle.Bold);
        var message = Ui.Label(window, plan == null ? _texts.Get("sale.missing") : _texts.Get("sale.ready", stock.Describe(plan)),
            22, plan == null ? new Color(1f, 0.6f, 0.45f) : pale, 0f, 250f, width, 40f);

        _show = key => message.text = _texts.Get(key);
        _deliver = () =>
        {
            if (plan == null || !stock.TryTake(plan, out var quality))
            {
                message.text = _texts.Get("sale.busy");
                onGivenUp();
                return;
            }
            GameApi.GiveCash(visit.Price);
            _log.Msg($"Sold {visit.Quantity} x {visit.ProductId} to {visit.ClientId} for ${visit.Price}");
            Close();
            onSold(quality);
        };
        const float y = 350f, buttonWidth = 260f, buttonHeight = 70f;
        if (plan != null)
            Ui.Button(window, _texts.Get("sale.give"), 24, new Color(0.13f, 0.5f, 0.28f), 40f, y, buttonWidth, buttonHeight, () =>
            {
                if (_root == null || _asking) return;
                _asking = true;
                _askedAt = Time.unscaledTime;
                message.text = _texts.Get("sale.asking");
                ask();
            });
        Ui.Button(window, _texts.Get("sale.refuse"), 24, new Color(0.5f, 0.16f, 0.17f), 320f, y, buttonWidth, buttonHeight, () =>
        {
            if (_root == null || _asking) return;
            Close();
            onSentAway();
        });
        Ui.Button(window, _texts.Get("sale.close"), 24, new Color(0.2f, 0.24f, 0.32f), 600f, y, buttonWidth, buttonHeight, () => _closeRequested = true);
    }
}
