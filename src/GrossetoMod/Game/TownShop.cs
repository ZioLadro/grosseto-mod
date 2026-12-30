using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.UI.Shop;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <param name="Price">Null for the price of Hyland Point.</param>
/// <param name="Stock">Null for as many as one wants.</param>
/// <param name="Daily">The stock is full again every morning.</param>
/// <param name="Shown">A variable of the game that has to be true, or empty.</param>
internal sealed record ShopOffer(string ItemId, float? Price = null, int? Stock = null, string Shown = "", bool Daily = false);

/// <summary>
/// A shop screen of the mod: a copy of one of the game's, with its cart, its payments and its rank locks, and our goods.
/// Neither the original nor its list is touched, and nothing of the copy ends up in the game's save files.
/// </summary>
internal sealed class TownShop
{
    /// <summary>Also travels over the network with the stock.</summary>
    private const string Prefix = "grossetomod_";

    private readonly ShopInterface _shop;

    private TownShop(ShopInterface shop) => _shop = shop;

    /// <summary>What the game's own shops sell that passes the test, in their order.</summary>
    public static IEnumerable<string> SoldBy(string code, Func<StorableItemDefinition, bool> wanted)
    {
        var listings = Original(code).Listings;
        for (var i = 0; i < listings.Count; i++)
            if (listings[i].Item is { } item && !listings[i].ConditionalVisibility && wanted(item)) yield return item.ID;
    }

    /// <summary>All that a shop of the game sells, with its prices and its conditions.</summary>
    /// <param name="price">From the price of the game to ours.</param>
    public static IEnumerable<ShopOffer> CopyOf(string code, Func<float, float> price)
    {
        var listings = Original(code).Listings;
        for (var i = 0; i < listings.Count; i++)
            if (listings[i] is { Item: { } item } l && !item.ID.StartsWith("grossetomod:"))
                yield return new ShopOffer(item.ID, price(l.Price), null, l.ConditionalVisibility ? l.ConditionalVisibilityVariableName : "");
    }

    public static StorableItemDefinition? Item(string id) => Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<StorableItemDefinition>();

    /// <param name="like">Code of the shop of the game to copy.</param>
    /// <param name="cash">Cash only, or the bank account. Null for what the original takes.</param>
    public static TownShop Open(string shop, string name, string like, bool? cash, IEnumerable<ShopOffer> offers)
    {
        var original = Original(like);
        // Copied into a switched off parent, so that it starts only once it is ours.
        var shelf = new GameObject("GrossetoMod_Shelf");
        shelf.SetActive(false);
        try
        {
            var copy = Object.Instantiate(original.gameObject, shelf.transform).GetComponent<ShopInterface>();
            copy.name = "GrossetoMod_" + shop;
            copy._code = Prefix + shop;
            copy._name = Plain(name);
            copy._description = Plain(name);
            if (cash is { } only) copy.PaymentType = only ? ShopInterface.EPaymentType.Cash : ShopInterface.EPaymentType.Online;
            // Their vans and their pallets stay theirs.
            copy.DeliveryBays = new Il2CppReferenceArray<Il2CppScheduleOne.Storage.StorageEntity>(0);
            copy.LoadingBayDetector = null;
            copy.DeliveryVehicle = null;
            if (copy.State != null) copy.State._defaultParent = null;
            // The original has already filled its shelves; the last child is not a listing.
            foreach (var old in copy.ListingContainer.GetComponentsInChildren<ListingUI>(true)) Object.DestroyImmediate(old.gameObject);
            // The panels still count them, and the game stumbles on them when it comes back to this screen or looks for a button with the controller.
            foreach (var panel in copy.GetComponentsInChildren<Il2CppScheduleOne.UIPanel>(true))
                for (var i = (panel.selectables?.Count ?? 0) - 1; i >= 0; i--)
                    if (panel.selectables![i] == null) panel.selectables.RemoveAt(i);
            copy.Listings = new Il2CppSystem.Collections.Generic.List<ShopListing>();
            foreach (var offer in offers)
            {
                if (Item(offer.ItemId) is not { } item) continue;
                copy.Listings.Add(new ShopListing
                {
                    name = item.Name, Item = item, OverridePrice = offer.Price != null, OverriddenPrice = offer.Price ?? 0f,
                    LimitedStock = offer.Stock != null, DefaultStock = offer.Stock ?? -1, RestockRate = offer.Daily ? ShopListing.ERestockRate.Daily : ShopListing.ERestockRate.Never,
                    StockVariableName = "", PurchasedQuantityVariableName = "", ConditionalVisibility = offer.Shown.Length > 0, ConditionalVisibilityVariableName = offer.Shown,
                });
            }
            copy.transform.SetParent(original.transform.parent, false);
            if (copy.StoreNameLabel != null)
            {
                copy.StoreNameLabel.text = name;
                copy.StoreNameLabel.enableWordWrapping = false;
                copy.StoreNameLabel.overflowMode = Il2CppTMPro.TextOverflowModes.Overflow;
            }
            return new TownShop(copy);
        }
        finally
        {
            Object.Destroy(shelf);
        }
    }

    public bool IsOpen => _shop != null && _shop.IsOpen;

    public int Count => _shop.Listings.Count;

    public void Show()
    {
        _shop.SetIsOpen(true);
        if (_shop.ListingScrollRect != null) _shop.ListingScrollRect.verticalNormalizedPosition = 1f;
    }

    public void Hide()
    {
        if (!IsOpen) return;
        try
        {
            _shop.SetIsOpen(false);
        }
        catch (Il2CppInterop.Runtime.Il2CppException e)
        {
            // The game can stumble on whatever screen was behind. Not a reason to lose all the shops.
            MelonLoader.MelonLogger.Warning($"[GrossetoMod] {_shop.name} closed badly: {e.Message.Split('\n')[0]}");
        }
    }

    public IEnumerable<(string id, int stock)> Stock()
    {
        for (var i = 0; i < _shop.Listings.Count; i++)
            if (_shop.Listings[i].LimitedStock) yield return (_shop.Listings[i].Item.ID, _shop.Listings[i].CurrentStock);
    }

    /// <summary>On this PC only: every PC hears the same from the host.</summary>
    public void SetStock(string id, int stock)
    {
        if (_shop.GetListing(id) is { } listing && listing.CurrentStock != stock) listing.SetStock(stock, false);
    }

    public void Discard()
    {
        if (_shop == null) return;
        Hide();
        ShopInterface.AllShops?.Remove(_shop);
        Object.Destroy(_shop.gameObject);
    }

    private static ShopInterface Original(string code)
    {
        var all = ShopInterface.AllShops;
        for (var i = 0; all != null && i < all.Count; i++)
            if (all[i] != null && all[i].ShopCode == code) return all[i];
        throw new InvalidOperationException($"the game has no shop '{code}'");
    }

    private static LocalizableString Plain(string text)
    {
        var plain = new LocalizableString();
        plain.SetNonLocalizedString(text);
        plain.SetMode(LocalizableString.EMode.NonLocalized);
        return plain;
    }

    /// <summary>The game would look for our shops when it loads a save without the mod.</summary>
    [HarmonyPatch(typeof(ShopInterface), nameof(ShopInterface.ShouldSave))]
    private static class SavePatch
    {
        private static void Postfix(ShopInterface __instance, ref bool __result)
        {
            if (__instance.ShopCode?.StartsWith(Prefix) == true) __result = false;
        }
    }
}
