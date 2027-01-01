using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.EntityFramework;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using S1API.Items;
using UnityEngine;
using Grade = S1API.Products.Quality;
using QualityItemDefinition = S1API.Items.Quality.QualityItemDefinition;

namespace GrossetoMod.Game;

/// <summary>
/// The scraps left by the harvest: one for every bud, as good as the plant. Then the sieve makes them ready for the
/// press. Registered even when the hash is switched off, or saves that contain them would refer to an unknown item.
/// </summary>
internal sealed class WeedScraps
{
    /// <summary>Written into save files: never change them.</summary>
    public const string Id = "grossetomod:weedscraps", SiftedId = "grossetomod:siftedscraps";
    /// <summary>Its star that shows the quality and its place on the shelves are copied for our item.</summary>
    private const string Template = "cocaleaf";
    private const int StackLimit = 40;
    private const float WarnSeconds = 20f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private QualityItemDefinition? _definition, _sifted;
    private float _nextWarning;

    public WeedScraps(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
    }

    public bool Registered => _definition != null && _sifted != null;

    /// <summary>Must run after the game's item registry exists and before the save's objects load.</summary>
    public void Register(string moment)
    {
        try
        {
            _definition = Ensure(_definition, Id, "scraps", ScrapModels.Loose);
            _sifted = Ensure(_sifted, SiftedId, "sifted", ScrapModels.Fine);
            _log.Msg($"Weed scraps registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Weed scraps registration failed ({moment}): {e}");
        }
    }

    private QualityItemDefinition Ensure(QualityItemDefinition? known, string id, string texts, Action<GameObject> dress)
    {
        if (known != null)
        {
            ItemManager.EnsureItemRegistered(known);
            return known;
        }
        var leaf = Il2CppScheduleOne.Registry.GetItem(Template).Cast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>();
        var shelf = StationPieces.Remade("stored " + texts, leaf.StoredItem.gameObject, dress);
        var made = S1API.Items.Quality.QualityItemCreator.CloneFrom(Template)
            .WithBasicInfo(id, _texts.Get(texts + ".name"), _texts.Get(texts + ".description"), S1API.Items.ItemCategory.Ingredient)
            .WithIcon(ItemPhotos.Of(id, () => ScrapModels.Heap(id == SiftedId), 1.4f))
            .WithStoredItem(shelf)
            .WithPricing(1f, 0.5f)
            .WithLegalStatus(LegalStatus.Legal)
            .WithStackLimit(StackLimit)
            // What the harvest gives says its own quality: this is what the black market sells.
            .WithDefaultQuality(Grade.Poor)
            .WithoutStationItem()
            .Build();
        Il2CppScheduleOne.Registry.GetItem(id).Cast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>().Equippable =
            StationPieces.Remade("held " + texts, leaf.Equippable.gameObject, dress).GetComponent<Il2CppScheduleOne.Equipping.Equippable>();
        GameApi.KeepLoaded(id);
        return made;
    }

    public void Start()
    {
        HarvestPatch.Harvested = OnHarvested;
        BotanistPatch.Harvested = OnBotanistHarvested;
    }

    public void Stop()
    {
        HarvestPatch.Harvested = null;
        BotanistPatch.Harvested = null;
    }

    public bool Give(int quantity, int quality) => Create(Id, quantity, quality) is { } item && GameApi.TryGiveItem(item);

    public Il2CppScheduleOne.ItemFramework.ItemInstance? Create(string id, int quantity, int quality) =>
        (id == SiftedId ? _sifted : _definition)?.CreateInstance(quantity, (Grade)quality).ToS1();

    /// <summary>Into the container chosen for the harvest, or into the botanist's supplies. What does not fit is lost.</summary>
    private void OnBotanistHarvested(int scraps, EQuality quality, IEnumerable<BuildableItem?> containers)
    {
        foreach (var container in containers)
        {
            var slots = container?.TryCast<ITransitEntity>()?.InputSlots;
            if (slots == null || scraps <= 0) continue;
            var item = Create(Id, 1, (int)quality);
            if (item == null) return;
            var free = new List<(int, bool)>();
            for (var i = 0; i < slots.Count; i++) free.Add(slots[i].IsLocked || slots[i].IsAddLocked ? (0, false) : (slots[i].GetCapacityForItem(item, true), slots[i].ItemInstance == null));
            var shares = ScrapShelf.Share(scraps, free);
            for (var i = 0; i < shares.Length; i++)
            {
                if (shares[i] == 0) continue;
                slots[i].AddItem(Create(Id, shares[i], (int)quality), false);
                scraps -= shares[i];
            }
        }
    }

    private void OnHarvested(EQuality quality)
    {
        if (Give(1, (int)quality) || Time.unscaledTime < _nextWarning) return;
        _nextWarning = Time.unscaledTime + WarnSeconds;
        GameApi.Notify(_texts.Get("scraps.full"));
    }

    /// <summary>
    /// Runs on the PC of whoever cuts the bud. Botanists harvest in another way, see below.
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

    /// <summary>A botanist takes the whole plant at once. Employees are run by the host.</summary>
    [HarmonyPatch(typeof(HarvestPotBehaviour), nameof(HarvestPotBehaviour.OnActionSuccess))]
    private static class BotanistPatch
    {
        public static Action<int, EQuality, IEnumerable<BuildableItem?>>? Harvested;

        private static void Prefix(HarvestPotBehaviour __instance, out (int scraps, EQuality quality)? __state)
        {
            __state = null;
            if (Harvested == null || GameApi.Role == SessionRole.Client) return;
            try
            {
                var product = __instance._pot?.Plant?.TryCast<WeedPlant>()?.GetHarvestedProduct(1)?.TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>();
                if (product != null) __state = (__instance.GetQuantityToHarvest(), product.Quality);
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Grosseto: this harvest gives no scraps: {e}");
            }
        }

        private static void Postfix(HarvestPotBehaviour __instance, (int scraps, EQuality quality)? __state)
        {
            if (__state is not { scraps: > 0 } before) return;
            try
            {
                Harvested?.Invoke(before.scraps, before.quality, new[]
                {
                    __instance._pot?.Configuration?.TryCast<PotConfiguration>()?.Destination?.SelectedObject,
                    __instance._botanistConfiguration?.Supplies?.SelectedObject,
                });
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Grosseto: this harvest gives no scraps: {e}");
            }
        }
    }
}
