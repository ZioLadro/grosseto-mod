using System.Reflection;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Pills;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Product;
using MelonLoader;
using S1API.Items;
using S1API.Products;
using S1API.Properties;
using S1API.Properties.Interfaces;
using UnityEngine;
using ProductDefinition = Il2CppScheduleOne.Product.ProductDefinition;
using ProductManager = Il2CppScheduleOne.Product.ProductManager;

namespace GrossetoMod.Game;

/// <summary>
/// The pills: one product for every color, stamp and ingredient that somebody has pressed. The type is the MDMA the game
/// already has a name for but no product of. Saved and brought back by S1API, as the hash is.
/// </summary>
internal sealed class PillProducts
{
    private const string Owner = "grossetomod", Always = "euphoric";
    /// <summary>The game's own product that is eaten: how it is held, eaten and put on a shelf is copied.</summary>
    private const string Template = "shroom";
    /// <summary>The police look at a pill as at this.</summary>
    private const string AsIllegalAs = "meth";
    private const float Addictiveness = 0.3f;
    private static readonly Color Color = new(0.93f, 0.52f, 0.66f);
    private static readonly string[] Packagings = { "baggie", "jar", "brick" };
    private static readonly Dictionary<PillLook, Sprite> Icons = new();
    private static readonly HashSet<string> Dressed = new(StringComparer.OrdinalIgnoreCase);

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _price;
    private readonly NewProducts _births;
    private readonly Dictionary<string, PropertyBase> _effects = new(StringComparer.OrdinalIgnoreCase);
    private ProductKind? _kind;
    private bool _prepared;

    public PillProducts(MelonLogger.Instance log, Localizer texts, float price, NewProducts births) => (_log, _texts, _price, _births) = (log, texts, price, births);

    /// <summary>The host has made a new kind of pill, at this price.</summary>
    public event Action<PillLook, string, int>? Made;

    public static Sprite Icon(PillLook look)
    {
        if (!Icons.TryGetValue(look, out var icon) || icon == null) Icons[look] = icon = Portrait.Pill(look);
        return icon;
    }

    /// <summary>Before any save is read, also with the pills switched off: saved products need their kind and their look.</summary>
    public void Prepare()
    {
        try
        {
            _kind ??= new ProductKindBuilder(PillId.Kind).WithCompatibilityDrugType(DrugType.MDMA).Build();
            if (!_prepared)
            {
                _prepared = true;
                foreach (var field in typeof(Property).GetFields(BindingFlags.Static | BindingFlags.Public))
                    if (field.GetValue(null) is PropertyBase effect) _effects[effect.ID] = effect;
                new ProductKindMetadataBuilder(_kind)
                    .WithDisplayName(_texts.Get("pill.kind"))
                    .WithColor(Color)
                    .WithIcon(Icon(PillLook.First))
                    .WithSortOrder(110)
                    .WithProductManagerVisibility()
                    .Build();
                NewProducts.Title(PillId.Kind, _texts.Get("pill.kind"), Color);
                ProductPresentationProfileRegistry.RegisterForProductKind(Owner, _kind, Look(PillLook.First));
                foreach (var packaging in Packagings) ProductPackagingContentProfileRegistry.RegisterForProductKind(Owner, PillId.Kind, packaging, Content(PillLook.First, packaging));
            }
        }
        catch (Exception e)
        {
            _log.Error($"The pills will all look the same, or cannot be made: {e}");
        }
    }

    /// <summary>
    /// The look of one product, just before S1API builds it: read from a save, received from the host or new. Not for all the
    /// possible ones beforehand, because S1API draws an icon of every package it knows of before it lets the game start.
    /// </summary>
    private static void Dress(string id)
    {
        if (PillId.LookOf(id) is not { } look || !Dressed.Add(id)) return;
        ProductPresentationProfileRegistry.RegisterForProduct(Owner, id, Look(look));
        foreach (var packaging in Packagings) ProductPackagingContentProfileRegistry.Register(Owner, id, packaging, Content(look, packaging));
    }

    /// <summary>S1API has two ways to a product, one for the new ones and one for those read from a save or received: they meet here.</summary>
    [HarmonyPatch]
    private static class BirthPatch
    {
        private static MethodBase? _place;

        private static bool Prepare() => (_place ??= AccessTools.GetDeclaredMethods(AccessTools.TypeByName("S1API.Internal.Products.CustomProductDefinitionRegistry"))
            .Where(m => m.Name == "Register" && m.GetParameters().Any(p => p.Name == "productId")).MaxBy(m => m.GetParameters().Length)) != null;

        private static MethodBase TargetMethod() => _place!;

        private static void Prefix(string productId)
        {
            try
            {
                Dress(productId);
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Grosseto: {productId} will look like another pill: {e}");
            }
        }
    }

