using GrossetoMod.Core.Gang;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.Product;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The goods and the money of the gang, in the game's own pockets: whoever beats or robs them finds these. The goods are
/// those of the cartel's own dealers. Host only.
/// </summary>
internal static class GangPockets
{
    /// <summary>Game minutes between two looks at what has been sold.</summary>
    private const int Every = 30;
    /// <summary>Nothing changes under the hands of who is robbing him, in metres.</summary>
    private const float ArmsLength = 4f;
    private const int FewestKinds = 2, MostKinds = 4;

    private static readonly Dictionary<IntPtr, (int Since, Pockets Size)> Selling = new();

    public static Pockets Man { get; set; } = new(12, 400);
    public static Pockets Dealer { get; set; } = new(30, 1500);

    public static void Forget() => Selling.Clear();

    public static void Fill(NPC who, Pockets size)
    {
        var pockets = who.Inventory;
        pockets.Clear();
        var now = GameApi.Minute;
        var (units, cash) = size.At(now, UnityEngine.Random.value);
        if (Object.FindObjectOfType<CartelDealer>(true) is { } model && model != null && model.RandomProducts is { Length: > 0 } products)
        {
            // The last slot is for the money.
            var kinds = Math.Min(Math.Min(UnityEngine.Random.Range(FewestKinds, MostKinds + 1), units), pockets.ItemSlots.Count - 1);
            for (; kinds > 0; kinds--)
            {
                var some = (int)Math.Ceiling(units / (double)kinds);
                units -= some;
                var goods = products[UnityEngine.Random.Range(0, products.Length)].GetDefaultInstance(some).Cast<ProductItemInstance>();
                goods.SetQuality(model.ProductQuality);
                goods.SetPackaging(model.DefaultPackaging);
                if (pockets.CanItemFit(goods)) pockets.InsertItem(goods, true);
            }
        }
        Pay(pockets, cash);
        Selling[who.Pointer] = (now, size);
    }

    /// <summary>As the night goes on the goods become money.</summary>
    public static void Trade(NPC who)
    {
        if (!Selling.TryGetValue(who.Pointer, out var last) || !who.IsConscious) return;
        var now = GameApi.Minute;
        if (now < last.Since + Every) return;
        var at = who.Movement.FootPosition;
        if (GameApi.AnyPlayer(p => Vector3.Distance(p, at) < ArmsLength)) return;
        var (earned, slots) = (0, who.Inventory.ItemSlots);
        var (left, cash) = last.Size.Sell(Count(slots), last.Since, now);
        // Less than one unit: it adds up until the next look.
        if (left == 0) return;
        Selling[who.Pointer] = (now, last.Size);
        for (var i = 0; i < slots.Count && left > 0; i++)
        {
            if (slots[i].ItemInstance?.TryCast<ProductItemInstance>() == null) continue;
            var some = Math.Min(left, slots[i].Quantity);
            slots[i].ChangeQuantity(-some);
            left -= some;
        }
        for (var i = 0; i < slots.Count && cash > 0; i++)
        {
            if (slots[i].ItemInstance?.TryCast<CashInstance>() is not { } money) continue;
            earned += (int)money.Balance;
            slots[i].ClearStoredInstance();
        }
        if (cash > 0) Pay(who.Inventory, earned + cash);
    }

    public static string Describe(NPC who)
    {
        var (cash, slots) = (0f, who.Inventory.ItemSlots);
        for (var i = 0; i < slots.Count; i++)
            if (slots[i].ItemInstance?.TryCast<CashInstance>() is { } money) cash += money.Balance;
        return $"{Count(slots)} units, ${cash:0}, {slots.Count} slots";
    }

    private static int Count(Il2CppSystem.Collections.Generic.List<ItemSlot> slots)
    {
        var units = 0;
        for (var i = 0; i < slots.Count; i++)
            if (slots[i].ItemInstance?.TryCast<ProductItemInstance>() != null) units += slots[i].Quantity;
        return units;
    }

    private static void Pay(NPCInventory pockets, int dollars)
    {
        if (dollars <= 0) return;
        var cash = NetworkSingleton<MoneyManager>.Instance.GetCashInstance(dollars);
        if (pockets.CanItemFit(cash)) pockets.InsertItem(cash, true);
    }
}
