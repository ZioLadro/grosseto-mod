using System.Reflection;
using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pills;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.StationFramework;
using MelonLoader;
using S1API.Items;
using S1API.Products;
using S1API.Properties;
using S1API.Properties.Interfaces;
using UnityEngine;
using ItemCategory = S1API.Items.ItemCategory;
using ProductDefinition = Il2CppScheduleOne.Product.ProductDefinition;
using StorableItemDefinition = Il2CppScheduleOne.ItemFramework.StorableItemDefinition;
using ProductManager = Il2CppScheduleOne.Product.ProductManager;

namespace GrossetoMod.Game;

/// <summary>
/// The heroin: a type the game has a name for but no product of. It is made as the game's meth, at the same two stations:
/// chemistry station, then lab oven. So chemists know how already. It is one product, the same in every save, and its mixes.
/// </summary>
internal sealed class HeroinProducts
{
    private const string Owner = "grossetomod", Effect = "sedating";
    /// <summary>The game's own powder: how it is held, taken and put on a shelf is copied.</summary>
    private const string Template = "cocaine";
    private const string LiquidTemplate = "liquidmeth", LumpName = "CocaineRock_LOD1";
    private static readonly string[] Extras = { "chili", "flumedicine" };
    private static readonly string[] Packagings = { "baggie", "jar", "brick" };
    public static readonly Color Brown = new(0.5f, 0.34f, 0.2f);
    private static readonly Color Liquid = new(0.3f, 0.16f, 0.07f, 0.75f), TitleColor = new(0.76f, 0.55f, 0.36f);

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _price, _addictiveness;
    private readonly int _cookMinutes;
    private readonly NewProducts _births;
    private S1API.Items.Quality.QualityItemDefinition? _liquid;
    private ProductKind? _kind;
    private bool _dressed;
    private Sprite? _icon;

    public HeroinProducts(MelonLogger.Instance log, Localizer texts, ModConfig config, NewProducts births) =>
        (_log, _texts, _price, _addictiveness, _cookMinutes, _births) = (log, texts, config.HeroinValue, config.HeroinAddictiveness, config.HeroinCookMinutes, births);

    /// <summary>Whether heroin can be made now.</summary>
    public bool Open { get; set; }

    /// <summary>After the base is there. Before the save is read: a station that is at work looks for its recipe at once.</summary>
    public void Teach() => StationRecipes.Want(new StationRecipeSpec(HeroinId.Liquid, 1, _cookMinutes, Liquid,
        Extras.Select(e => (new[] { e }, 1)).Prepend((BaseGrade.Ids(HeroinId.Base), 1)).ToArray(), () => Open && BaseLeft));

    /// <summary>The base is no longer sold: its recipe is shown only to those who still have some.</summary>
    public bool BaseLeft { get; private set; }

    public void LookForBase()
    {
        if (BaseLeft) return;
        bool In(Il2CppSystem.Collections.Generic.List<ItemSlot>? slots)
        {
            for (var i = 0; slots != null && i < slots.Count; i++)
                if (slots[i].ItemInstance is { } item && BaseGrade.Of(HeroinId.Base, item.ID) != null) return true;
            return false;
        }
        BaseLeft = PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.InstanceExists && BaseGrade.Ids(HeroinId.Base).Any(id => PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance.GetAmountOfItem(id) > 0)
            || UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.Storage.StorageEntity>().Any(s => In(s.ItemSlots))
            || UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.ObjectScripts.ChemistryStation>().Any(s => In(s.ItemSlots));
    }

    public void ForgetBase() => BaseLeft = false;

    /// <summary>Also the mixes, that S1API names after our mod as those of the hash.</summary>
    public static bool IsHeroin(string productId) => HeroinId.IsPlain(productId)
        || HeroinId.IsMix(productId) && Il2CppScheduleOne.Registry.ItemExists(productId)
        && Il2CppScheduleOne.Registry.GetItem(productId)?.TryCast<ProductDefinition>()?.DrugType == EDrugType.Heroin;

    private static ProductKind Kind() => new ProductKindBuilder(HeroinId.Kind).WithCompatibilityDrugType(DrugType.Heroin).Build();

