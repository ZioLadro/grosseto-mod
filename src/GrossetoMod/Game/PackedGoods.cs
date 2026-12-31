using GrossetoMod.Core.Sting;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;

namespace GrossetoMod.Game;

/// <summary>Packaged goods in the pockets of the player of this PC.</summary>
internal static class PackedGoods
{
    public static bool Has(string productId, int units) => Packs.Choose(Sizes(Slots(productId)), units) != null;

    public static bool TryTake(string productId, int units)
    {
        var slots = Slots(productId);
        if (Packs.Choose(Sizes(slots), units) is not { } taken) return false;
        for (var i = 0; i < slots.Count; i++)
            if (taken[i] > 0) slots[i].ChangeQuantity(-taken[i], false);
        return true;
    }

    private static List<ItemSlot> Slots(string productId)
    {
        var found = new List<ItemSlot>();
        var pockets = PlayerSingleton<PlayerInventory>.Instance.hotbarSlots;
        for (var i = 0; i < pockets.Count; i++)
            if (pockets[i].ItemInstance?.TryCast<ProductItemInstance>() is { AppliedPackaging: not null } product && product.ID == productId) found.Add(pockets[i]);
        return found;
    }

    private static List<(int, int)> Sizes(List<ItemSlot> slots) => slots.Select(s => (s.ItemInstance.Cast<ProductItemInstance>().AppliedPackaging.Quantity, s.Quantity)).ToList();

    /// <summary>Debug: single packaged doses.</summary>
    public static bool TryGive(string productId, int quantity, int quality) =>
        Create(productId, quantity, quality) is { } product && GameApi.TryGiveItem(product);

    /// <summary>Null for an unknown product.</summary>
    public static ProductItemInstance? Create(string productId, int quantity, int quality)
    {
        var definition = Il2CppScheduleOne.Registry.GetItem(productId)?.TryCast<ProductDefinition>();
        var packaging = definition?.ValidPackaging.FirstOrDefault(p => p != null && p.Quantity == 1);
        var product = definition?.GetDefaultInstance(quantity)?.TryCast<ProductItemInstance>();
        if (packaging == null || product == null) return null;
        product.SetQuality((EQuality)quality);
        product.SetPackaging(packaging);
        return product;
    }
}
