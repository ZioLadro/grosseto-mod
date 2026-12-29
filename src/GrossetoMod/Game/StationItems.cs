using GrossetoMod.Core.Localization;
using MelonLoader;
using S1API.Items;
using S1API.Items.Buildable;
using S1API.Leveling;
using S1API.Shops;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// The sieve and the presses as shop items; the sieve and the manual press also as placed objects. Registered even when the hash is switched
/// off, or saves that contain them would refer to unknown items.
/// </summary>
internal sealed class StationItems
{
    /// <summary>Written into save files: never change them.</summary>
    public const string SieveId = "grossetomod:sieve", PressId = "grossetomod:manualpress", AutoPressId = "grossetomod:autopress";
    /// <summary>Where the game sells its own stations.</summary>
    private static readonly string[] HardwareStores = { "Dan's Hardware", "Handy Hank's Hardware" };
    /// <summary>The rank of the game's own dearest station.</summary>
    private static readonly FullRank AutoPressRank = new(Rank.Enforcer, 1);
    private const float ScanSeconds = 1f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _sievePrice, _pressPrice, _autoPressPrice;
    private readonly Action<string, Transform> _onUsed;
    private readonly HashSet<int> _wired = new();
    private readonly Dictionary<string, S1API.Items.Buildable.BuildableItemDefinition> _definitions = new();
    private float _nextScan;

    /// <param name="onUsed">Gets the kind of station and its model.</param>
    public StationItems(MelonLogger.Instance log, Localizer texts, float sievePrice, float pressPrice, float autoPressPrice, Action<string, Transform> onUsed)
    {
        _log = log;
        _texts = texts;
        _sievePrice = sievePrice;
        _pressPrice = pressPrice;
        _autoPressPrice = autoPressPrice;
        _onUsed = onUsed;
    }

    public bool Registered => _definitions.Count == 3;

    /// <summary>Must run after the game's item registry exists and before the save's objects load.</summary>
    public void Register(string moment)
    {
        Register(SieveId, "sieve", _sievePrice, StationModels.Sieve, moment);
        Register(PressId, "press", _pressPrice, StationModels.Press, moment);
        Register(AutoPressId, "autopress", _autoPressPrice, StationModels.AutoPress, moment, 4, AutoPressRank);
    }

    private void Register(string id, string texts, float price, Func<GameObject> model, string moment, int width = 2, FullRank? rank = null)
    {
        try
        {
            if (_definitions.TryGetValue(id, out var known))
            {
                ItemManager.EnsureItemRegistered(known);
                return;
            }
            _definitions[id] = FurnitureCreator.CreateBuilder()
                .WithBasicInfo(id, _texts.Get(texts + ".name"), _texts.Get(texts + ".description"))
                .WithModel(model())
                .WithPlacement(FurniturePlacementMode.Grid)
                .WithFootprint(width, 2)
                .WithBuildSound(S1API.Items.Buildable.BuildSoundType.Metal)
                .WithPricing(price, 0.5f)
                .WithStackLimit(5)
                .WithGeneratedIcon(256)
                .Build();
            if (rank is { } needed)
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

    /// <param name="hidden">The automatic press is left to the black market of Grosseto.</param>
    public void AddToShops(bool hidden)
    {
        foreach (var (id, item) in _definitions)
        {
            if (hidden && id == AutoPressId) continue;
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
            if (id is SieveId or PressId && _wired.Add(item.GetInstanceID())) Wire(id, item);
    }

    private void Wire(string id, GameObject item)
    {
        try
        {
            ReachBox.RemoveHiddenTemplate(item);
            var part = item.GetComponentsInChildren<Transform>(true).First(t => t.name == (id == SieveId ? StationModels.SieveFrame : StationModels.PressPlate));
            var model = part.parent;
            var (center, size) = id == SieveId ? (new Vector3(0f, 0.57f, 0f), new Vector3(0.99f, 1.14f, 0.99f)) : (new Vector3(0f, 1.15f, -0.02f), new Vector3(0.95f, 2.3f, 0.9f));
            ReachBox.Add(model, center, size, _texts.Get(id == SieveId ? "sieve.use" : "press.use"), 3f, part, () => _onUsed(id, model));
            _log.Msg($"{id} ready at {item.transform.position}");
        }
        catch (Exception e)
        {
            // One unusable station must not switch the whole module off.
            _log.Error($"A {id} cannot be used: {e}");
        }
    }
}
