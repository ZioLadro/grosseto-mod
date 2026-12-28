using System.Reflection;
using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.Packaging;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone.ProductManagerApp;
using Il2CppTMPro;
using MelonLoader;
using S1API.Items;
using S1API.Products;
using UnityEngine;
using UnityEngine.Localization.Components;
using Object = UnityEngine.Object;
using ProductDefinition = Il2CppScheduleOne.Product.ProductDefinition;
using ProductManager = Il2CppScheduleOne.Product.ProductManager;
using WeedDefinition = Il2CppScheduleOne.Product.WeedDefinition;

namespace GrossetoMod.Game;

/// <summary>
/// The hash of each variety of weed, the player's mixes included. A product is born the first time it is made.
/// S1API writes it in the save (Modded/CustomProducts.json) and brings it back before the game reads its items:
/// from its own data, because the mixes do not exist yet at that moment. So we give it no restoring code of
/// ours, and a player who joins gets the products of the save from the host.
/// </summary>
internal sealed class HashProducts
{
    private const string Owner = "grossetomod";
    /// <summary>The game's own weed: its places on the shelves, in the hand and on the packaging station are copied.</summary>
    private const string Template = "ogkush";
    private static readonly Color Color = new(0.72f, 0.46f, 0.22f);
    private static readonly string[] Packagings = { "baggie", "jar", "brick" };

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly double _multiplier;
    private ProductKind? _kind;
    private bool _dressed;
    private GameObject? _piece;
    private Material? _material;
    private Sprite? _icon;
    private static string _title = "";
    private readonly List<(string id, float at)> _undiscovered = new();

    public HashProducts(MelonLogger.Instance log, Localizer texts, double multiplier)
    {
        _log = log;
        _texts = texts;
        _multiplier = multiplier;
    }

    /// <summary>Before any save is read, also with the hash switched off: saved products need their kind and their look.</summary>
    public void Prepare()
    {
        try
        {
            _kind ??= new ProductKindBuilder(HashId.Kind).WithCompatibilityDrugType(DrugType.Marijuana).Build();
            if (_dressed) return;
            _dressed = true;
            _icon = Portrait.Hash();
            _title = _texts.Get("hash.kind");
            new ProductKindMetadataBuilder(_kind)
                .WithDisplayName(_title)
                .WithColor(Color)
                .WithIcon(_icon)
                .WithSortOrder(100)
                .WithProductManagerVisibility()
                .Build();
            // In the game's mixing station: same effects as the weed would get.
            new ProductMixingProfileBuilder(_kind).WithMixerMap(ProductMixingMap.Marijuana).WithOutputFactory(Mixed).WithOutputFactoryCompatibility(HashId.Kind, 1).Build();
            ProductPresentationProfileRegistry.RegisterForProductKind(Owner, _kind, new ProductPresentationProfileBuilder()
                .WithLooseVisual(Piece)
                .WithFunctionalProductConvexMeshColliders()
                .WithIcon(() => _icon)
                .Build());
            ProductPackagingContentProfileRegistry.RegisterForProductKind(Owner, HashId.Kind, "baggie", new ProductPackagingContentProfileBuilder()
                .WithContent(Piece).AddPlacement(new ProductPresentationTransform(new Vector3(0f, 0.012f, 0f), Vector3.zero, Vector3.one * 1.4f)).Build());
            ProductPackagingContentProfileRegistry.RegisterForProductKind(Owner, HashId.Kind, "jar", new ProductPackagingContentProfileBuilder()
                .WithContent(Piece)
                .AddPlacements(Enumerable.Range(0, 5).Select(i => At(0f, 0.012f + i * 0.015f, 0f, i * 50f)).ToArray())
                .Build());
            ProductPackagingContentProfileRegistry.RegisterForProductKind(Owner, HashId.Kind, "brick", new ProductPackagingContentProfileBuilder()
                .WithNativeFilledVisualScaffold(ProductPackagingVisualTemplate.Marijuana, Brown,
                    // Slightly larger: the weed brick stays visible underneath.
                    new ProductPresentationTransform(Vector3.zero, Vector3.zero, Vector3.one * 1.05f))
                .Build());
        }
        catch (Exception e)
        {
            _log.Error($"The hash will look like weed, or cannot be made: {e}");
        }
    }

    /// <summary>The host has made a new kind of hash: the weed and the price.</summary>
    public event Action<string, int>? Made;

    /// <summary>The hash of a variety, if it already exists on this PC.</summary>
    public ProductDefinition? Known(string weedId) =>
        WeedAndEffects(weedId) is var (weed, effects) ? Il2CppScheduleOne.Registry.GetItem(HashId.For(weed.ID, effects))?.TryCast<ProductDefinition>() : null;

    private static (WeedDefinition weed, List<string> effects)? WeedAndEffects(string weedId)
    {
        var weed = Il2CppScheduleOne.Registry.GetItem(weedId)?.TryCast<WeedDefinition>();
        if (weed == null) return null;
        var effects = new List<string>();
        for (var i = 0; i < weed.Properties.Count; i++) effects.Add(weed.Properties[i].ID);
        return (weed, effects);
    }

