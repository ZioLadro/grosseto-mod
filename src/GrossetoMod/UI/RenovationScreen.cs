using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.CharacterCustomization;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>
/// The catalogue of a place: the barber's screen of the game, with rooms instead of haircuts. Its pieces are copied while
/// the game runs. Whatever is chosen is seen at once in the room; without paying, the room goes back to what it was.
/// </summary>
internal sealed class RenovationScreen
{
    private sealed record Row(Finish Finish, GameObject Holder, TextMeshProUGUI Price, Button Buy, GameObject Owned);

    private const float ViewSeconds = 0.25f, Down = 12f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private readonly List<Row> _rows = new();
    private GameObject? _root, _menu, _list, _preview;
    private Button? _row;
    private Transform? _content;
    private TextMeshProUGUI? _title;
    private bool _back;
    private (Room Room, Covering Kind)? _shown;
    private Finish? _tried;
    private Slider? _turning;
    private Frame _view;

    private Func<Room, Frame> _from = null!;
    private Func<Room, Covering, Finish> _now = null!;
    private Func<Room, Finish, int> _price = null!;
    private Action<Room, Finish> _show = null!, _buy = null!;

    public RenovationScreen(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
        _control = new PlayerControl(() => _back = true);
    }

    public bool IsOpen => _root != null;

