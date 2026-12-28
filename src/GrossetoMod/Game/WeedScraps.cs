using GrossetoMod.Core.Localization;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using S1API.Items;
using UnityEngine;
using Grade = S1API.Products.Quality;
using QualityItemDefinition = S1API.Items.Quality.QualityItemDefinition;

namespace GrossetoMod.Game;

/// <summary>
/// The scraps left by the harvest: one for every bud, as good as the plant. Registered even when the hash is
/// switched off, or saves that contain them would refer to an unknown item.
/// </summary>
internal sealed class WeedScraps
{
    /// <summary>Written into save files: never change it.</summary>
    public const string Id = "grossetomod:weedscraps";
    /// <summary>Its star that shows the quality and its place on the shelves are copied for our item.</summary>
    private const string Template = "cocaleaf";
    private const int StackLimit = 40;
    private const float WarnSeconds = 20f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private QualityItemDefinition? _definition;
    private float _nextWarning;

    public WeedScraps(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
    }

    public bool Registered => _definition != null;

    /// <summary>Must run after the game's item registry exists and before the save's objects load.</summary>
    public void Register(string moment)
    {
        try
        {
            if (_definition != null) ItemManager.EnsureItemRegistered(_definition);
            else
                _definition = S1API.Items.Quality.QualityItemCreator.CloneFrom(Template)
                    .WithBasicInfo(Id, _texts.Get("scraps.name"), _texts.Get("scraps.description"), S1API.Items.ItemCategory.Ingredient)
                    .WithIcon(Portrait.WeedScraps())
                    .WithPricing(1f, 0.5f)
                    .WithLegalStatus(LegalStatus.Legal)
                    .WithStackLimit(StackLimit)
                    .WithDefaultQuality(Grade.Standard)
                    .WithoutStationItem()
                    .Build();
            _log.Msg($"Weed scraps registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Weed scraps registration failed ({moment}): {e}");
        }
    }

    public void Start() => HarvestPatch.Harvested = OnHarvested;

    public void Stop() => HarvestPatch.Harvested = null;

    public bool Give(int quantity, int quality) =>
        _definition != null && GameApi.TryGiveItem(_definition.CreateInstance(quantity, (Grade)quality).ToS1());

    private void OnHarvested(EQuality quality)
    {
        if (Give(1, (int)quality) || Time.unscaledTime < _nextWarning) return;
        _nextWarning = Time.unscaledTime + WarnSeconds;
        GameApi.Notify(_texts.Get("scraps.full"));
    }

    /// <summary>
    /// Runs on the PC of whoever cuts the bud. Botanists harvest in another way, and give no scraps.
    /// The scrap follows the weed: no weed taken, no scrap.
    /// </summary>
    [HarmonyPatch(typeof(PlantHarvestable), nameof(PlantHarvestable.Harvest))]
    private static class HarvestPatch
    {
        public static Action<EQuality>? Harvested;

        private static void Prefix(PlantHarvestable __instance, bool giveProduct, out (EQuality quality, string id, uint owned)? __state)
        {
            __state = null;
            if (Harvested == null || !giveProduct || !PlayerSingleton<PlayerInventory>.InstanceExists) return;
            try
            {
                // Before the harvest: with its last bud the plant goes away.
                var product = __instance.GetComponentInParent<Plant>()?.TryCast<WeedPlant>()?.GetHarvestedProduct(1)?.TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>();
                if (product != null) __state = (product.Quality, product.ID, PlayerSingleton<PlayerInventory>.Instance.GetAmountOfItem(product.ID));
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Grosseto: this bud gives no scrap: {e}");
            }
        }

        private static void Postfix((EQuality quality, string id, uint owned)? __state)
        {
            if (__state is not { } before) return;
            try
            {
                if (PlayerSingleton<PlayerInventory>.Instance.GetAmountOfItem(before.id) > before.owned) Harvested?.Invoke(before.quality);
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Grosseto: this bud gives no scrap: {e}");
            }
        }
    }
}