    private static ProductPresentationProfile Look(PillLook look) => new ProductPresentationProfileBuilder()
        .WithLooseVisual(() => PillModels.Piece(look))
        .WithFunctionalProductConvexMeshColliders()
        .WithIcon(() => Icon(look))
        .Build();

    private static ProductPackagingContentProfile Content(PillLook look, string packaging)
    {
        static ProductPresentationTransform At(float x, float y, float z, float tilt, float turn, float size) => new(new Vector3(x, y, z), new Vector3(tilt, turn, 0f), Vector3.one * size);
        var content = new ProductPackagingContentProfileBuilder();
        return (packaging switch
        {
            "baggie" => content.WithContent(() => PillModels.Piece(look)).AddPlacement(At(0f, 0.012f, 0f, 90f, 0f, 2.2f)),
            "jar" => content.WithContent(() => PillModels.Piece(look))
                .AddPlacements(At(-0.014f, 0.01f, 0.006f, 8f, 20f, 1.3f), At(0.016f, 0.01f, 0.004f, -10f, 80f, 1.3f), At(0.001f, 0.013f, -0.017f, 14f, 140f, 1.3f),
                    At(0.006f, 0.023f, 0.008f, -12f, 200f, 1.3f), At(-0.006f, 0.031f, -0.006f, 10f, 300f, 1.3f)),
            _ => content.WithNativeFilledVisualScaffold(ProductPackagingVisualTemplate.Cocaine, copy => Tint(copy, look),
                // Slightly larger: the game's brick stays visible underneath.
                new ProductPresentationTransform(Vector3.zero, Vector3.zero, Vector3.one * 1.05f)),
        }).Build();
    }

    /// <summary>On our copy of the brick, never on the game's own.</summary>
    private static void Tint(GameObject copy, PillLook look)
    {
        foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = PillModels.Plain(look);
    }

    /// <summary>A pill, if it already exists on this PC.</summary>
    public static ProductDefinition? Known(PillLook look, string ingredient) =>
        Il2CppScheduleOne.Registry.ItemExists(PillId.For(look, ingredient)) ? Il2CppScheduleOne.Registry.GetItem(PillId.For(look, ingredient))?.TryCast<ProductDefinition>() : null;

    /// <summary>What an ingredient of the game does to those who take it. Null if it cannot go into a pill.</summary>
    private List<PropertyBase>? EffectsOf(string ingredient)
    {
        var effects = new List<PropertyBase> { _effects[Always] };
        if (ingredient.Length == 0) return effects;
        var item = Il2CppScheduleOne.Registry.GetItem(ingredient)?.TryCast<PropertyItemDefinition>();
        if (item == null) return null;
        for (var i = 0; i < item.Properties.Count; i++)
        {
            if (!_effects.TryGetValue(item.Properties[i].ID, out var effect)) return null;
            if (!effects.Contains(effect)) effects.Add(effect);
        }
        return effects;
    }

    public string NameOf(PillLook look) => _texts.Get("pill.name", _texts.Get("pill.color." + look.Color), _texts.Get("pill.stamp." + look.Stamp));

    public bool CanTake(string ingredient) => EffectsOf(ingredient) != null;

    /// <summary>A pill, created and shown in the products app the first time. Null if it cannot be made.</summary>
    /// <param name="hostPrice">On the PC of a player who is not the host: the price the host has given it.</param>
    /// <param name="othersToo">Other players must create it as well, before the game tells them about it.</param>
    public ProductDefinition? For(PillLook look, string ingredient, int? hostPrice = null, bool othersToo = false)
    {
        if (Known(look, ingredient) is { } existing) return existing;
        if (_kind == null || !look.Exists) return null;
        var id = PillId.For(look, ingredient);
        try
        {
            if (EffectsOf(ingredient) is not { } effects) throw new InvalidOperationException($"unknown effects of {ingredient}");
            var name = NameOf(look);
            if (ingredient.Length > 0) name += " + " + Il2CppScheduleOne.Registry.GetItem(ingredient).Name;
            var product = CustomProductItemCreator.CreateBuilder(id, _kind)
                .WithName(name)
                .WithDescription(_texts.Get("pill.description"))
                .WithProductPrice(hostPrice ?? Price(effects))
                .WithProperties(effects.ToArray())
                .WithLegalStatus(LegalStatus.Illegal)
                .WithBaseAddictiveness(Addictiveness)
                .WithDefaultQuality(Quality.Standard)
                .WithValidPackaging(Packagings.Select(p => ProductPopulator.GetPackaging(p) ?? throw new InvalidOperationException($"no packaging {p}")).ToArray())
                .WithRepresentationsFrom(ItemManager.GetDefinition(Template) as S1API.Products.ProductDefinition ?? throw new InvalidOperationException($"no {Template}"))
                .Build();
            _births.KeepInThisSave(id, hostPrice != null);
            SetLegalStatus(product.ToS1());
            if (hostPrice == null)
            {
                Made?.Invoke(look, ingredient, (int)product.MarketValue);
                _births.Discover(product, othersToo);
            }
            _log.Msg($"New product: {product.Name} ({id}), ${product.MarketValue}, effects: {string.Join(", ", effects.Select(e => e.ID))}");
            return product.ToS1();
        }
        catch (Exception e)
        {
            _log.Error($"No pill {id}: {e}");
            return null;
        }
    }

