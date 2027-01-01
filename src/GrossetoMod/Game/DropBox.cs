using GrossetoMod.Core.Shops;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Product;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>A box of the town where somebody collects goods and leaves money: see <see cref="DropSpot"/>.</summary>
internal sealed class DropBox
{
    public static readonly DropBox Tribute = new(DeadDrops.Tribute), Port = new(DeadDrops.Port);

    private readonly DropSpot _spot;

    private DropBox(DropSpot spot) => _spot = spot;

    public Vector3 At => TownWorld.ToWorld(_spot.Wall);

    private DeadDrop? Find()
    {
        var all = DeadDrop.DeadDrops;
        for (var i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].DeadDropId == _spot.Id) return all[i];
        return null;
    }

    /// <summary>Free of anybody's hands, and with room. Host only.</summary>
    public bool TryPay(int dollars)
    {
        if (Find() is not { } box || box.Storage.CurrentPlayerAccessor != null) return false;
        var cash = NetworkSingleton<MoneyManager>.Instance.GetCashInstance(dollars);
        // In a slot of its own: where there is already some of the same, the game takes away instead of adding.
        foreach (var slot in box.Storage.ItemSlots)
        {
            if (slot.ItemInstance != null || slot.IsLocked || slot.IsAddLocked) continue;
            slot.SetStoredItem(cash, false);
            return true;
        }
        return false;
    }

    public bool HasCash()
    {
        if (Find() is not { } box) return false;
        foreach (var slot in box.Storage.ItemSlots)
            if (slot.ItemInstance?.TryCast<CashInstance>() is { Balance: > 0f }) return true;
        return false;
    }

    private List<(ItemSlot Slot, ProductItemInstance Goods)> Goods(string productId)
    {
        var found = new List<(ItemSlot, ProductItemInstance)>();
        // Not while somebody has it open.
        if (Find() is not { } box || box.Storage.CurrentPlayerAccessor != null) return found;
        foreach (var slot in box.Storage.ItemSlots)
            if (slot.ItemInstance?.TryCast<ProductItemInstance>() is { } goods && goods.ID == productId) found.Add((slot, goods));
        return found;
    }

    /// <summary>Single doses, whatever the packaging.</summary>
    public int Count(string productId) => Goods(productId).Sum(g => g.Goods.Quantity * Math.Max(1, g.Goods.Amount));

    /// <summary>The average of the same doses, 0 to 4.</summary>
    public double Quality(string productId)
    {
        var goods = Goods(productId);
        var all = goods.Sum(g => g.Goods.Quantity * Math.Max(1, g.Goods.Amount));
        return all == 0 ? 0 : goods.Sum(g => (double)GameApi.QualityOf(g.Goods) * g.Goods.Quantity * Math.Max(1, g.Goods.Amount)) / all;
    }

    /// <summary>Whole packs: like the game's cartel, it keeps the change.</summary>
    public void Take(string productId, int units)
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