    /// <param name="from">From where a room is seen.</param>
    /// <param name="now">What a room has.</param>
    /// <param name="show">Shows it to this player only.</param>
    /// <param name="buy">Asks for it. Whatever happens, <see cref="Refresh"/> follows.</param>
    public void Open(string title, IReadOnlyList<Room> rooms, Func<Room, Frame> from, Func<Room, Covering, Finish> now, Func<Room, Finish, int> price, Action<Room, Finish> show, Action<Room, Finish> buy)
    {
        if (_root != null || GameApi.PlayerIncapacitated) return;
        var model = Object.FindObjectOfType<BarbershopUI>(true);
        if (model == null)
        {
            _log.Warning("Renovation: the game has no barber's screen to copy");
            return;
        }
        if (!_control.TryTake()) return;
        _from = from;
        (_now, _price, _show, _buy, _back) = (now, price, show, buy, false);
        try
        {
            Build(model, title, rooms);
        }
        catch (Exception e)
        {
            _log.Error($"The catalogue could not open: {e}");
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
        if (!_back) return;
        _back = false;
        if (_shown == null) Close();
        else Leave();
    }

    /// <summary>The account or the rooms have changed.</summary>
    public void Refresh()
    {
        if (_root == null || _shown is not { } shown) return;
        var now = _now(shown.Room, shown.Kind);
        foreach (var row in _rows)
        {
            var (owned, price) = (row.Finish == now, _price(shown.Room, row.Finish));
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
        _show(shown.Room, _tried ?? now);
        _preview!.SetActive(_tried != null);
    }

    public void Close()
    {
        if (_shown != null) Leave();
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _rows.Clear();
        if (PlayerSingleton<PlayerCamera>.InstanceExists)
        {
            var camera = PlayerSingleton<PlayerCamera>.Instance;
            camera.StopTransformOverride(ViewSeconds);
            camera.StopFOVOverride(ViewSeconds);
        }
        _control.Release();
    }

    private void Build(BarbershopUI model, string title, IReadOnlyList<Room> rooms)
    {
        _root = Ui.Canvas("GrossetoRenovationUI");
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
        // The names of the rooms are longer than those of the haircuts: they stay clear of the button.
        _title.rectTransform.offsetMin = new Vector2(88f, 0f);
        _title.rectTransform.offsetMax = new Vector2(-8f, 0f);
        (_title.enableAutoSizing, _title.fontSizeMin, _title.fontSizeMax) = (true, 12f, _title.fontSize);

        foreach (var piece in new[] { panel, slider, _preview.transform }) piece.SetParent(_root.transform, false);
        Silence(_root);

        menuTitle.text = title;
        Say(done, "room.done");
        Say(back, "room.back");
        Say(_row.transform.Find("Buy"), "room.buy");
        Say(_row.transform.Find("Owned"), "room.owned");
        Say(_preview.transform, "room.preview");
        OnClick(done, () => _back = true);
        OnClick(back, () => _back = true);
        foreach (var room in rooms)
        foreach (var kind in Enum.GetValues<Covering>())
        {
            var entry = Object.Instantiate(button, buttons);
            entry.GetComponentInChildren<TextMeshProUGUI>(true).text = NameOf(room, kind);
            var (chosen, part) = (room, kind);
            OnClick(entry.GetComponent<Button>(), () => Enter(chosen, part));
        }
        _turning = turning;
        turning.onValueChanged = new Slider.SliderEvent();
        (turning.minValue, turning.maxValue) = (0f, 1f);
        turning.value = 0.5f;
        turning.onValueChanged.AddListener((UnityAction<float>)(_ => Look(0f)));
        PlayerSingleton<PlayerCamera>.Instance.OverrideFOV(70f, ViewSeconds);
        GoTo(rooms[0]);
        _preview.SetActive(false);
        _list.SetActive(false);
        _menu.SetActive(true);
        panel.gameObject.SetActive(true);
        slider.gameObject.SetActive(true);
    }

    private void Say(Component holder, string text) => holder.GetComponentInChildren<TextMeshProUGUI>(true).text = _texts.Get(text);

    /// <summary>To the room that is being changed.</summary>
    private void GoTo(Room room)
    {
        var view = _from(room);
        if (view == _view && _turning!.value != 0.5f) return;
        _view = view;
        _turning!.SetValueWithoutNotify(0.5f);
        Look(ViewSeconds);
    }

    /// <summary>The slider turns around, all the way.</summary>
    private void Look(float seconds) => PlayerSingleton<PlayerCamera>.Instance.OverrideTransform(TownWorld.ToWorld(_view.Origin),
        Quaternion.LookRotation(new Vector3(_view.Out.X, 0f, _view.Out.Z), Vector3.up) * Quaternion.Euler(Down, (_turning!.value - 0.5f) * 360f, 0f), seconds);

    private string NameOf(Room room, Covering kind) => _texts.Get("room." + kind, _texts.Get("room." + room.Key));

    private void Enter(Room room, Covering kind)
    {
        if (_root == null) return;
        _shown = (room, kind);
        _tried = null;
        GoTo(room);
        _title!.text = NameOf(room, kind);
        // The list disappears at the end of the frame: the old rows must not take part in the layout.
        foreach (var row in _rows) Object.DestroyImmediate(row.Holder);
        _rows.Clear();
        foreach (var finish in Rooms.For(room, kind).OrderBy(f => f.Price))
        {
            var holder = Object.Instantiate(_row!.gameObject, _content);
            Transform Part(string name) => holder.transform.Find(name) ?? throw new InvalidOperationException("the row has no " + name);
            Part("Name").GetComponent<TextMeshProUGUI>().text = _texts.Get("finish." + finish.Kind + "." + finish.Id);
            var row = new Row(finish, holder, Part("Price").GetComponent<TextMeshProUGUI>(), Part("Buy").GetComponent<Button>(), Part("Owned").gameObject);
            var wanted = finish;
            OnClick(holder.GetComponent<Button>(), () => Try(wanted));
            OnClick(row.Buy, () =>
            {
                Try(wanted);
                _buy(room, wanted);
            });
            holder.SetActive(true);
            _rows.Add(row);
        }
        _menu!.SetActive(false);
        _list!.SetActive(true);
        Refresh();
    }

    private void Try(Finish finish)
    {
        _tried = finish;
        Refresh();
    }

    /// <summary>Back to the menu. What was only tried goes away.</summary>
    private void Leave()
    {
        if (_shown is { } shown) _show(shown.Room, _now(shown.Room, shown.Kind));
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