    /// <summary>As the game values its own products: a base, and what each effect adds.</summary>
    private float Price(IEnumerable<PropertyBase> effects)
    {
        var all = NetworkSingleton<ProductManager>.Instance._allEffects;
        var list = new Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Effects.Effect>();
        foreach (var effect in effects) list.Add(all.First(e => string.Equals(e.ID, effect.ID, StringComparison.OrdinalIgnoreCase)));
        return Mathf.Clamp(Mathf.Round(ProductManager.CalculateProductValue(_price, list)), 1f, Core.Hash.HashFormula.MaxPrice);
    }

    /// <summary>S1API knows only legal and illegal, the game four degrees of it. Saved products come back without.</summary>
    public static void SetLegalStatuses()
    {
        var all = NetworkSingleton<ProductManager>.Instance.AllProducts;
        for (var i = 0; i < all.Count; i++)
            if (PillId.IsPill(all[i].ID)) SetLegalStatus(all[i]);
    }

    private static void SetLegalStatus(ProductDefinition pill)
    {
        if (Il2CppScheduleOne.Registry.GetItem(AsIllegalAs) is { } model) pill.legalStatus = model.legalStatus;
    }

    /// <summary>The game has no table of mixes for this type, and its mixing station would stop halfway. What goes with the pills is pressed into them.</summary>
    [HarmonyPatch(typeof(Il2CppScheduleOne.ItemFramework.ItemSlot), nameof(Il2CppScheduleOne.ItemFramework.ItemSlot.DoesItemMatchHardFilters))]
    private static class NoMixingPatch
    {
        private static void Postfix(Il2CppScheduleOne.ItemFramework.ItemSlot __instance, Il2CppScheduleOne.ItemFramework.ItemInstance item, ref bool __result)
        {
            if (__result && item != null && PillId.IsPill(item.ID) && __instance.SlotOwner?.TryCast<Il2CppScheduleOne.ObjectScripts.MixingStation>() != null) __result = false;
        }
    }

    /// <summary>
    /// The game's customers have no opinion of this drug, and it wants to change one it does not find: the error would drop the
    /// connection, also alone. The opinion is there only for that moment, so that their saved tastes stay as they are.
    /// </summary>
    [HarmonyPatch(typeof(Il2CppScheduleOne.Economy.Customer), nameof(Il2CppScheduleOne.Economy.Customer.RpcReader___Server_AdjustAffinity_3036964899))]
    private static class NoOpinionPatch
    {
        private static void Prefix(Il2CppScheduleOne.Economy.Customer __instance, out Il2CppScheduleOne.Economy.ProductTypeAffinity? __state)
        {
            __state = null;
            if (__instance.currentAffinityData?.ProductAffinities is not { } tastes) return;
            for (var i = 0; i < tastes.Count; i++)
                if (tastes[i].DrugType == EDrugType.MDMA) return;
            tastes.Add(__state = new Il2CppScheduleOne.Economy.ProductTypeAffinity { DrugType = EDrugType.MDMA });
        }

        private static void Finalizer(Il2CppScheduleOne.Economy.Customer __instance, Il2CppScheduleOne.Economy.ProductTypeAffinity? __state)
        {
            if (__state != null) __instance.currentAffinityData.ProductAffinities.Remove(__state);
        }
    }

    /// <summary>The game's people know how to take four types of product, not this one: they eat a pill as they eat a mushroom, without the mushroom.</summary>
    [HarmonyPatch(typeof(Il2CppScheduleOne.NPCs.Behaviour.ConsumeProductBehaviour), nameof(Il2CppScheduleOne.NPCs.Behaviour.ConsumeProductBehaviour.RpcLogic___ConsumeProduct_Client_2622925554))]
    private static class EatPatch
    {
        private static void Prefix(ProductItemInstance product, out ProductDefinition? __state)
        {
            __state = product != null && PillId.IsPill(product.ID) ? product.Definition?.TryCast<ProductDefinition>() : null;
            if (__state != null) __state.DrugTypes[0].DrugType = EDrugType.Shrooms;
        }

        private static void Finalizer(Il2CppScheduleOne.NPCs.Behaviour.ConsumeProductBehaviour __instance, ProductDefinition? __state)
        {
            if (__state == null) return;
            __state.DrugTypes[0].DrugType = EDrugType.MDMA;
            __instance.Npc?.SetEquippable_Return("");
        }
    }
}
