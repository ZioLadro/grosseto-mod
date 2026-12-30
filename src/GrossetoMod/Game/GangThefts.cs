using GrossetoMod.Core.Gang;
using GrossetoMod.Core.Shops;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.GameTime;
using Il2CppScheduleOne.Messaging;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>What the gang takes during a war: the goods left in the boxes of the town, and those of Dude. The game's cartel
/// leaves a note in the box, with its own name on it: here the boss writes instead. Host only.</summary>
internal static class GangThefts
{
    /// <summary>Metres: nobody steals under the player's nose.</summary>
    private const float Watched = 25f;

    /// <summary>One of the things worth stealing now, chosen at random.</summary>
    /// <param name="rob">How Dude is robbed: he needs somebody to write down what he tells.</param>
    /// <returns>What to do, and the key of the box, or null for the dealer. Null if there is nothing.</returns>
    public static (Action Take, string? Box)? Choose(Action<PartnerNpc> rob)
    {
        var found = new List<(Action, string?)>();
        foreach (var (drop, spot) in Boxes())
            if (IsWorth(drop) && !GameApi.AnyPlayer(p => Vector3.Distance(p, drop.transform.position) < Watched)) found.Add((() => drop.Storage.ClearContents(), spot.Key));
        if (PartnerNpc.Find() is { IsReady: true, Hired: true } partner && partner.AsDealer is { } dealer && dealer.IsConscious && dealer.Cash >= GangRules.RobbedCash
            && dealer.AssignedCustomers.Count > 0 && Carried(dealer) >= GangRules.RobbedItems) found.Add((() => rob(partner), null));
        return found.Count == 0 ? null : found[UnityEngine.Random.Range(0, found.Count)];
    }

    /// <summary>
    /// The game decides how it ends. Its message blames the gang of Hyland Point: Dude tells it with his own words.
    /// </summary>
    /// <returns>What he had until now. The cash he has left is only right a moment later.</returns>
    public static (Dictionary<string, int> Goods, float Cash) Rob(PartnerNpc partner)
    {
        var dealer = partner.AsDealer;
        var before = (Pockets(dealer), dealer.Cash);
        Silence.Of = dealer.MSGConversation;
        try
        {
            dealer.TryRobDealer();
        }
        finally
        {
            Silence.Of = null;
        }
        return before;
    }

    /// <returns>What is missing since then, and whether he has something left.</returns>
    public static (List<(string Name, int Count)> Goods, int Cash, bool Left) Missing(PartnerNpc partner, (Dictionary<string, int> Goods, float Cash) before)
    {
        var after = Pockets(partner.AsDealer);
        var cash = partner.AsDealer.Cash;
        var goods = before.Goods.Select(g => (g.Key, g.Value - after.GetValueOrDefault(g.Key))).Where(g => g.Item2 > 0).ToList();
        return (goods, Mathf.RoundToInt(before.Cash - cash), after.Count > 0 || cash >= 1f);
    }

    /// <summary>Single doses by name, whatever the packaging.</summary>
    private static Dictionary<string, int> Pockets(Dealer dealer)
    {
        var goods = new Dictionary<string, int>();
        foreach (var slot in dealer.Inventory.ItemSlots)
            if (slot.ItemInstance is { } item) goods[item.Definition.Name] = goods.GetValueOrDefault(item.Definition.Name) + item.GetTotalAmount();
        return goods;
    }

    [HarmonyPatch]
    private static class Silence
    {
        /// <summary>The conversation that takes no messages now.</summary>
        internal static MSGConversation? Of;

        private static IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
            typeof(MSGConversation).GetMethods().Where(m => m.Name is nameof(MSGConversation.SendMessage) or nameof(MSGConversation.SendMessageChain));

        private static bool Prefix(MSGConversation __instance) => Of == null || __instance.Pointer != Of.Pointer;
    }

    private static IEnumerable<(DeadDrop Drop, DropSpot Spot)> Boxes()
    {
        var all = DeadDrop.DeadDrops;
        for (var i = 0; i < all.Count; i++)
            if (all[i] is { } drop && drop != null && DeadDrops.All.FirstOrDefault(d => d.Id == drop.DeadDropId) is { } spot) yield return (drop, spot);
    }

    private static int Carried(Dealer dealer)
    {
        var count = 0;
        foreach (var slot in dealer.Inventory.ItemSlots) count += slot.Quantity;
        return count;
    }

    private static bool IsWorth(DeadDrop drop)
    {
        // Not while somebody has it open.
        if (drop.Storage.CurrentPlayerAccessor != null) return false;
        var value = 0f;
        foreach (var slot in drop.Storage.ItemSlots)
            if (slot.ItemInstance != null) value += slot.ItemInstance.GetMonetaryValue();
        var still = NetworkSingleton<TimeManager>.Instance.GetDateTime().GetMinSum() - drop.Storage.LastContentChangeTime.GetMinSum();
        return GangRules.WorthStealing(drop.Storage.ItemCount, value, still);
    }
}
