using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.Map;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>
/// Grosseto in the phone's map: a second sheet laid over the game's own, so zoom and dragging work as usual and the
/// game's markers are never touched. It opens by itself for who is in town; a button swaps the two.
/// </summary>
internal sealed class PhoneMap
{
    /// <summary>The game's marker of a player, a little larger: the streets are crowded.</summary>
    private const float MarkerScale = 1.3f;
    private static bool _opened, _pointed;

    /// <summary>Somebody of the town was looked for from the contacts: the game would look for them on the map of Hyland Point.</summary>
    internal static Vector3? Wanted { get; set; }

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Func<IEnumerable<(POI? Marker, Vector3 At)>> _estates;
    private readonly Func<string, bool> _shopOpen;
    private readonly Func<bool> _stationOpen;
    private readonly Func<IEnumerable<ClientNpc>> _potential;
    private readonly List<(Player player, RectTransform marker)> _players = new();
    private readonly List<(ClientNpc Npc, RectTransform Marker)> _strangers = new();
    private Task<TownChart>? _drawing;
    private RectTransform? _dealer;
    private MapApp? _app;
    private GameObject? _sheet, _button, _gang, _station;
    private readonly Dictionary<string, GameObject> _shops = new();
    private readonly List<GameObject> _homes = new(), _drops = new();
    private Text? _buttonText;
    private CanvasGroup? _smallNames;
    private Texture2D? _picture;
    private Sprite? _sprite;
    private bool _town, _held, _failed;

    /// <param name="estates">The places for sale: the game's marker, to copy the icon from, and where they are.</param>
    /// <param name="potential">Whom the game would mark as potential customers.</param>
    public PhoneMap(MelonLogger.Instance log, Localizer texts, Func<IEnumerable<(POI?, Vector3)>> estates, Func<string, bool> shopOpen, Func<bool> stationOpen, Func<IEnumerable<ClientNpc>> potential)
    {
        _potential = potential;
        _log = log;
        _texts = texts;
        _estates = estates;
        _shopOpen = shopOpen;
        _stationOpen = stationOpen;
    }

    /// <summary>Draws the plan in the background. Touches nothing of the game.</summary>
    public void Prepare(string layout)
    {
        _opened = _pointed = _failed = false;
        _drawing ??= Task.Run(() => TownChart.Draw(layout));
    }

