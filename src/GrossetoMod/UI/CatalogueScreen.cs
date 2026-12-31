using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.CharacterCustomization;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CanvasScaler = UnityEngine.UI.CanvasScaler;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>
/// The barber's screen of the game with other things to choose from: a menu, a list for each entry of it, a slider that turns
/// the view. Its pieces are copied while the game runs. Whatever is chosen is seen at once; without paying it goes away again.
/// </summary>
internal abstract class CatalogueScreen
{
    private sealed record Row(int Offer, GameObject Holder, TextMeshProUGUI Price, Button Buy, GameObject Owned);

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private readonly List<Row> _rows = new();
    private GameObject? _root, _menu, _list, _preview;
    private Button? _row;
    private Transform? _content;
    private TextMeshProUGUI? _title;
    private Slider? _turning;
    private bool _back;
    private int? _shown, _tried;
    private (float At, Action What)? _next;

    protected CatalogueScreen(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
        _control = new PlayerControl(() => _back = true);
    }

    public bool IsOpen => _root != null || _next != null;

    /// <summary>Seconds of darkness on the way in and out, for a view that is far away. Zero for none.</summary>
    protected virtual float Darkness => 0f;

    protected abstract string Title { get; }

    /// <summary>The menu.</summary>
    protected abstract IReadOnlyList<string> Entries { get; }

    /// <summary>Names of what one can choose, in the order of the list.</summary>
    protected abstract IReadOnlyList<string> Offers(int entry);

    /// <summary>What one has already, if it is in the list.</summary>
    protected abstract int? Owned(int entry);

    protected abstract int PriceOf(int entry, int offer);

    /// <param name="offer">Null for what is there now.</param>
    protected abstract void Show(int entry, int? offer);

    /// <summary>Whatever happens, <see cref="Refresh"/> follows.</summary>
    protected abstract void Buy(int entry, int offer);

    /// <summary>The camera goes where the things to choose are seen.</summary>
    protected abstract void Begin(BarbershopUI model);

    /// <summary>Of the slider, from 0 to 1.</summary>
    protected abstract float Straight { get; }

    protected abstract void Turned(float value);

    /// <summary>Another entry of the menu.</summary>
    protected virtual void Entered(int entry) { }

    protected virtual void EachFrame() { }

    /// <summary>Everything back to how it was before <see cref="Begin"/>.</summary>
    protected abstract void End();

    protected string Text(string id, params object[] values) => _texts.Get(id, values);

    protected void Face(float value) => _turning?.SetValueWithoutNotify(value);

    /// <summary>False if now is not the moment: another screen is open.</summary>
    protected bool Open()
    {
        if (IsOpen || GameApi.PlayerIncapacitated || !_control.TryTake()) return false;
        var model = Object.FindObjectOfType<BarbershopUI>(true);
        if (model == null)
        {
            _log.Warning($"{Title}: the game has no barber's screen to copy");
            _control.Release();
            return true;
        }
        _back = false;
        Dark(true);
        Later(() =>
        {
            Build(model);
            Dark(false);
        });
        return true;
    }

    public void Update()
    {
        if (!IsOpen) return;
        if (GameApi.PlayerIncapacitated)
        {
            CloseNow();
            return;
        }
        if (_next is { } next)
        {
            if (Time.unscaledTime < next.At) return;
            _next = null;
            Try(next.What);
            return;
        }
        EachFrame();
        if (!_back) return;
        _back = false;
        if (_shown == null) Close();
        else Leave();
    }

    /// <summary>The account or what one has has changed.</summary>
    public void Refresh()
    {
        if (_root == null || _shown is not { } entry) return;
        var now = Owned(entry);
        foreach (var row in _rows)
        {
            var (owned, price) = (row.Offer == now, PriceOf(entry, row.Offer));
            var can = GameApi.BankBalance >= price;
            row.Owned.SetActive(owned);
            row.Buy.gameObject.SetActive(!owned);
            row.Buy.interactable = can;
            row.Price.gameObject.SetActive(!owned);
            row.Price.text = "$" + price.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            // The colours of the game.
            row.Price.color = can ? new Color(0.298f, 0.749f, 1f) : new Color(0.784f, 0.294f, 0.275f);
        }
        if (_tried == now) _tried = null;
        Show(entry, _tried);
        _preview!.SetActive(_tried != null);
    }

