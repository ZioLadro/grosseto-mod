using System.Reflection;
using Il2CppScheduleOne.Packaging;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone.ProductManagerApp;
using Il2CppTMPro;
using HarmonyLib;
using MelonLoader;
using S1API.Products;
using UnityEngine;
using UnityEngine.Localization.Components;
using Object = UnityEngine.Object;
using ProductDefinition = Il2CppScheduleOne.Product.ProductDefinition;
using ProductManager = Il2CppScheduleOne.Product.ProductManager;

namespace GrossetoMod.Game;

/// <summary>What the kinds of product of this mod have in common, from their birth to their place on a shelf.</summary>
internal sealed class NewProducts
{
    private const float OthersNeed = 3f;
    /// <summary>The police look at pills and heroin as at this.</summary>
    private const string AsIllegalAs = "meth";

    private static readonly Dictionary<string, (string Text, Color Color)> Titles = new();

    private readonly MelonLogger.Instance _log;
    private readonly List<(string id, float at)> _undiscovered = new();

    public NewProducts(MelonLogger.Instance log) => _log = log;

    public static bool IsOurs(string productId) => HashProducts.IsHash(productId) || Core.Pills.PillId.IsPill(productId) || HeroinProducts.IsHeroin(productId);

    /// <summary>As the game values its own products: a base, and what each effect adds.</summary>
    public static float Price(float plain, IEnumerable<S1API.Properties.Interfaces.PropertyBase> effects)
    {
        var all = Il2CppScheduleOne.DevUtilities.NetworkSingleton<ProductManager>.Instance._allEffects;
        var list = new Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect>();
        foreach (var effect in effects) list.Add(all.First(e => string.Equals(e.ID, effect.ID, StringComparison.OrdinalIgnoreCase)));
        return Mathf.Clamp(Mathf.Round(ProductManager.CalculateProductValue(plain, list)), 1f, Core.Hash.HashFormula.MaxPrice);
    }

    /// <summary>S1API knows only legal and illegal, the game four degrees of it. Saved products come back without.</summary>
    public static void SetLegalStatuses()
    {
        var all = Il2CppScheduleOne.DevUtilities.NetworkSingleton<ProductManager>.Instance.AllProducts;
        for (var i = 0; i < all.Count; i++)
            if (Core.Pills.PillId.IsPill(all[i].ID) || HeroinProducts.IsHeroin(all[i].ID)) SetLegalStatus(all[i]);
    }

    /// <summary>A save keeps the names its products were born with, in whatever language that was. Mixes have the name the player gave them.</summary>
    public static void Rename(Func<string, string?> nameOf)
    {
        var all = Il2CppScheduleOne.DevUtilities.NetworkSingleton<ProductManager>.Instance.AllProducts;
        for (var i = 0; i < all.Count; i++)
            if (nameOf(all[i].ID) is { } name && all[i].Name != name) all[i]._productName = name;
    }

    public static void SetLegalStatus(ProductDefinition product)
    {
        if (Il2CppScheduleOne.Registry.GetItem(AsIllegalAs) is { } model) product.legalStatus = model.legalStatus;
    }

    /// <summary>What to write over the section of a kind in the products app.</summary>
    public static void Title(string kind, string text, Color color) => Titles[kind] = (text, color);

    /// <summary>
    /// S1API treats a product made by a mod as part of every save: loading another one afterwards would write it
    /// there too. It has the right mark for products of one save, but not for mods.
    /// </summary>
    public void KeepInThisSave(string id, bool guest)
    {
        var registry = typeof(CustomProductItemCreator).Assembly.GetType("S1API.Internal.Products.CustomProductDefinitionRegistry");
        var scope = typeof(CustomProductItemCreator).Assembly.GetType("S1API.Internal.Products.CustomProductRegistrationScope");
        var set = registry?.GetMethod("TrySetScope", BindingFlags.Static | BindingFlags.NonPublic);
        try
        {
            if (set != null && scope != null && set.Invoke(null, new[] { id, Enum.Parse(scope, guest ? "NetworkSession" : "Save") }) is true) return;
            _log.Warning($"{id} may also appear in other saves loaded before the game is restarted.");
        }
        catch (Exception e)
        {
            _log.Warning($"{id} may also appear in other saves loaded before the game is restarted: {e.Message}");
        }
    }

    /// <summary>The discovery by the host reaches everybody, but the game ignores products it does not know yet: the others need a moment.</summary>
    public void Discover(CustomProductDefinition product, bool othersToo)
    {
        if (othersToo) _undiscovered.Add((product.ID, Time.unscaledTime + OthersNeed));
        else product.Discover();
    }

    public void Forget() => _undiscovered.Clear();

    public void Update()
    {
        for (var i = _undiscovered.Count - 1; i >= 0; i--)
        {
            if (Time.unscaledTime < _undiscovered[i].at) continue;
            Il2CppScheduleOne.DevUtilities.NetworkSingleton<ProductManager>.Instance.DiscoverProduct(_undiscovered[i].id);
            _undiscovered.RemoveAt(i);
        }
    }

