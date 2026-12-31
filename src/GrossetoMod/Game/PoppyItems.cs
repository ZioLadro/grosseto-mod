using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Pills;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.PlayerTasks;
using Il2CppScheduleOne.StationFramework;
using Il2CppScheduleOne.Storage;
using HarmonyLib;
using MelonLoader;
using S1API.Growing;
using S1API.Items;
using UnityEngine;
using Equippable = Il2CppScheduleOne.Equipping.Equippable;
using ItemCategory = S1API.Items.ItemCategory;
using Object = UnityEngine.Object;
using SeedDefinition = Il2CppScheduleOne.Growing.SeedDefinition;
using StorableItemDefinition = Il2CppScheduleOne.ItemFramework.StorableItemDefinition;

namespace GrossetoMod.Game;

/// <summary>
/// Seed, pod and base of the poppy: the coca of the game at every step, so that pots, botanists, racks, cauldrons, chemists and ovens treat
/// them as they do coca. Registered even with the heroin switched off, or saves that hold some would refer to unknown items.
/// </summary>
internal sealed class PoppyItems
{
    private const string SeedTemplate = "cocaseed", PodTemplate = "cocaleaf", BaseTemplate = "cocainebase", Pot = "cauldron";
    /// <summary>In-game hours. Coca takes 36.</summary>
    private const int GrowthHours = 40;
    private static readonly Color Dark = new(0.33f, 0.2f, 0.11f), Grain = new(0.2f, 0.2f, 0.25f), Label = new(0.72f, 0.14f, 0.09f);

    private static string _harvest = "";

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _seedPrice;
    private S1API.Growing.SeedDefinition? _seed;
    private S1API.Items.Quality.QualityItemDefinition? _pod, _base;

    public PoppyItems(MelonLogger.Instance log, Localizer texts, float seedPrice)
    {
        (_log, _texts, _seedPrice) = (log, texts, seedPrice);
        _harvest = texts.Get("poppy.harvest");
    }

    private static T Native<T>(string id) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase => Il2CppScheduleOne.Registry.GetItem(id).Cast<T>();

