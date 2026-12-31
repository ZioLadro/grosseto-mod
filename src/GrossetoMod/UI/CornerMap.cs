using System.Runtime.InteropServices;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Quests;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone.Map;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Flat = System.Numerics.Vector2;

namespace GrossetoMod.UI;

/// <summary>
/// The small map in the corner of the screen while the player is in Grosseto: the town from above, with names, places
/// and people around. It lives in the game's own HUD, so it goes away with it. In Hyland Point there is nothing.
/// </summary>
internal sealed class CornerMap
{
    private const float Margin = 24f, Border = 3f, Bar = 26f, NameEvery = 0.25f, PeopleEvery = 0.5f, PlacesEvery = 1f;
    /// <summary>Officers and thugs show up only when the player could notice them too.</summary>
    private const float Noticed = 35f;
    private const int MostNames = 14;

    private static readonly Color Ink = new(0.09f, 0.1f, 0.11f, 0.92f), Fields = new(0.35f, 0.4f, 0.28f),
        Friend = new(0.45f, 0.85f, 0.5f), Stranger = new(0.85f, 0.85f, 0.82f), Law = new(0.35f, 0.6f, 1f), Enemy = new(0.95f, 0.3f, 0.25f),
        Paint = new(0.95f, 0.45f, 0.85f),
        ShopColor = new(1f, 0.85f, 0.35f), Mark = new(1f, 0.59f, 0.57f);

    private sealed class Pin
    {
        public RectTransform Rect = null!;
        public Transform? Follows;
        public Vector3 At;
        /// <summary>Stays on the edge when the place is further away.</summary>
        public bool Kept;
        public bool? On;
    }

    private sealed class Word
    {
        public TextMeshProUGUI Text = null!;
        public RectTransform Rect = null!;
        public int Id = -1;
    }

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Func<IEnumerable<(POI? Marker, Vector3 At)>> _estates;
    private readonly Func<string, bool> _shopOpen;
    private readonly Func<bool> _stationOpen, _atmOpen;
    private readonly List<Pin> _people = new(), _places = new();
    private readonly List<Word> _words = new();
    private readonly HashSet<int> _shown = new();
    private Task<TownNames>? _naming;
    private TownNames? _names;
    private GameObject? _root;
    private RectTransform? _view, _picture, _north, _self;
    private RawImage? _photo;
    private Transform? _peopleLayer, _placesLayer;
    private TextMeshProUGUI? _where;
    private static Texture2D? _texture;
    private Texture2D? _disc;
    private Sprite? _dot;
    private float _metres, _nextNames, _nextPeople, _nextPlaces;
    private string _placesKey = "";
    private bool _failed;

    public CornerMap(MelonLogger.Instance log, Localizer texts, ModConfig config, Func<IEnumerable<(POI?, Vector3)>> estates, Func<string, bool> shopOpen, Func<bool> stationOpen, Func<bool> atmOpen) =>
        (_log, _texts, _config, _estates, _shopOpen, _stationOpen, _atmOpen) = (log, texts, config, estates, shopOpen, stationOpen, atmOpen);

    /// <summary>Collects the names in the background. Touches nothing of the game.</summary>
    public void Prepare()
    {
        _failed = false;
        _naming ??= Task.Run(() =>
        {
            var layout = OldTown.Plan(TownPlan.Layout);
            return new TownNames(layout, TownChart.Names(layout), TownPlan.Map.Shops);
        });
    }