    /// <summary>The hash of a variety, created and shown in the products app the first time. Null if it cannot be made.</summary>
    /// <param name="hostPrice">On the PC of a player who is not the host: the price the host has given it.</param>
    /// <param name="othersToo">Other players must create it as well, before the game tells them about it.</param>
    public ProductDefinition? For(string weedId, int? hostPrice = null, bool othersToo = false)
    {
        if (_kind == null || WeedAndEffects(weedId) is not var (weed, effects)) return null;
        var id = HashId.For(weed.ID, effects);
        if (Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<ProductDefinition>() is { } existing) return existing;
        try
        {
            var product = CustomProductItemCreator.CreateBuilder(id, _kind)
                .WithName("Hash " + weed.Name)
                .WithDescription(_texts.Get("hash.description", weed.Name))
                .WithProductPrice(hostPrice ?? HashFormula.Price(weed.MarketValue, _multiplier))
                .WithProperties((ItemManager.GetDefinition(weed.ID) as S1API.Products.ProductDefinition ?? throw new InvalidOperationException("not a product")).Properties.ToArray())
                .WithLegalStatus(LegalStatus.Illegal)
                .WithBaseAddictiveness(weed.BaseAddictiveness)
                .WithDefaultQuality(Quality.Standard)
                .WithValidPackaging(Packagings.Select(p => ProductPopulator.GetPackaging(p) ?? throw new InvalidOperationException($"no packaging {p}")).ToArray())
                .WithRepresentationsFrom(ItemManager.GetDefinition(Template) as S1API.Products.ProductDefinition ?? throw new InvalidOperationException($"no {Template}"))
                .Build();
            KeepInThisSave(id, hostPrice != null);
            // The host's discovery reaches everybody, but the game ignores products it does not know yet.
            if (hostPrice == null)
            {
                Made?.Invoke(weed.ID, (int)product.MarketValue);
                if (othersToo) _undiscovered.Add((id, Time.unscaledTime + 3f));
                else product.Discover();
            }
            _log.Msg($"New product: {product.Name} ({id}), ${product.MarketValue} from weed at ${weed.MarketValue}, effects: {string.Join(", ", effects)}");
            return product.ToS1();
        }
        catch (Exception e)
        {
            _log.Error($"No hash from {weedId}: {e}");
            return null;
        }
    }

    public void Forget() => _undiscovered.Clear();

    public void Update()
    {
        for (var i = _undiscovered.Count - 1; i >= 0; i--)
        {
            if (Time.unscaledTime < _undiscovered[i].at) continue;
            Il2CppScheduleOne.DevUtilities.NetworkSingleton<Il2CppScheduleOne.Product.ProductManager>.Instance.DiscoverProduct(_undiscovered[i].id);
            _undiscovered.RemoveAt(i);
        }
    }

    public static ProductItemInstance? Create(ProductDefinition hash, int quantity, int quality)
    {
        var item = hash.GetDefaultInstance(quantity)?.TryCast<ProductItemInstance>();
        item?.SetQuality((Il2CppScheduleOne.ItemFramework.EQuality)quality);
        return item;
    }

    /// <summary>
    /// S1API treats a product made by a mod as part of every save: loading another one afterwards would write it
    /// there too. It has the right mark for products of one save, but not for mods.
    /// </summary>
    private void KeepInThisSave(string id, bool guest)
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

    /// <summary>The icons of the packages are drawn during the loading, after the inventory has asked for them.</summary>
    public static void RefreshIcons()
    {
        foreach (var slot in Object.FindObjectsOfType<ItemSlotUI>(true))
            if (slot.assignedSlot?.ItemInstance?.TryCast<ProductItemInstance>() is { } product && product.AppliedPackaging != null && IsHash(product.ID))
                slot.UpdateUI();
    }