    public void Register(string moment)
    {
        try
        {
            RegisterPod();
            RegisterBase();
            RegisterSeed();
            foreach (var id in new[] { HeroinId.Seed, HeroinId.Pod, HeroinId.PoppyBase }) GameApi.KeepLoaded(id);
            _log.Msg($"Poppy registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"No poppies, and those of this save may be missing: {e}");
        }
    }

    private void RegisterPod()
    {
        if (_pod != null)
        {
            ItemManager.EnsureItemRegistered(_pod);
            return;
        }
        var leaf = Native<StorableItemDefinition>(PodTemplate);
        _pod = S1API.Items.Quality.QualityItemCreator.CloneFrom(PodTemplate)
            .WithBasicInfo(HeroinId.Pod, _texts.Get("poppypod.name"), _texts.Get("poppypod.description"), ItemCategory.Ingredient)
            .WithIcon(ItemPhotos.Of(HeroinId.Pod, () => PoppyModels.Bunch(leaf.StoredItem.gameObject)))
            .WithLegalStatus(LegalStatus.Illegal)
            .WithStoredItem(StationPieces.Remade("stored pod", leaf.StoredItem.gameObject, PoppyModels.Podify))
            .WithRequiredRank(null)
            .Build();
        var ours = Native<StorableItemDefinition>(HeroinId.Pod);
        ours.legalStatus = leaf.legalStatus;
        ours.Equippable = StationPieces.Remade("held pod", leaf.Equippable.gameObject, PoppyModels.Podify).GetComponent<Equippable>();
    }

    private void RegisterBase()
    {
        if (_base != null)
        {
            ItemManager.EnsureItemRegistered(_base);
            return;
        }
        var coca = Native<StorableItemDefinition>(BaseTemplate);
        static void Darken(GameObject copy) => StationPieces.Paint(copy, _ => Dark);
        var shelf = StationPieces.Remade("stored poppy base", coca.StoredItem.gameObject, Darken);
        var station = StationPieces.Remade("poppy base", coca.StationItem.gameObject, copy =>
        {
            Darken(copy);
            var cook = copy.GetComponentInChildren<CookableModule>(true);
            (cook.SolidColor, cook.LiquidColor) = (HeroinProducts.Brown, Dark);
            cook.ProductShardPrefab = StationPieces.Shard("poppy base", cook.ProductShardPrefab.gameObject, HeroinProducts.Brown).GetComponent<Rigidbody>();
        });
        _base = S1API.Items.Quality.QualityItemCreator.CloneFrom(BaseTemplate)
            .WithBasicInfo(HeroinId.PoppyBase, _texts.Get("poppybase.name"), _texts.Get("poppybase.description"), ItemCategory.Ingredient)
            .WithIcon(ItemPhotos.Of(HeroinId.PoppyBase, () => Seen(shelf.transform.Find("Cocaine Base").gameObject)))
            .WithLegalStatus(LegalStatus.Illegal)
            .WithStoredItem(shelf)
            .WithStationItem(station)
            .WithRequiredRank(null)
            .Build();
        var ours = Native<StorableItemDefinition>(HeroinId.PoppyBase);
        ours.legalStatus = coca.legalStatus;
        ours.Equippable = StationPieces.Remade("held poppy base", coca.Equippable.gameObject, Darken).GetComponent<Equippable>();
    }

    /// <summary>Flat as it is, the slab would be photographed from its side.</summary>
    private static GameObject Seen(GameObject slab)
    {
        var stand = new GameObject("GrossetoSlab");
        var copy = Object.Instantiate(slab, stand.transform);
        copy.transform.localPosition = Vector3.zero;
        copy.transform.localRotation = Quaternion.Euler(-55f, 35f, 0f) * slab.transform.localRotation;
        return stand;
    }

    private void RegisterSeed()
    {
        if (_seed != null)
        {
            ItemManager.EnsureItemRegistered(_seed);
            return;
        }
        var coca = Native<SeedDefinition>(SeedTemplate);
        static void Tint(GameObject copy) => StationPieces.Paint(copy, name => name == "weedseed" ? Grain : name == "Label" ? Label : null);
        var plant = StationPieces.Remade("poppy", coca.PlantPrefab.gameObject, copy => PoppyModels.Grow(copy.GetComponent<Plant>()));
        var vial = StationPieces.Remade("poppy seed", coca.FunctionSeedPrefab.gameObject, Tint);
        var shelf = StationPieces.Remade("stored poppy seed", coca.StoredItem.gameObject, Tint);
        var hand = StationPieces.Remade("held poppy seed", coca.Equippable.gameObject, Tint);
        _seed = SeedCreator.CreateSeed(HeroinId.Seed, _texts.Get("poppyseed.name"), _texts.Get("poppyseed.description"), coca.StackLimit, vial, plant,
            ItemPhotos.Of(HeroinId.Seed, () => Object.Instantiate(hand.transform.Find("WeedSeed").gameObject)));
        var ours = Native<SeedDefinition>(HeroinId.Seed);
        ours._icon = ItemPhotos.Known(HeroinId.Seed);
        // On the clipboard the game sends the seed chosen for a pot by this name, and looks it up as an id.
        ours.name = HeroinId.Seed;
        (ours.Category, ours.legalStatus, ours.BasePurchasePrice, ours.ResellMultiplier) = (coca.Category, coca.legalStatus, _seedPrice, coca.ResellMultiplier);
        (ours.StoredItem, ours.PickpocketDifficultyMultiplier) = (shelf.GetComponent<StoredItem>(), coca.PickpocketDifficultyMultiplier);
        var held = hand.GetComponent<Equippable_Seed>();
        held.Seed = ours;
        ours.Equippable = held;
        var grown = plant.GetComponent<CocaPlant>();
        (grown.SeedDefinition, grown.GrowthTime) = (ours, GrowthHours);
        var pod = Native<StorableItemDefinition>(HeroinId.Pod);
        grown.Harvestable.Product = pod;
        foreach (var one in plant.GetComponentsInChildren<PlantHarvestable>(true)) one.Product = pod;
    }

    /// <summary>On the clipboard, among the seeds a botanist may be told to sow. Every pot has its own copy of the list.</summary>
    public static void Offer()
    {
        if (!Singleton<ManagementUtilities>.InstanceExists || !Il2CppScheduleOne.Registry.ItemExists(HeroinId.Seed)) return;
        var (seeds, ours) = (Singleton<ManagementUtilities>.Instance.Seeds, Native<SeedDefinition>(HeroinId.Seed));
        if (!seeds.Contains(ours)) seeds.Add(ours);
        // Those of the save were there before.
        foreach (var pot in Object.FindObjectsOfType<Pot>())
            if (pot.Configuration?.TryCast<PotConfiguration>()?.Seed?.Options is { } options && !options.Contains(ours)) options.Add(ours);
    }

    /// <summary>What the oven makes of the base.</summary>
    public static void Bake(Il2CppScheduleOne.Product.ProductDefinition heroin)
    {
        if (Native<StorableItemDefinition>(HeroinId.PoppyBase).StationItem.GetComponentInChildren<CookableModule>(true) is { } oven && oven != null) oven.Product = heroin;
    }

    /// <summary>The game would tell the player to cut leaves.</summary>
    [HarmonyPatch(typeof(HarvestPlant), nameof(HarvestPlant.UpdateInstructionText))]
    private static class HarvestPatch
    {
        private static void Postfix(HarvestPlant __instance)
        {
            if (__instance.pot is not { } pot || pot == null || pot.Plant == null || pot.Plant.SeedDefinition?.ID != HeroinId.Seed) return;
            __instance.CurrentInstruction = string.Format(_harvest, __instance.HarvestCount, __instance.HarvestTotal);
        }
    }
}