    /// <summary>Before any save is read, also with the heroin switched off: saved products need their kind and their look.</summary>
    public void Prepare(string moment)
    {
        try
        {
            var kind = _kind ??= Kind();
            var icon = _icon ??= Portrait.Lumps(Brown);
            if (!_dressed)
            {
                _dressed = true;
                Dress(kind, icon);
            }
            RegisterLiquid();
            _log.Msg($"{HeroinId.Liquid} registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"The heroin will look wrong, or cannot be made: {e}");
        }
    }

    private void Dress(ProductKind kind, Sprite icon)
    {
        var title = _texts.Get("heroin.kind");
        NewProducts.Title(HeroinId.Kind, title, TitleColor);
        new ProductKindMetadataBuilder(kind).WithDisplayName(title).WithColor(TitleColor).WithIcon(icon).WithSortOrder(120).WithProductManagerVisibility().Build();
        // In the game's mixing station, with the table of the meth: the game has none for this type.
        new ProductMixingProfileBuilder(kind).WithMixerMap(ProductMixingMap.Methamphetamine).WithOutputFactory(Mixed).WithOutputFactoryCompatibility(HeroinId.Kind, 1).Build();
        ProductPresentationProfileRegistry.RegisterForProductKind(Owner, kind, new ProductPresentationProfileBuilder()
            .WithLooseVisual(Lump).WithFunctionalProductConvexMeshColliders().WithIcon(() => icon).Build());
        static ProductPresentationTransform At(float x, float y, float z, float turn, float size) => new(new Vector3(x, y, z), new Vector3(0f, turn, 0f), Vector3.one * size);
        ProductPackagingContentProfileRegistry.RegisterForProductKind(Owner, HeroinId.Kind, "baggie", new ProductPackagingContentProfileBuilder().WithContent(Lump).AddPlacements(At(-0.008f, 0.012f, 0.008f, 30f, 2f), At(0.01f, 0.014f, -0.004f, 150f, 2f), At(-0.002f, 0.016f, -0.014f, 260f, 1.7f)).Build());
        ProductPackagingContentProfileRegistry.RegisterForProductKind(Owner, HeroinId.Kind, "jar", new ProductPackagingContentProfileBuilder().WithContent(Lump)
            .AddPlacements(At(-0.014f, 0.015f, 0.006f, 20f, 2f), At(0.015f, 0.015f, 0.004f, 80f, 2f), At(0.001f, 0.018f, -0.016f, 140f, 2f), At(0.006f, 0.036f, 0.006f, 200f, 2f), At(-0.006f, 0.05f, -0.004f, 300f, 2f)).Build());
        ProductPackagingContentProfileRegistry.RegisterForProductKind(Owner, HeroinId.Kind, "brick", new ProductPackagingContentProfileBuilder()
            .WithNativeFilledVisualScaffold(ProductPackagingVisualTemplate.Cocaine, copy =>
                {
                    foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = Lump().GetComponentInChildren<MeshRenderer>().sharedMaterial;
                },
                // Slightly larger: the game's brick stays visible underneath.
                new ProductPresentationTransform(Vector3.zero, Vector3.zero, Vector3.one * 1.05f)).Build());
    }

    private static T Native<T>(string id) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase => Il2CppScheduleOne.Registry.GetItem(id).Cast<T>();

    /// <summary>The game's lump of cocaine, brown.</summary>
    private static GameObject Lump()
    {
        var lump = Native<StorableItemDefinition>(Template).StationItem.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == LumpName);
        return StationPieces.Shape("heroin", lump.sharedMesh, lump.GetComponent<MeshRenderer>().sharedMaterial, Brown, lump.transform.lossyScale.x);
    }

    private static CookableModule? Oven(StationItem item) => item.GetComponentsInChildren<CookableModule>(true).FirstOrDefault();

    private void RegisterLiquid()
    {
        if (_liquid != null) ItemManager.EnsureItemRegistered(_liquid);
        else
        {
            var source = Native<StorableItemDefinition>(LiquidTemplate);
            var shard = StationPieces.Shard("heroin", Oven(source.StationItem)!.ProductShardPrefab.gameObject, Brown).GetComponent<Rigidbody>();
            _liquid = S1API.Items.Quality.QualityItemCreator.CloneFrom(LiquidTemplate)
                .WithBasicInfo(HeroinId.Liquid, _texts.Get("liquidheroin.name"), _texts.Get("liquidheroin.description"), ItemCategory.Ingredient)
                .WithIcon(Portrait.Flask(new Color(Liquid.r, Liquid.g, Liquid.b)))
                .WithLegalStatus(LegalStatus.Illegal)
                .WithStoredItem(StationPieces.PlainBeaker("heroin on a shelf", source.StoredItem.gameObject, Liquid))
                .WithStationItem(StationPieces.Beaker("heroin", source.StationItem.gameObject, Liquid, Brown, shard))
                .WithRequiredRank(null)
                .Build();
        }
        GameApi.KeepLoaded(HeroinId.Liquid);
        var (ours, theirs) = (Native<StorableItemDefinition>(HeroinId.Liquid), Native<StorableItemDefinition>(LiquidTemplate));
        ours.legalStatus = theirs.legalStatus;
        if (theirs.Equippable != null) ours.Equippable = StationPieces.PlainBeaker("heroin in the hand", theirs.Equippable.gameObject, Liquid).GetComponent<Il2CppScheduleOne.Equipping.Equippable>();
    }