    /// <summary>A failure here must not take the town away: the phone keeps the game's own map.</summary>
    public void Update()
    {
        if (_failed) return;
        try { Show(); }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The map of Grosseto on the phone is switched off: {e}");
            Discard();
        }
    }

    private void Show()
    {
        var app = PlayerSingleton<MapApp>.Instance;
        if (app == null || !app.isOpen)
        {
            _opened = false;
            return;
        }
        // The phone can be put away and taken out again with the map still open, somewhere else.
        var held = PlayerSingleton<Phone>.Instance.IsOpen;
        var takenOut = held && !_held;
        _held = held;
        if (!held) return;
        if (_sheet == null)
        {
            // Opened in the first second of the game: the plan comes as soon as it is ready.
            if (_drawing is not { IsCompleted: true }) return;
            Build(app, _drawing.GetAwaiter().GetResult());
        }
        if (_opened)
        {
            _opened = false;
            if (Wanted is { } wanted)
            {
                Turn(true, false);
                app.FocusPosition(OnSheet(wanted));
            }
            // Whoever asked for a place of Hyland Point must see it, wherever they are.
            else Turn(!_pointed && TownWorld.IsInside(GameApi.PlayerPosition), !_pointed);
            Wanted = null;
        }
        else if (takenOut)
        {
            var here = TownWorld.IsInside(GameApi.PlayerPosition);
            if (here || _town) Turn(here, true);
        }
        if (!_town) return;
        // Markers that the game adds later go under the sheet too.
        _sheet!.transform.SetAsLastSibling();
        if (app.LabelGroup != null) _smallNames!.alpha = app.LabelGroup.alpha;
        Follow();
    }

    public void Discard()
    {
        if (_sheet != null) Object.Destroy(_sheet);
        if (_button != null) Object.Destroy(_button);
        if (_gang != null) Object.Destroy(_gang);
        if (_sprite != null) Object.Destroy(_sprite);
        if (_picture != null) Object.Destroy(_picture);
        _sheet = _button = _gang = _station = null;
        _shops.Clear();
        _homes.Clear();
        _drops.Clear();
        _strangers.Clear();
        _dealer = null;
        _sprite = null;
        _picture = null;
        _app = null;
        _players.Clear();
        _drawing = null;
        _town = false;
    }

    private void Turn(bool town, bool focus)
    {
        _town = town;
        _sheet!.SetActive(town);
        _buttonText!.text = town ? "Hyland Point" : "Grosseto";
        if (town)
        {
            ShowDrops();
            ShowStrangers();
            ShowHomes();
        }
        var gang = town ? Modules.GangModule.Influence : null;
        _gang!.SetActive(gang != null);
        if (gang != null) _gang.GetComponent<TextMeshProUGUI>().text = _texts.Get("gang.influence", gang);
        foreach (var (shop, mark) in _shops) mark.SetActive(_shopOpen(shop));
        _station!.SetActive(_stationOpen());
        if (!focus) return;
        var player = GameApi.PlayerPosition;
        var here = TownWorld.IsInside(player);
        if (town) _app!.FocusPosition(OnSheet(here ? player : TownWorld.ToWorld(PiazzaDante.Arrival)));
        else _app!.FocusPosition(Singleton<MapPositionUtility>.Instance.GetMapPosition(here ? TownTravel.HylandStop : player));
    }

    private void Build(MapApp app, TownChart chart)
    {
        _app = app;
        var background = app.BackgroundImage.transform;
        var colors = new Color32[chart.Pixels.Length];
        for (var i = 0; i < colors.Length; i++) colors[i] = new Color32((byte)(chart.Pixels[i] >> 16), (byte)(chart.Pixels[i] >> 8), (byte)chart.Pixels[i], 255);
        _picture = new Texture2D(TownChart.Size, TownChart.Size, TextureFormat.RGBA32, true) { name = "GrossetoMap", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        _picture.SetPixels32(new Il2CppStructArray<Color32>(colors));
        // The picture card has its copy: ours would only take memory.
        _picture.Apply(true, true);
        _sprite = Sprite.Create(_picture, new Rect(0f, 0f, TownChart.Size, TownChart.Size), new Vector2(0.5f, 0.5f));

        var sheet = Ui.Fill("GrossetoMod_Map", background, Color.white);
        sheet.sprite = _sprite;
        _sheet = sheet.gameObject;
        var small = Group("Names");
        _smallNames = small.gameObject.AddComponent<CanvasGroup>();
        var large = Group("Main names");
        // The station stands right behind a gate: the big name makes room for it.
        var crowded = TownPlan.Map.Station is { } house ? new System.Numerics.Vector2(house.Door.At.X, house.Door.At.Z) : (System.Numerics.Vector2?)null;
        foreach (var spot in chart.Spots)
        {
            var room = spot.Main && crowded is { } dot && System.Numerics.Vector2.Distance(dot, spot.At) < 15f ? 12f : 0f;
            Name(app, spot.Main ? large : small, spot.Name, spot.At + new System.Numerics.Vector2(0f, room), spot.Main ? 30f : 15f);
        }
        Name(app, small, "© OpenStreetMap contributors", TownChart.Middle - new System.Numerics.Vector2(0f, TownChart.Half - 5f), 14f);
        var stop = new System.Numerics.Vector2(PiazzaDante.BusStop.X, PiazzaDante.BusStop.Z);
        Dot("Bus stop", large, new Color(1f, 0.8f, 0.3f), stop);
        foreach (var front in TownPlan.Map.Fronts.Where(f => TownShops.OnTheMap(f.Shop)))
        {
            var shops = Group("Shop " + front.Shop);
            _shops[front.Shop] = shops.gameObject;
            var at = new System.Numerics.Vector2(front.Counter.X, front.Counter.Z);
            Dot(front.Shop, shops, new Color(0.45f, 0.85f, 0.5f), at);
            Name(app, shops, _texts.Get($"shop.{front.Shop}.name"), at - new System.Numerics.Vector2(0f, 4f), 15f);
        }
        var police = Group("Police");
        _station = police.gameObject;
        if (TownPlan.Map.Station is { } station)
        {
            var at = new System.Numerics.Vector2(station.Door.At.X, station.Door.At.Z);
            Dot("Station", police, new Color(0.35f, 0.6f, 1f), at);
            Name(app, police, _texts.Get("map.police"), at - new System.Numerics.Vector2(0f, 4f), 15f);
        }
        Name(app, large, _texts.Get("map.stop"), stop - new System.Numerics.Vector2(0f, 4f), 15f);

        var bar = app.appContainer.Find("Topbar") ?? throw new InvalidOperationException("the bar of the map is missing");
        var (box, text) = Ui.Button(bar, "", 20, new Color(0.2f, 0.45f, 0.65f), 0f, 0f, 190f, 32f, () => Turn(!_town, true));
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = box.rectTransform.pivot = new Vector2(1f, 0.5f);
        box.rectTransform.anchoredPosition = new Vector2(-6f, 0f);
        _button = box.gameObject;
        _gang = Name(app, bar, "", TownChart.Middle, 20f);
        var middle = _gang.GetComponent<RectTransform>();
        middle.anchorMin = middle.anchorMax = middle.pivot = new Vector2(0.5f, 0.5f);
        middle.anchoredPosition = Vector2.zero;
        _buttonText = text;
        _log.Msg($"Phone map: ready, {chart.Spots.Count} names");

        Transform Group(string name)
        {
            var group = new GameObject(name).AddComponent<RectTransform>();
            group.SetParent(_sheet!.transform, false);
            group.sizeDelta = Vector2.zero;
            return group;
        }
    }

    private static void Dot(string name, Transform parent, Color color, System.Numerics.Vector2 at)
    {
        var dot = Ui.Centered(name, parent, color, 11f, 11f);
        dot.rectTransform.anchoredPosition = OnSheet(at);
        dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        dot.raycastTarget = false;
    }

    private static GameObject Name(MapApp app, Transform parent, string name, System.Numerics.Vector2 at, float size)
    {
        // The game's own label, for the same letters.
        var label = Object.Instantiate(app._labelPrefab, parent);
        label.name = name;
        label.SetActive(true);
        var rect = label.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(size * 14f, size * 3f);
        rect.anchoredPosition = OnSheet(at);
        var text = label.GetComponent<TextMeshProUGUI>();
        text.text = name;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.color = Color.white;
        text.raycastTarget = false;
        return label;
    }

    /// <summary>Everybody who is in town, seen from above.</summary>
    private void Follow()
    {
        FollowDealer();
        foreach (var (npc, mark) in _strangers)
            if (mark != null && npc != null && npc.gameObject != null) mark.anchoredPosition = OnSheet(Around(npc));
        for (var i = _players.Count - 1; i >= 0; i--)
        {
            if (_players[i].player != null && _players[i].marker != null) continue;
            if (_players[i].marker != null) Object.Destroy(_players[i].marker.gameObject);
            _players.RemoveAt(i);
        }
        var all = Player.PlayerList;
        for (var i = 0; all != null && i < all.Count; i++)
        {
            var player = all[i];
            if (player == null || player.PoI == null || player.PoI.IconContainer == null) continue;
            var marker = _players.FirstOrDefault(p => p.player == player).marker;
            if (marker == null)
            {
                marker = Copy(player.PoI, "Player");
                _players.Add((player, marker));
            }
            var at = GameApi.PositionOf(player);
            var there = TownWorld.IsInside(at);
            if (marker.gameObject.activeSelf != there) marker.gameObject.SetActive(there);
            if (!there) continue;
            marker.anchoredPosition = OnSheet(at);
            // Its little arrow points where the player looks.
            marker.localRotation = Quaternion.Euler(0f, 0f, -player.transform.eulerAngles.y);
        }
    }

    /// <summary>The game marks the dealers who work for the player.</summary>
    private void FollowDealer()
    {
        var working = PartnerPatches.Rules != null && PartnerNpc.Find() is { Hired: true } dealer ? dealer : null;
        if (_dealer == null)
        {
            if (working?.AsDealer.DealerPoI is not { IconContainer: not null } model || model.IconContainer == null) return;
            _dealer = Copy(model, "Dealer");
        }
        if (_dealer.gameObject.activeSelf != (working != null)) _dealer.gameObject.SetActive(working != null);
        if (working != null) _dealer.anchoredPosition = OnSheet(working.AsDealer.Movement.FootPosition);
    }

    /// <summary>The game's own marker of a potential customer, with its halo, portrait and words. As they are when the map opens.</summary>
    private void ShowStrangers()
    {
        foreach (var (_, old) in _strangers)
            if (old != null) Object.Destroy(old.gameObject);
        _strangers.Clear();
        if (!NetworkSingleton<NPCManager>.InstanceExists || NetworkSingleton<NPCManager>.Instance.PotentialCustomerPoIPrefab is not { } model || model == null) return;
        foreach (var npc in _potential())
        {
            var marker = Object.Instantiate(model.UIPrefab, _sheet!.transform);
            marker.name = "Potential " + npc.Look.ClientId;
            var label = marker.transform.Find("MainLabel").GetComponent<TextMeshProUGUI>();
            label.text = npc.ToS1().LongDisplayName;
            marker.transform.Find("MainLabel/Subtitle").GetComponent<TextMeshProUGUI>().text = ENPCLabel.PotentialCustomer.GetName();
            marker.transform.Find("IconContainer/Outline/Icon").GetComponent<Image>().sprite = npc.ToS1().MugshotSprite;
            var words = label.gameObject;
            words.SetActive(model.MainTextVisibility == POI.TextShowMode.Always);
            if (model.MainTextVisibility == POI.TextShowMode.OnHover && marker.GetComponent<EventTrigger>() is { } hover && hover != null)
                foreach (var (kind, shown) in new[] { (EventTriggerType.PointerEnter, true), (EventTriggerType.PointerExit, false) })
                {
                    var entry = new EventTrigger.Entry { eventID = kind };
                    entry.callback.AddListener((UnityAction<BaseEventData>)(_ => words.SetActive(shown)));
                    hover.triggers.Add(entry);
                }
            var rect = marker.GetComponent<RectTransform>();
            rect.anchoredPosition = OnSheet(Around(npc));
            _strangers.Add((npc, rect));
        }
    }

    /// <summary>As in the game, near them and not exactly where they are.</summary>
    private static Vector3 Around(ClientNpc npc)
    {
        var id = npc.ToS1().ID;
        return npc.Position + Quaternion.Euler(0f, id[^1] % 36 * 10f, 0f) * Vector3.forward * Mathf.Clamp(id.Length * 1.5f, 1f, 10f);
    }

    private void ShowHomes()
    {
        // For sale or owned: the game keeps its own marker up to date, ours is a fresh copy.
        foreach (var old in _homes)
            if (old != null) Object.Destroy(old);
        _homes.Clear();
        foreach (var (model, at) in _estates())
        {
            if (model == null || model.IconContainer == null) continue;
            var marker = Copy(model, "Home");
            marker.anchoredPosition = OnSheet(at);
            _homes.Add(marker.gameObject);
        }
        // Players stay on top.
        foreach (var (_, player) in _players)
            if (player != null) player.SetAsLastSibling();
    }

    /// <summary>Goods to collect, and the box for the money of the supplier. As they are when the map opens.</summary>
    private void ShowDrops()
    {
        foreach (var old in _drops)
            if (old != null) Object.Destroy(old);
        _drops.Clear();
        var spots = TownDrops.Waiting().Select(at => (At: at, Text: _texts.Get("map.drop"))).ToList();
        spots.AddRange(Modules.SupplierModule.Boxes.Select(b => (b.At, _texts.Get(b.Text))));
        spots.AddRange(Modules.GangModule.Marks.Select(m => (m.At, _texts.Get(m.Text))));
        spots.AddRange(Modules.GraffitiModule.Marks(false).Select(w => (w.At, _texts.Get(w.Gang ? "map.writing" : "map.wall"))));
        if (Modules.GraffitiModule.Order is { } order) spots.Add((order.At, _texts.Get("map.mural", _texts.Get(new Core.Graffiti.ColorName(order.Color).TextKey))));
        foreach (var (at, text) in spots)
        {
            var group = new GameObject("Drop").AddComponent<RectTransform>();
            group.SetParent(_sheet!.transform, false);
            group.sizeDelta = Vector2.zero;
            var town = new System.Numerics.Vector2(at.x - TownWorld.Origin.x, at.z - TownWorld.Origin.z);
            Dot("Box", group, new Color(1f, 0.59f, 0.57f), town);
            Name(_app!, group, text, town - new System.Numerics.Vector2(0f, 4f), 15f);
            _drops.Add(group.gameObject);
        }
        // More than one can lead to the same shop. Above the star: the name of the shop is below.
        foreach (var here in TownQuests.Marks().GroupBy(m => Vector3Int.RoundToInt(m.Marker.transform.position)))
        {
            var at = here.First().Marker.transform.position;
            var marker = Copy(here.First().Marker, "Mission");
            marker.anchoredPosition = OnSheet(at);
            _drops.Add(marker.gameObject);
            var label = new GameObject("MissionName").AddComponent<RectTransform>();
            label.SetParent(_sheet!.transform, false);
            label.sizeDelta = Vector2.zero;
            Name(_app!, label, string.Join(", ", here.Select(m => m.Title)), new System.Numerics.Vector2(at.x - TownWorld.Origin.x, at.z - TownWorld.Origin.z + 5f), 15f);
            _drops.Add(label.gameObject);
        }
    }

    private RectTransform Copy(POI model, string name)
    {
        var marker = Object.Instantiate(model.IconContainer.gameObject, _sheet!.transform);
        marker.name = name;
        var rect = marker.GetComponent<RectTransform>();
        rect.localScale = Vector3.one * MarkerScale;
        foreach (var part in marker.GetComponentsInChildren<Graphic>(true)) part.raycastTarget = false;
        return rect;
    }

    private static Vector2 OnSheet(Vector3 world) => OnSheet(new System.Numerics.Vector2(world.x - TownWorld.Origin.x, world.z - TownWorld.Origin.z));

    private static Vector2 OnSheet(System.Numerics.Vector2 town)
    {
        var place = TownChart.Place(town) * TownChart.Size;
        return new Vector2(place.X, place.Y);
    }

    [HarmonyPatch(typeof(MapApp), nameof(MapApp.SetOpen))]
    private static class OpenPatch
    {
        private static void Prefix(MapApp __instance, bool open)
        {
            if (!open) return;
            _opened = true;
            _pointed = __instance.SkipFocusPlayer;
            if (_pointed && TownQuests.Asked() is { } at) Wanted = at;
        }
    }
}