    /// <summary>Also the mixes, that S1API names after our mod.</summary>
    public static bool IsHash(string productId) =>
        productId.StartsWith(HashId.Kind + "/", StringComparison.OrdinalIgnoreCase) || productId.StartsWith(Owner + ":mix/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Runs on every PC: only from what is the same on all of them, so not from the settings.</summary>
    private static ProductMixingOutputDefinition Mixed(ProductMixingOutput mix)
    {
        var source = Il2CppScheduleOne.Registry.GetItem(mix.SourceProductId).Cast<ProductDefinition>();
        var weedBase = Il2CppScheduleOne.Registry.GetItem(Template).Cast<ProductDefinition>().BasePrice;
        var price = HashFormula.MixedPrice(mix.SourcePrice, ProductManager.CalculateProductValue(weedBase, source.Properties), mix.CalculateNativeValue(weedBase));
        return new ProductMixingOutputDefinition(mix.MixName, new ProductKindBuilder(HashId.Kind).WithCompatibilityDrugType(DrugType.Marijuana).Build(), price);
    }

    /// <summary>
    /// The game recognizes the result of a mix by its drug type and effects. Hash counts as weed, so without this
    /// a mixed hash would come out as the weed with the same effects, or the other way round.
    /// </summary>
    private static bool? _mixingHash;

    [HarmonyPatch(typeof(Il2CppScheduleOne.ObjectScripts.MixOperation), nameof(Il2CppScheduleOne.ObjectScripts.MixOperation.IsOutputKnown))]
    private static class MixPatch
    {
        private static void Prefix(Il2CppScheduleOne.ObjectScripts.MixOperation __instance) => _mixingHash = IsHash(__instance.ProductID);
        private static void Finalizer() => _mixingHash = null;
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.UI.Stations.MixingStationInterface), nameof(Il2CppScheduleOne.UI.Stations.MixingStationInterface.UpdatePreview))]
    private static class PreviewPatch
    {
        private static void Prefix(Il2CppScheduleOne.UI.Stations.MixingStationInterface __instance) =>
            _mixingHash = __instance.Station?.ProductSlot?.ItemInstance is { } item ? IsHash(item.ID) : null;
        private static void Finalizer() => _mixingHash = null;
    }

    [HarmonyPatch(typeof(ProductManager), nameof(ProductManager.GetKnownProduct))]
    private static class KnownProductPatch
    {
        private static void Postfix(ProductManager __instance, Il2CppScheduleOne.Product.EDrugType type, Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect> properties, ref ProductDefinition __result)
        {
            if (_mixingHash is not { } hash || __result == null || IsHash(__result.ID) == hash) return;
            __result = null!;
            for (var i = 0; i < __instance.AllProducts.Count; i++)
            {
                var product = __instance.AllProducts[i];
                if (product.DrugType != type || IsHash(product.ID) != hash || !SameEffects(product.Properties, properties)) continue;
                __result = product;
                return;
            }
        }

        private static bool SameEffects(Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect> a, Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect> b)
        {
            if (a.Count != b.Count) return false;
            for (var i = 0; i < a.Count; i++)
            {
                var found = false;
                for (var j = 0; j < b.Count && !found; j++) found = a[i].ID == b[j].ID;
                if (!found) return false;
            }
            return true;
        }
    }

    private static ProductPresentationTransform At(float x, float y, float z, float turn) =>
        new(new Vector3(x, y, z), new Vector3(0f, turn, 0f), Vector3.one);

    /// <summary>A small pressed slab with blunt edges, about five centimetres long.</summary>
    private GameObject Piece()
    {
        if (_piece != null) return _piece;
        var far = new GameObject("GrossetoHashModels");
        Object.DontDestroyOnLoad(far);
        far.transform.position = new Vector3(0f, -500f, 0f);
        _piece = new GameObject("GrossetoHash");
        _piece.transform.SetParent(far.transform, false);
        _piece.AddComponent<MeshFilter>().sharedMesh = LoftMesh.Build(new Ring(-0.025f, 0f, 0.013f, 0.004f), new Ring(-0.022f, 0f, 0.017f, 0.0065f),
            new Ring(0.022f, 0f, 0.017f, 0.0065f), new Ring(0.025f, 0f, 0.013f, 0.004f));
        _piece.AddComponent<MeshRenderer>().sharedMaterial = Paste();
        return _piece;
    }

    private Material Paste()
    {
        if (_material != null) return _material;
        _material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
        _material.SetColor("_BaseColor", new Color(0.33f, 0.2f, 0.09f));
        _material.SetFloat("_Smoothness", 0.25f);
        return _material;
    }

    /// <summary>On our copy of the weed brick, never on the game's own.</summary>
    private void Brown(GameObject copy)
    {
        foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = Paste();
    }

    /// <summary>S1API fills the packages in the hand and in the icons, but its patch is not reached for those on a shelf.</summary>
    [HarmonyPatch(typeof(FilledPackaging_StoredItem), nameof(FilledPackaging_StoredItem.InitializeStoredItem))]
    private static class ShelfPatch
    {
        private static void Postfix(FilledPackaging_StoredItem __instance, StorableItemInstance _item)
        {
            if (__instance.Visuals != null && _item?.TryCast<ProductItemInstance>() is { } product && IsHash(product.ID))
                __instance.Visuals.ApplyVisuals(product);
        }
    }

    /// <summary>
    /// The section of the products app is a copy of the weed's, and the game writes "Weed" over the title S1API gave it.
    /// </summary>
    [HarmonyPatch(typeof(ProductTypeContainer), nameof(ProductTypeContainer.Start))]
    private static class TitlePatch
    {
        private static void Postfix(ProductTypeContainer __instance)
        {
            if (_title.Length == 0 || !__instance.gameObject.name.EndsWith(HashId.Kind, StringComparison.OrdinalIgnoreCase)) return;
            foreach (var text in __instance.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.gameObject.name != "Title") continue;
                // Or the next change of language would write "Weed" again.
                if (text.GetComponent<LocalizeStringEvent>() is { } translation) translation.enabled = false;
                text.text = _title;
                text.color = Color;
            }
        }
    }
}