    public void Close()
    {
        if (_root == null || Darkness <= 0f)
        {
            CloseNow();
            return;
        }
        Dark(true);
        Later(CloseNow);
    }

    /// <summary>Without the dark: the save is closing, or somebody else needs the player.</summary>
    public void CloseNow()
    {
        if (!IsOpen) return;
        _next = null;
        if (_shown != null) Leave();
        if (_root != null)
        {
            Object.Destroy(_root);
            End();
        }
        _root = null;
        _rows.Clear();
        Dark(false);
        _control.Release();
    }

    private void Later(Action what)
    {
        if (Darkness > 0f) _next = (Time.unscaledTime + Darkness + 0.1f, what);
        else Try(what);
    }

    private void Try(Action what)
    {
        try
        {
            what();
        }
        catch (Exception e)
        {
            _log.Error($"{Title}: the catalogue could not open: {e}");
            CloseNow();
        }
    }

    private void Dark(bool dark)
    {
        if (Darkness <= 0f || !Singleton<BlackOverlay>.InstanceExists) return;
        if (dark) Singleton<BlackOverlay>.Instance.Open(Darkness);
        else Singleton<BlackOverlay>.Instance.Close(Darkness);
    }

    private void Build(BarbershopUI model)
    {
        _root = Ui.Canvas("GrossetoCatalogueUI");
        CopyScale(model.GetComponent<CanvasScaler>(), _root.GetComponent<CanvasScaler>());
        // What is copied sleeps until the game's own logic is out of it.
        var nursery = new GameObject("Nursery");
        nursery.SetActive(false);
        nursery.transform.SetParent(_root.transform, false);
        var copy = Object.Instantiate(model.gameObject, nursery.transform).GetComponent<BarbershopUI>();
        Transform panel = copy.MainContainer, slider = copy.RigRotationSlider.transform, buttons = copy.ButtonContainer;
        var (menuTitle, done, turning) = (copy.TitleText, copy.ExitButton, copy.RigRotationSlider);
        _menu = copy.MenuContainer.gameObject;
        _preview = copy.PreviewIndicator.gameObject;
        var categories = copy.GetComponentsInChildren<CharacterCustomizationCategory>(true).ToList();
        var category = categories.First(c => c.GetComponentsInChildren<CharacterCustomizationOption>(true).Length > 0);
        var (listTitle, back) = (category.TitleText, category.BackButton);
        _list = category.gameObject;
        foreach (var other in categories)
            if (other != category) Object.DestroyImmediate(other.gameObject);
        var options = category.GetComponentsInChildren<CharacterCustomizationOption>(true).ToList();
        _content = options[0].transform.parent;
        _row = options[0].MainButton;
        for (var i = 1; i < options.Count; i++) Object.DestroyImmediate(options[i].gameObject);
        for (var i = buttons.childCount - 1; i >= 0; i--) Object.DestroyImmediate(buttons.GetChild(i).gameObject);
        var button = Object.Instantiate(copy.CategoryButtonPrefab.gameObject, nursery.transform);
        _row.transform.SetParent(nursery.transform, false);
        _title = listTitle;
        // Our names can be longer than those of the haircuts: they stay clear of the button.
        _title.rectTransform.offsetMin = new Vector2(88f, 0f);
        _title.rectTransform.offsetMax = new Vector2(-8f, 0f);
        (_title.enableAutoSizing, _title.fontSizeMin, _title.fontSizeMax) = (true, 12f, _title.fontSize);

        foreach (var piece in new[] { panel, slider, _preview.transform }) piece.SetParent(_root.transform, false);
        Silence(_root);

        menuTitle.text = Title;
        Say(done, "room.done");
        Say(back, "room.back");
        Say(_row.transform.Find("Buy"), "room.buy");
        Say(_row.transform.Find("Owned"), "room.owned");
        Say(_preview.transform, "room.preview");
        OnClick(done, () => _back = true);
        OnClick(back, () => _back = true);
        var entries = Entries;
        for (var i = 0; i < entries.Count; i++)
        {
            var (entry, chosen) = (Object.Instantiate(button, buttons), i);
            entry.GetComponentInChildren<TextMeshProUGUI>(true).text = entries[i];
            OnClick(entry.GetComponent<Button>(), () => Enter(chosen));
        }
        _turning = turning;
        turning.onValueChanged = new Slider.SliderEvent();
        (turning.minValue, turning.maxValue) = (0f, 1f);
        turning.value = Straight;
        turning.onValueChanged.AddListener((UnityAction<float>)Turned);
        Begin(model);
        _preview.SetActive(false);
        _list.SetActive(false);
        _menu.SetActive(true);
        panel.gameObject.SetActive(true);
        slider.gameObject.SetActive(true);
    }

