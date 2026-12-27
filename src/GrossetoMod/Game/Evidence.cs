using GrossetoMod.Core.Sting;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.UI;

namespace GrossetoMod.Game;

/// <summary>
/// The goods and cash in the containers of one property. Work stations, pots and what people carry are
/// left alone: taking from them could break a job in progress.
/// </summary>
internal static class Evidence
{
    /// <summary>The game writes a save over several frames: nothing may be removed in the meantime.</summary>
    public static bool SaveInProgress =>
        PersistentSingleton<SaveManager>.InstanceExists && PersistentSingleton<SaveManager>.Instance.IsSaving;

    /// <summary>
    /// Items must not be in the player's hand, halfway between two containers, while we take them.
    /// Not CloseMenu: that one only hides the window, and the player stays frozen in front of the container.
    /// </summary>
    public static void CloseContainer()
    {
        if (Singleton<StorageMenu>.InstanceExists && Singleton<StorageMenu>.Instance.IsOpen)
            Singleton<StorageMenu>.Instance.Close();
    }

    /// <summary>Host only: the game passes every change on to the other players. All in one frame.</summary>
    public static (int cash, List<LostGoods> goods) Seize(Property property, double cashShare, double goodsShare)
    {
        var products = new List<(ItemSlot slot, string name, int units, int packages)>();
        var money = new List<(ItemSlot slot, CashInstance cash)>();
        foreach (var slot in Slots(property))
        {
            if (slot == null || slot.ItemInstance == null || slot.IsLocked || slot.IsRemovalLocked) continue;
            if (slot.ItemInstance.TryCast<CashInstance>() is { } cash) money.Add((slot, cash));
            else if (slot.ItemInstance.TryCast<ProductItemInstance>() is { } product)
                products.Add((slot, product.Definition.Name, product.AppliedPackaging == null ? 1 : product.AppliedPackaging.Quantity, slot.Quantity));
        }

        var goods = new List<LostGoods>();
        var taken = Seizure.Goods(products.Select(p => (p.units, p.packages)).ToList(), goodsShare);
        for (var i = 0; i < taken.Length; i++)
        {
            if (taken[i] == 0) continue;
            products[i].slot.ChangeQuantity(-taken[i], false);
            goods.Add(new LostGoods { Name = products[i].name, Units = taken[i] * products[i].units });
        }

        var total = Seizure.Cash(money.Sum(m => (double)m.cash.Balance), cashShare);
        var left = total;
        foreach (var (slot, cash) in money)
        {
            var part = Math.Min(left, (int)cash.Balance);
            if (part == 0) continue;
            left -= part;
            if (cash.Balance - part < 0.01f) slot.ClearStoredInstance(false);
            else
            {
                cash.ChangeBalance(-part);
                slot.ReplicateStoredInstance();
            }
        }
        return (total - left, goods);
    }

    /// <summary>Debug: goods and cash to be seized. False if there is no container with room for them.</summary>
    public static bool Stock(Property property, string productId, int doses, int cash)
    {
        foreach (var container in Containers(property))
        {
            var goods = ProductStock.Create(productId, doses, 2);
            var money = NetworkSingleton<Il2CppScheduleOne.Money.MoneyManager>.Instance.GetCashInstance(cash);
            if (goods == null || !container.CanItemFit(goods, doses) || !container.CanItemFit(money, 1)) continue;
            container.InsertItem(goods, true);
            container.InsertItem(money, true);
            return true;
        }
        return false;
    }

    /// <summary>For the log: what the containers hold.</summary>
    public static string Describe(Property property)
    {
        double cash = 0;
        int units = 0, containers = Containers(property).Count;
        foreach (var slot in Slots(property))
        {
            if (slot?.ItemInstance == null) continue;
            if (slot.ItemInstance.TryCast<CashInstance>() is { } money) cash += money.Balance;
            else if (slot.ItemInstance.TryCast<ProductItemInstance>() is { } product)
                units += slot.Quantity * (product.AppliedPackaging == null ? 1 : product.AppliedPackaging.Quantity);
        }
        return $"{containers} containers, {units} doses, ${cash:0}";
    }

    private static IEnumerable<ItemSlot> Slots(Property property)
    {
        foreach (var container in Containers(property))
        {
            var slots = container.ItemSlots;
            for (var i = 0; slots != null && i < slots.Count; i++) yield return slots[i];
        }
    }

    private static List<StorageEntity> Containers(Property property)
    {
        var found = new Dictionary<int, StorageEntity>();
        var items = property.BuildableItems;
        for (var i = 0; items != null && i < items.Count; i++)
        {
            if (items[i] == null || items[i].IsDestroyed) continue;
            foreach (var container in items[i].GetComponentsInChildren<StorageEntity>(true))
                found[container.GetInstanceID()] = container;
        }
        return found.Values.ToList();
    }
}
