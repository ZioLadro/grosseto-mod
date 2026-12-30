using GrossetoMod.Core.Shops;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Product;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>The box where the gang wants its tribute.</summary>
internal static class TributeBox
{
    public static Vector3 At => TownWorld.ToWorld(DeadDrops.Tribute.Wall);

    private static DeadDrop? Find()
    {
        var all = DeadDrop.DeadDrops;
        for (var i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].DeadDropId == DeadDrops.Tribute.Id) return all[i];
        return null;
    }

    /// <summary>Free of anybody's hands, and with room. Host only.</summary>
    public static bool TryPay(int dollars)
    {
        if (Find() is not { } box || box.Storage.CurrentPlayerAccessor != null) return false;
        var cash = NetworkSingleton<MoneyManager>.Instance.GetCashInstance(dollars);
        if (!box.Storage.CanItemFit(cash)) return false;
        box.Storage.InsertItem(cash, true);
        return true;
    }

    public static bool HasCash()
    {
        if (Find() is not { } box) return false;
        foreach (var slot in box.Storage.ItemSlots)
            if (slot.ItemInstance?.TryCast<CashInstance>() is { Balance: > 0f }) return true;
        return false;
    }

    private static List<(ItemSlot Slot, ProductItemInstance Goods)> Goods(string productId)
    {
        var found = new List<(ItemSlot, ProductItemInstance)>();
        // Not while somebody has it open.
        if (Find() is not { } box || box.Storage.CurrentPlayerAccessor != null) return found;
        foreach (var slot in box.Storage.ItemSlots)
            if (slot.ItemInstance?.TryCast<ProductItemInstance>() is { } goods && goods.ID == productId) found.Add((slot, goods));
        return found;
    }

    /// <summary>Single doses, whatever the packaging.</summary>
    public static int Count(string productId) => Goods(productId).Sum(g => g.Goods.Quantity * Math.Max(1, g.Goods.Amount));

    /// <summary>Whole packs: like the game's cartel, it keeps the change.</summary>
    public static void Take(string productId, int units)
    {
        foreach (var (slot, goods) in Goods(productId))
        {
            if (units <= 0) return;
            var each = Math.Max(1, goods.Amount);
            var packs = Math.Min(goods.Quantity, (units + each - 1) / each);
            slot.ChangeQuantity(-packs, false);
            units -= packs * each;
        }
    }
}