    private void Say(Component holder, string text) => holder.GetComponentInChildren<TextMeshProUGUI>(true).text = _texts.Get(text);

    private void Enter(int entry)
    {
        if (_root == null) return;
        _shown = entry;
        _tried = null;
        Entered(entry);
        _title!.text = Entries[entry];
        // The list disappears at the end of the frame: the old rows must not take part in the layout.
        foreach (var row in _rows) Object.DestroyImmediate(row.Holder);
        _rows.Clear();
        var offers = Offers(entry);
        for (var i = 0; i < offers.Count; i++)
        {
            var (holder, wanted) = (Object.Instantiate(_row!.gameObject, _content), i);
            Transform Part(string name) => holder.transform.Find(name) ?? throw new InvalidOperationException("the row has no " + name);
            Part("Name").GetComponent<TextMeshProUGUI>().text = offers[i];
            var row = new Row(i, holder, Part("Price").GetComponent<TextMeshProUGUI>(), Part("Buy").GetComponent<Button>(), Part("Owned").gameObject);
            OnClick(holder.GetComponent<Button>(), () => Choose(wanted));
            OnClick(row.Buy, () =>
            {
                Choose(wanted);
                Buy(entry, wanted);
            });
            holder.SetActive(true);
            _rows.Add(row);
        }
        _menu!.SetActive(false);
        _list!.SetActive(true);
        Refresh();
    }

    private void Choose(int offer)
    {
        _tried = offer;
        Refresh();
    }

    /// <summary>Back to the menu. What was only tried goes away.</summary>
    private void Leave()
    {
        if (_shown is { } shown) Show(shown, null);
        _shown = null;
        _tried = null;
        if (_root == null) return;
        _preview?.SetActive(false);
        _list?.SetActive(false);
        _menu?.SetActive(true);
    }

    private static void OnClick(Button button, Action action)
    {
        button.onClick = new Button.ButtonClickedEvent();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener((UnityAction)(() =>
        {
            // A button that stays selected would also react to the space bar.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            action();
        }));
    }

    private static void CopyScale(CanvasScaler from, CanvasScaler to)
    {
        to.uiScaleMode = from.uiScaleMode;
        to.scaleFactor = from.scaleFactor;
        to.referenceResolution = from.referenceResolution;
        to.screenMatchMode = from.screenMatchMode;
        to.matchWidthOrHeight = from.matchWidthOrHeight;
    }

    /// <summary>Only what draws and what is pressed stays.</summary>
    private static void Silence(GameObject root)
    {
        // Some need others: a second round takes those that had to wait.
        for (var round = 0; round < 3; round++)
            foreach (var part in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (part != null && part.GetIl2CppType() is var type && !(type.Namespace ?? "").StartsWith("UnityEngine.UI") && !(type.Namespace ?? "").StartsWith("TMPro")) Object.DestroyImmediate(part);
    }
}