    public static ProductItemInstance? Create(ProductDefinition product, int quantity, int quality)
    {
        var item = product.GetDefaultInstance(quantity)?.TryCast<ProductItemInstance>();
        item?.SetQuality((Il2CppScheduleOne.ItemFramework.EQuality)quality);
        return item;
    }

    /// <summary>The icons of the packages are drawn during the loading, after the inventory has asked for them.</summary>
    public static void RefreshIcons()
    {
        foreach (var slot in Object.FindObjectsOfType<ItemSlotUI>(true))
            if (slot.assignedSlot?.ItemInstance?.TryCast<ProductItemInstance>() is { } product && product.AppliedPackaging != null && IsOurs(product.ID))
                slot.UpdateUI();
    }

    /// <summary>S1API fills the packages in the hand and in the icons, but its patch is not reached for those on a shelf.</summary>
    [HarmonyPatch(typeof(FilledPackaging_StoredItem), nameof(FilledPackaging_StoredItem.InitializeStoredItem))]
    private static class ShelfPatch
    {
        private static void Postfix(FilledPackaging_StoredItem __instance, StorableItemInstance _item)
        {
            if (__instance.Visuals != null && _item?.TryCast<ProductItemInstance>() is { } product && IsOurs(product.ID))
                __instance.Visuals.ApplyVisuals(product);
        }
    }

    /// <summary>
    /// The game's customers have no opinion of these drugs, and it wants to change one it does not find: the error would drop the
    /// connection, also alone. The opinion is there only for that moment, so that their saved tastes stay as they are.
    /// </summary>
    [HarmonyPatch(typeof(Il2CppScheduleOne.Economy.Customer), nameof(Il2CppScheduleOne.Economy.Customer.RpcReader___Server_AdjustAffinity_3036964899))]
    private static class NoOpinionPatch
    {
        private static readonly EDrugType[] Unknown = { EDrugType.MDMA, EDrugType.Heroin };

        private static void Prefix(Il2CppScheduleOne.Economy.Customer __instance, out List<Il2CppScheduleOne.Economy.ProductTypeAffinity> __state)
        {
            __state = new();
            if (__instance.currentAffinityData?.ProductAffinities is not { } tastes) return;
            foreach (var type in Unknown)
            {
                var known = false;
                for (var i = 0; i < tastes.Count && !known; i++) known = tastes[i].DrugType == type;
                if (!known) __state.Add(new Il2CppScheduleOne.Economy.ProductTypeAffinity { DrugType = type });
            }
            foreach (var taste in __state) tastes.Add(taste);
        }

        private static void Finalizer(Il2CppScheduleOne.Economy.Customer __instance, List<Il2CppScheduleOne.Economy.ProductTypeAffinity>? __state)
        {
            if (__state == null) return;
            foreach (var taste in __state) __instance.currentAffinityData.ProductAffinities.Remove(taste);
        }
    }

    /// <summary>
    /// The game's people know how to take four types of product, not these: they eat a pill as they eat a mushroom, without the
    /// mushroom, and take heroin as they take cocaine.
    /// </summary>
    [HarmonyPatch(typeof(Il2CppScheduleOne.NPCs.Behaviour.ConsumeProductBehaviour), nameof(Il2CppScheduleOne.NPCs.Behaviour.ConsumeProductBehaviour.RpcLogic___ConsumeProduct_Client_2622925554))]
    private static class ConsumePatch
    {
        private static void Prefix(ProductItemInstance product, out ProductDefinition? __state)
        {
            __state = product != null && product.Definition?.TryCast<ProductDefinition>() is { DrugType: EDrugType.MDMA or EDrugType.Heroin } ours ? ours : null;
            if (__state != null) __state.DrugTypes[0].DrugType = __state.DrugType == EDrugType.MDMA ? EDrugType.Shrooms : EDrugType.Cocaine;
        }

        private static void Finalizer(Il2CppScheduleOne.NPCs.Behaviour.ConsumeProductBehaviour __instance, ProductDefinition? __state)
        {
            if (__state == null) return;
            var pill = __state.DrugType == EDrugType.Shrooms;
            __state.DrugTypes[0].DrugType = pill ? EDrugType.MDMA : EDrugType.Heroin;
            if (pill) __instance.Npc?.SetEquippable_Return("");
        }
    }

    /// <summary>
    /// The section of the products app is a copy of one of the game's, and the game writes its own title over the title S1API gave it.
    /// </summary>
    [HarmonyPatch(typeof(ProductTypeContainer), nameof(ProductTypeContainer.Start))]
    private static class TitlePatch
    {
        private static void Postfix(ProductTypeContainer __instance)
        {
            var (kind, title) = Titles.FirstOrDefault(t => __instance.gameObject.name.EndsWith(t.Key, StringComparison.OrdinalIgnoreCase));
            if (kind == null) return;
            foreach (var text in __instance.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.gameObject.name != "Title") continue;
                // Or the next change of language would write it again.
                if (text.GetComponent<LocalizeStringEvent>() is { } translation) translation.enabled = false;
                text.text = title.Text;
                text.color = title.Color;
            }
        }
    }
}