    /// <summary>A failure here must not take the town away.</summary>
    public void Update()
    {
        if (_failed) return;
        try { Show(); }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The small map is switched off: {e}");
            Discard();
        }
    }

    private void Show()
    {
        var inTown = TownWorld.IsInside(GameApi.PlayerPosition) && Singleton<HUD>.InstanceExists;
        var free = inTown && PlayerSingleton<PlayerCamera>.Instance.ActiveUIElementCount == 0;
        if (free && GameApi.KeyPressed(_config.MinimapKey)) _config.MinimapZoom = SmallMap.Next(_config.MinimapZoom);
        var zoom = Math.Clamp(_config.MinimapZoom, 0, SmallMap.Zooms.Count);
        var on = free && zoom > 0 && !GameApi.PlayerIncapacitated;
        if (on && _root == null)
        {
            // In the first minute of the game the picture may not be ready yet.
            if (_naming is not { IsCompleted: true } || !TownPlan.Picture.IsCompleted || PlayerSingleton<MapApp>.Instance == null || Player.Local.PoI?.IconContainer == null) return;
            Build();
        }
        if (_root == null) return;
        if (_root.activeSelf != on) _root.SetActive(on);
        if (!on) return;
        // The game writes its hints in the same corner.
        var top = Margin;
        if (Singleton<HintDisplay>.InstanceExists && Singleton<HintDisplay>.Instance is { IsOpen: true } hint)
        {
            var parent = _root.transform.parent.Cast<RectTransform>();
            var under = parent.InverseTransformPoint(hint.Container.TransformPoint(new Vector3(0f, hint.Container.rect.yMin, 0f)));
            top = Mathf.Max(Margin, parent.rect.yMax - under.y + Margin);
        }
        _root.transform.Cast<RectTransform>().anchoredPosition = new Vector2(-Margin, -top);

        var wanted = SmallMap.Zooms[zoom - 1];
        _metres = _metres <= 0f ? wanted : Mathf.Lerp(_metres, wanted, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        var half = _config.MinimapSize / 2f;
        var scale = half / _metres;
        var player = InTown(GameApi.PlayerPosition);
        var look = Player.Local.transform.eulerAngles.y;
        var turn = _config.MinimapTurns ? look : 0f;

        var side = TownChart.Half * 2f * scale;
        _picture!.sizeDelta = new Vector2(side, side);
        _picture.localRotation = Quaternion.Euler(0f, 0f, turn);
        _picture.anchoredPosition = On(TownChart.Middle);
        _self!.localRotation = Quaternion.Euler(0f, 0f, turn - look);
        _north!.anchoredPosition = Unity(SmallMap.OnEdge(SmallMap.Place(new Flat(0f, 1000f), Flat.Zero, turn, 1f), half - 11f));

        if (Time.unscaledTime >= _nextPlaces)
        {
            _nextPlaces = Time.unscaledTime + PlacesEvery;
            RefreshPlaces();
            _photo!.color = GameApi.IsDark ? new Color(0.72f, 0.75f, 0.86f) : Color.white;
            _where!.text = _names!.Where(player, GameApi.PlayerPosition.y - TownWorld.Origin.y) ?? "Grosseto";
        }
        if (Time.unscaledTime >= _nextPeople)
        {
            _nextPeople = Time.unscaledTime + PeopleEvery;
            RefreshPeople();
        }
        foreach (var pin in _places) Put(pin);
        foreach (var pin in _people) Put(pin);

        if (Time.unscaledTime >= _nextNames)
        {
            _nextNames = Time.unscaledTime + NameEvery;
            ChooseNames(player, turn, scale, half, zoom);
        }
        foreach (var word in _words)
            if (word.Id >= 0) word.Rect.anchoredPosition = On(_names!.All[word.Id].At);

        Vector2 On(Flat at) => Unity(SmallMap.Place(at, player, turn, scale));

        void Put(Pin pin)
        {
            if (pin.Rect == null) return;
            var place = SmallMap.Place(InTown(pin.Follows != null ? pin.Follows.position : pin.At), player, turn, scale);
            var seen = pin.Kept || Math.Abs(place.X) < half + 12f && Math.Abs(place.Y) < half + 12f;
            if (pin.On != seen)
            {
                pin.On = seen;
                pin.Rect.gameObject.SetActive(seen);
            }
            if (seen) pin.Rect.anchoredPosition = Unity(pin.Kept ? SmallMap.OnEdge(place, half - 10f) : place);
        }
    }

    public void Discard()
    {
        if (_root != null) Object.Destroy(_root);
        if (_texture != null) Object.Destroy(_texture);
        if (_dot != null) Object.Destroy(_dot);
        if (_disc != null) Object.Destroy(_disc);
        _root = null;
        _texture = _disc = null;
        _dot = null;
        _people.Clear();
        _places.Clear();
        _words.Clear();
        _shown.Clear();
        _placesKey = "";
        _metres = _nextNames = _nextPeople = _nextPlaces = 0f;
    }

    /// <summary>The picture of the town from above. Null in the first minute of the game, while it is being drawn.</summary>
    public static Texture2D? FromAbove()
    {
        if (_texture != null || !TownPlan.PictureReady) return _texture;
        var packed = TownPlan.Picture.GetAwaiter().GetResult();
        _texture = new Texture2D(AerialView.Size, AerialView.Size, TextureFormat.DXT1, true) { name = "GrossetoFromAbove", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 1 };
        var pinned = GCHandle.Alloc(packed, GCHandleType.Pinned);
        try { _texture.LoadRawTextureData(pinned.AddrOfPinnedObject(), packed.Length); }
        finally { pinned.Free(); }
        // The picture card has its copy: ours would only take memory.
        _texture.Apply(false, true);
        return _texture;
    }

    private void Build()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _names = _naming!.GetAwaiter().GetResult();
        MakeDot();

        var size = _config.MinimapSize;
        var back = Ui.Centered("GrossetoMod_CornerMap", Singleton<HUD>.Instance.canvas.transform, Ink, size + Border * 2f, size + Border * 2f + Bar);
        back.raycastTarget = false;
        back.rectTransform.anchorMin = back.rectTransform.anchorMax = back.rectTransform.pivot = Vector2.one;
        back.rectTransform.anchoredPosition = new Vector2(-Margin, -Margin);
        _root = back.gameObject;
        // Under the messages and the windows of the game.
        _root.transform.SetAsFirstSibling();

        var frame = Ui.Centered("View", _root.transform, Fields, size, size);
        frame.raycastTarget = false;
        frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = frame.rectTransform.pivot = new Vector2(0.5f, 1f);
        frame.rectTransform.anchoredPosition = new Vector2(0f, -Border);
        frame.gameObject.AddComponent<RectMask2D>();
        _view = frame.rectTransform;

        var photo = new GameObject("Picture");
        _picture = photo.AddComponent<RectTransform>();
        _picture.SetParent(_view, false);
        _photo = photo.AddComponent<RawImage>();
        _photo.texture = FromAbove();
        _photo.raycastTarget = false;
        _placesLayer = Layer("Places");
        var words = Layer("Names");
        _peopleLayer = Layer("People");
        for (var i = 0; i < MostNames; i++)
        {
            var text = Text(words, 12f);
            text.gameObject.SetActive(false);
            // Dark edges: white on a sunny square cannot be read.
            text.outlineColor = new Color32(12, 14, 16, 255);
            text.outlineWidth = 0.22f;
            _words.Add(new Word { Text = text, Rect = text.rectTransform });
        }
        _self = Copy(Player.Local.PoI, _view, 1f);
        var north = Text(_view, 15f);
        north.text = "N";
        north.fontStyle = FontStyles.Bold;
        _north = north.rectTransform;

        _where = Text(_root.transform, 14f);
        _where.rectTransform.anchorMin = _where.rectTransform.anchorMax = _where.rectTransform.pivot = new Vector2(0.5f, 0f);
        _where.rectTransform.sizeDelta = new Vector2(size - 50f, Bar);
        _where.rectTransform.anchoredPosition = Vector2.zero;
        _where.enableAutoSizing = true;
        _where.fontSizeMin = 9f;
        _where.fontSizeMax = 15f;
        var key = Text(_root.transform, 12f);
        key.text = $"[{_config.MinimapKey}]";
        key.color = new Color(1f, 1f, 1f, 0.55f);
        key.rectTransform.anchorMin = key.rectTransform.anchorMax = key.rectTransform.pivot = new Vector2(1f, 0f);
        key.rectTransform.sizeDelta = new Vector2(32f, Bar);
        key.rectTransform.anchoredPosition = new Vector2(-2f, 0f);
        _log.Msg($"Small map: ready, {_names.All.Count} names, {clock.ElapsedMilliseconds} ms");

        Transform Layer(string name)
        {
            var layer = new GameObject(name).AddComponent<RectTransform>();
            layer.SetParent(_view, false);
            layer.sizeDelta = Vector2.zero;
            return layer;
        }
    }

    /// <summary>The game's own letters.</summary>
    private static TextMeshProUGUI Text(Transform parent, float size)
    {
        var label = Object.Instantiate(PlayerSingleton<MapApp>.Instance._labelPrefab, parent);
        label.SetActive(true);
        var text = label.GetComponent<TextMeshProUGUI>();
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.color = Color.white;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = new Vector2(220f, 20f);
        text.rectTransform.localScale = Vector3.one;
        return text;
    }

    private void ChooseNames(Flat player, float turn, float scale, float half, int zoom)
    {
        var all = _names!.All;
        // Around the player only: most of the town is off the map.
        var reach = _metres * 1.5f;
        var labels = new List<SmallMap.Label>();
        for (var i = 0; i < all.Count; i++)
        {
            var name = all[i];
            if (!SmallMap.Shows(name.Rank, zoom) || Flat.Distance(name.At, player) > reach) continue;
            var size = SizeOf(name.Rank);
            labels.Add(new SmallMap.Label(i, name.Rank, SmallMap.Place(name.At, player, turn, scale), new Flat(name.Text.Length * size * 0.52f + 8f, size + 4f)));
        }
        var chosen = SmallMap.Choose(labels, _shown, half, MostNames).ToHashSet();
        _shown.Clear();
        _shown.UnionWith(chosen);
        foreach (var word in _words)
        {
            if (word.Id < 0 || chosen.Remove(word.Id)) continue;
            word.Id = -1;
            word.Text.gameObject.SetActive(false);
        }
        foreach (var id in chosen)
        {
            var word = _words.First(w => w.Id < 0);
            var name = all[id];
            word.Id = id;
            word.Text.text = name.Text;
            word.Text.fontSize = SizeOf(name.Rank);
            word.Text.fontStyle = name.Rank == Rank.Main ? FontStyles.Bold : name.Rank == Rank.Street ? FontStyles.Italic : FontStyles.Normal;
            word.Text.color = name.Rank switch { Rank.Shop => ShopColor, Rank.House => new Color(0.93f, 0.82f, 0.72f), _ => Color.white };
            word.Text.gameObject.SetActive(true);
        }
    }

    private static float SizeOf(Rank rank) => rank switch { Rank.Main => 15f, Rank.Place => 13f, Rank.Street => 12f, _ => 11f };

    /// <summary>What does not move. Made again only when something changed.</summary>
    private void RefreshPlaces()
    {
        var spots = new List<(Vector3 At, Color Color, float Size, bool Kept, POI? Model)>();
        void Spot(System.Numerics.Vector3 at, Color color, float size) => spots.Add((TownWorld.ToWorld(at), color, size, false, null));
        Spot(PiazzaDante.BusStop, ShopColor, 10f);
        foreach (var front in TownPlan.Map.Fronts.Where(f => Core.Shops.TownShops.OnTheMap(f.Shop) && _shopOpen(f.Shop))) Spot(front.Counter, Friend, 10f);
        if (_stationOpen() && TownPlan.Map.Station is { } station) Spot(station.Door.At, Law, 11f);
        if (_atmOpen()) Spot(PiazzaDante.Atm, new Color(0.4f, 0.8f, 0.9f), 9f);
        foreach (var (model, at) in _estates())
            if (model != null && model.IconContainer != null) spots.Add((at, Color.white, 0f, false, model));
        foreach (var (at, _) in Modules.SupplierModule.Boxes) spots.Add((at, Mark, 11f, false, null));
        foreach (var (at, _) in Modules.GangModule.Marks) spots.Add((at, Enemy, 12f, true, null));
        foreach (var (at, gang) in Modules.GraffitiModule.Marks(true)) spots.Add((at, gang ? Enemy : Paint, 10f, false, null));
        if (Modules.GraffitiModule.Order is { } order) spots.Add((order.At, Mark, 12f, true, null));
        // Deals agreed, goods to collect: everything that the game sends the player to.
        var quests = Quest.ActiveQuests;
        for (var i = 0; quests != null && i < quests.Count; i++)
        {
            if (quests[i] is not { } quest || quest == null || !quest.IsTracked || quest.GetFirstActiveEntry() is not { } entry || entry == null || entry.PoI is not { } poi || poi == null) continue;
            if (TownWorld.IsInside(poi.transform.position) && poi.IconContainer != null) spots.Add((poi.transform.position, Color.white, 0f, true, poi));
        }

        var key = string.Join(";", spots.Select(s => $"{s.At} {s.Color} {s.Model?.GetInstanceID()}"));
        if (key == _placesKey && _places.All(p => p.Rect != null)) return;
        _placesKey = key;
        Clear(_places);
        foreach (var s in spots)
        {
            var rect = s.Model != null ? Copy(s.Model, _placesLayer!, 0.6f) : Dot(_placesLayer!, s.Color, s.Size, true);
            _places.Add(new Pin { Rect = rect, At = s.At, Kept = s.Kept });
        }
    }

    private void RefreshPeople()
    {
        var here = GameApi.PlayerPosition;
        var wanted = new List<(Transform Who, Color Color, float Size, POI? Model)>();
        var players = Player.PlayerList;
        for (var i = 0; players != null && i < players.Count; i++)
            if (players[i] is { } other && other != null && !other.IsLocalPlayer && other.PoI?.IconContainer != null && TownWorld.IsInside(GameApi.PositionOf(other))) wanted.Add((other.transform, Color.white, 0f, other.PoI));
        if (_config.MinimapPeople)
        {
            for (var i = 0; i < 2; i++)
                if (TownCars.Find(i) is { } car && Vector3.Distance(car.transform.position, here) < Noticed * 1.5f) wanted.Add((car.transform, Law, 13f, null));
            var everybody = NPCManager.NPCRegistry;
            for (var i = 0; i < everybody.Count; i++)
            {
                if (everybody[i] is not { } npc || npc == null || !npc.isVisible || !npc.gameObject.activeInHierarchy) continue;
                var at = npc.transform.position;
                if (!TownWorld.IsInside(at)) continue;
                var near = Vector3.Distance(at, here) < Noticed;
                if (npc.TryCast<PoliceOfficer>() != null)
                {
                    if (near) wanted.Add((npc.transform, Law, 9f, null));
                }
                else if (npc.TryCast<CartelGoon>() != null || npc.ID == ClientLook.Prefix + "maremmani_dealer" || npc.ID == ClientLook.Prefix + "maremmani_boss")
                {
                    if (near) wanted.Add((npc.transform, Enemy, 9f, null));
                }
                else if (npc.TryCast<Dealer>() is { IsRecruited: true } dealer && dealer.DealerPoI?.IconContainer != null) wanted.Add((npc.transform, Color.white, 0f, dealer.DealerPoI));
                else if (npc.GetComponent<Customer>() != null)
                {
                    // Known clients everywhere, the others as people passing by.
                    if (npc.RelationData.Unlocked) wanted.Add((npc.transform, Friend, 8f, null));
                    else if (near) wanted.Add((npc.transform, Stranger, 6f, null));
                }
            }
        }
        for (var i = _people.Count - 1; i >= 0; i--)
        {
            var pin = _people[i];
            var known = pin.Follows != null && pin.Rect != null ? wanted.FindIndex(w => w.Who.Pointer == pin.Follows.Pointer) : -1;
            if (known >= 0) { wanted.RemoveAt(known); continue; }
            if (pin.Rect != null) Object.Destroy(pin.Rect.gameObject);
            _people.RemoveAt(i);
        }
        foreach (var w in wanted)
            _people.Add(new Pin { Rect = w.Model != null ? Copy(w.Model, _peopleLayer!, 0.8f) : Dot(_peopleLayer!, w.Color, w.Size, false), Follows = w.Who });
    }

    private static void Clear(List<Pin> pins)
    {
        foreach (var pin in pins)
            if (pin.Rect != null) Object.Destroy(pin.Rect.gameObject);
        pins.Clear();
    }

    /// <summary>Round for who moves, a square on its corner for places, as on the phone.</summary>
    private RectTransform Dot(Transform parent, Color color, float size, bool place)
    {
        var edge = Ui.Centered("Dot", parent, Ink, size + 3f, size + 3f);
        var inside = Ui.Centered("Inside", edge.transform, color, size, size);
        edge.raycastTarget = inside.raycastTarget = false;
        if (place) edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        else edge.sprite = inside.sprite = _dot;
        return edge.rectTransform;
    }

    private void MakeDot()
    {
        const int side = 32;
        _disc = new Texture2D(side, side, TextureFormat.RGBA32, false) { name = "GrossetoDot", wrapMode = TextureWrapMode.Clamp };
        for (var y = 0; y < side; y++)
        for (var x = 0; x < side; x++)
        {
            var away = new Vector2(x + 0.5f - side / 2f, y + 0.5f - side / 2f).magnitude;
            _disc.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(side / 2f - away)));
        }
        _disc.Apply();
        _dot = Sprite.Create(_disc, new Rect(0f, 0f, side, side), new Vector2(0.5f, 0.5f));
    }

    private static RectTransform Copy(POI model, Transform parent, float scale)
    {
        var marker = Object.Instantiate(model.IconContainer.gameObject, parent);
        marker.name = "Marker";
        marker.SetActive(true);
        var rect = marker.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one * scale;
        foreach (var part in marker.GetComponentsInChildren<Graphic>(true)) part.raycastTarget = false;
        return rect;
    }

    private static Flat InTown(Vector3 world) => new(world.x - TownWorld.Origin.x, world.z - TownWorld.Origin.z);

    private static Vector2 Unity(Flat v) => new(v.X, v.Y);
}