    /// <summary>The product itself, on every PC and in every save: from here on the two stations know what to do.</summary>
    public void Create()
    {
        if (_kind == null || _liquid == null) return;
        if (!Il2CppScheduleOne.Registry.ItemExists(HeroinId.Plain))
        {
            var effect = typeof(Property).GetFields(BindingFlags.Static | BindingFlags.Public).Select(f => f.GetValue(null)).OfType<PropertyBase>().First(p => p.ID == Effect);
            var product = CustomProductItemCreator.CreateBuilder(HeroinId.Plain, _kind)
                .WithName(_texts.Get("heroin.name"))
                .WithDescription(_texts.Get("heroin.description"))
                .WithProductPrice(NewProducts.Price(_price, new[] { effect }))
                .WithProperties(effect)
                .WithLegalStatus(LegalStatus.Illegal)
                .WithBaseAddictiveness(_addictiveness)
                .WithDefaultQuality(Quality.Standard)
                .WithValidPackaging(Packagings.Select(p => ProductPopulator.GetPackaging(p) ?? throw new InvalidOperationException($"no packaging {p}")).ToArray())
                .WithRepresentationsFrom(ItemManager.GetDefinition(Template) as S1API.Products.ProductDefinition ?? throw new InvalidOperationException($"no {Template}"))
                .Build();
            _births.KeepInThisSave(HeroinId.Plain, GameApi.Role == SessionRole.Client);
            _log.Msg($"New product: {product.Name} ({HeroinId.Plain}), ${product.MarketValue}");
        }
        var plain = Native<ProductDefinition>(HeroinId.Plain);
        NewProducts.SetLegalStatus(plain);
        if (Oven(Native<StorableItemDefinition>(HeroinId.Liquid).StationItem) is { } oven) oven.Product = plain;
        PoppyItems.Bake(plain);
    }

    /// <summary>For the product of a save.</summary>
    public string? NameOf(string productId) => productId == HeroinId.Plain ? _texts.Get("heroin.name") : null;

    /// <summary>It appears in the products app when somebody has it in their pocket.</summary>
    public void Discover()
    {
        if (!PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.InstanceExists || !Il2CppScheduleOne.Registry.ItemExists(HeroinId.Plain)) return;
        var plain = Native<ProductDefinition>(HeroinId.Plain);
        if (ProductManager.DiscoveredProducts.Contains(plain) || PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance.GetAmountOfItem(HeroinId.Plain) == 0) return;
        NetworkSingleton<ProductManager>.Instance.DiscoverProduct(HeroinId.Plain);
        _log.Msg("Heroin discovered");
    }

    /// <summary>Runs on every PC: only from what is the same on all of them, so not from the settings.</summary>
    private static ProductMixingOutputDefinition Mixed(ProductMixingOutput mix)
    {
        const float Scale = 100f;
        var source = Native<ProductDefinition>(mix.SourceProductId);
        var price = HashFormula.MixedPrice(mix.SourcePrice, ProductManager.CalculateProductValue(Scale, source.Properties), mix.CalculateNativeValue(Scale));
        return new ProductMixingOutputDefinition(mix.MixName, Kind(), price);
    }

    /// <summary>The game mixes heroin with its table of the meth: it has none for this type, and would stop with an error.</summary>
    [HarmonyPatch(typeof(Il2CppScheduleOne.Effects.EffectMixCalculator), nameof(Il2CppScheduleOne.Effects.EffectMixCalculator.MixProperties))]
    private static class MixTablePatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ref EDrugType drugType)
        {
            if (drugType == EDrugType.Heroin) drugType = EDrugType.Methamphetamine;
        }
    }

    /// <summary>S1API wants a product and its table to be of the same type, and gives that type to the mix.</summary>
    private static bool _mixing;

    [HarmonyPatch(typeof(ProductManager), nameof(ProductManager.RpcLogic___FinishAndNameMix_4237212381))]
    private static class MixPatch
    {
        /// <summary>S1API writes down the legal status of the source, but reads back only its own two: the mix would be gone after the next load.</summary>
        [HarmonyPriority(Priority.First)]
        private static void Prefix(string productID)
        {
            _mixing = IsHeroin(productID);
            if (_mixing) Native<ProductDefinition>(productID).legalStatus = Il2CppScheduleOne.Core.Items.Framework.ELegalStatus.ControlledSubstance;
        }

        private static void Finalizer()
        {
            if (_mixing) NewProducts.SetLegalStatuses();
            _mixing = false;
        }
    }

    [HarmonyPatch]
    private static class MixTypePatch
    {
        private static MethodBase? _place;
        private static bool Prepare() => (_place ??= AccessTools.Method(AccessTools.TypeByName("S1API.Internal.Products.ProductMixingMapContract"), "GetNativeDrugType")) != null;
        private static MethodBase TargetMethod() => _place!;
        private static void Postfix(ref DrugType __result)
        {
            if (_mixing) __result = DrugType.Heroin;
        }
    }
}
