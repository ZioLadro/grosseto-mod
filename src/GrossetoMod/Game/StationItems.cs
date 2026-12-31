using GrossetoMod.Core.Localization;
using MelonLoader;
using S1API.Items;
using S1API.Items.Buildable;
using S1API.Leveling;
using S1API.Shops;
using UnityEngine;

namespace GrossetoMod.Game;

/// <param name="Texts">The first part of the names of its texts.</param>
/// <param name="Width">In squares of the building grid.</param>
/// <param name="Reach">The part of the model that shows the prompt and the box to aim at, or null if somebody else sees to that.</param>
/// <param name="MarketOnly">Left to the black market of Grosseto, when there is one.</param>
internal sealed record StationKind(string Id, string Texts, float Price, Func<GameObject> Model, (string Part, Vector3 Center, Vector3 Size)? Reach, int Width = 2, FullRank? Rank = null, bool MarketOnly = false);

/// <summary>
/// Stations of this mod as shop items and as placed objects. Registered even when their module is switched off,
/// or saves that contain them would refer to unknown items.
/// </summary>
internal sealed class StationItems
{
    /// <summary>Written into save files: never change them.</summary>
    public const string SieveId = "grossetomod:sieve", PressId = "grossetomod:manualpress", AutoPressId = "grossetomod:autopress", PillPressId = "grossetomod:pillpress";
    /// <summary>Where the game sells its own stations.</summary>
    private static readonly string[] HardwareStores = { "Dan's Hardware", "Handy Hank's Hardware" };
    /// <summary>The rank of the game's own dearest station.</summary>
    public static readonly FullRank AutoPressRank = new(Rank.Enforcer, 1);
    private const float ScanSeconds = 1f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly StationKind[] _kinds;
    private readonly Action<string, Transform> _onUsed;
    private readonly HashSet<int> _wired = new();
    private readonly Dictionary<string, S1API.Items.Buildable.BuildableItemDefinition> _definitions = new();
    private float _nextScan;

    /// <param name="onUsed">Gets the kind of station and its model.</param>
    public StationItems(MelonLogger.Instance log, Localizer texts, Action<string, Transform> onUsed, params StationKind[] kinds)
    {
        _log = log;
        _texts = texts;
        _kinds = kinds;
        _onUsed = onUsed;
    }

    public bool Registered => _definitions.Count == _kinds.Length;

    /// <summary>Must run after the game's item registry exists and before the save's objects load.</summary>
    public void Register(string moment)
    {
        foreach (var kind in _kinds) Register(kind, moment);
    }

    private void Register(StationKind kind, string moment)
    {
        var (id, texts) = (kind.Id, kind.Texts);
        try
        {
            if (_definitions.TryGetValue(id, out var known))
            {
                ItemManager.EnsureItemRegistered(known);
                return;
            }
            _definitions[id] = FurnitureCreator.CreateBuilder()
                .WithBasicInfo(id, _texts.Get(texts + ".name"), _texts.Get(texts + ".description"))
                .WithModel(kind.Model())
                .WithPlacement(FurniturePlacementMode.Grid)
                .WithFootprint(kind.Width, 2)
                .WithBuildSound(S1API.Items.Buildable.BuildSoundType.Metal)
                .WithPricing(kind.Price, 0.5f)
                .WithStackLimit(5)
                .WithGeneratedIcon(256)
                .Build();
            if (kind.Rank is { } needed)
            {
                _definitions[id].RequiresLevelToPurchase = true;
                _definitions[id].RequiredRank = needed;
            }
            GameApi.KeepLoaded(id);
            _log.Msg($"{id} registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"{id} registration failed ({moment}): {e}");
        }
    }

    /// <param name="market">The black market of Grosseto is there.</param>
    public void AddToShops(bool market)
    {
        foreach (var (id, item) in _definitions)
        {
            if (market && _kinds.First(k => k.Id == id).MarketOnly) continue;
            ShopManager.AddToShops(item, HardwareStores);
            var sellers = string.Join(", ", ShopManager.FindShopsByItem(id).Select(s => s.Name));
            _log.Msg($"{id} sold by: {(sellers.Length == 0 ? "nobody" : sellers)}");
        }
    }

    public bool Give() => _definitions.Values.All(d => GameApi.TryGiveItem(d.CreateInstance(1).ToS1()));

    /// <summary>Placed objects die with their save.</summary>
    public void ForgetPlaced() => _wired.Clear();

    public void Update()
    {
        if (Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + ScanSeconds;
        foreach (var (id, item) in GameApi.PlacedItems())
            if (_kinds.FirstOrDefault(k => k.Id == id) is { Reach: { } reach } kind && _wired.Add(item.GetInstanceID())) Wire(kind, reach, item);
    }

    private void Wire(StationKind kind, (string Part, Vector3 Center, Vector3 Size) reach, GameObject item)
    {
        var id = kind.Id;
        try
        {
            ReachBox.RemoveHiddenTemplate(item);
            var part = item.GetComponentsInChildren<Transform>(true).First(t => t.name == reach.Part);
            var model = part.parent;
            ReachBox.Add(model, reach.Center, reach.Size, _texts.Get(kind.Texts + ".use"), 3f, part, () => _onUsed(id, model));
            _log.Msg($"{id} ready at {item.transform.position}");
        }
        catch (Exception e)
        {
            // One unusable station must not switch the whole module off.
            _log.Error($"A {id} cannot be used: {e}");
        }
    }
}
