using GrossetoMod.Core.Pets;
using HarmonyLib;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Quests;
using Il2CppScheduleOne.SpecialCustomers;
using Il2CppScheduleOne.UI;

namespace GrossetoMod.Game;

/// <summary>
/// With a cat at home everything the players sell is worth more: to clients in person, at their door or through a
/// dealer, to groups of visitors, and to the pawn shop. The price that was agreed stays the same, they pay more.
/// </summary>
[HarmonyPatch]
internal static class Sales
{
    /// <summary>How much more, out of 100, now and on this PC.</summary>
    internal static int Luck { get; set; }

    /// <summary>Every sale to a client ends here, on the PC of whoever sells; those of the dealers on the host's.</summary>
    [HarmonyPatch(typeof(Customer), nameof(Customer.ProcessHandover)), HarmonyPrefix]
    private static void Handover(Contract contract)
    {
        if (Luck <= 0 || contract is null) return;
        // What the cartel's own dealers sell is not our business.
        if (contract.Dealer is { } dealer && dealer != null && dealer.DealerData.DealerType != EDealerType.PlayerDealer) return;
        contract.Payment = Core.Pets.Luck.Raise(contract.Payment, Luck);
    }

    /// <summary>On the host, before everybody hears of it. The short method that calls this one may not exist by itself in the compiled game.</summary>
    [HarmonyPatch(typeof(SpecialCustomerManager), nameof(SpecialCustomerManager.RpcWriter___Observers_DealCompleted_Client_1068999487)), HarmonyPrefix]
    private static void Visitors(SpecialCustomerDealReceipt dealRecipe)
    {
        if (Luck <= 0 || dealRecipe == null) return;
        dealRecipe.BasePayment = (int)Core.Pets.Luck.Raise(dealRecipe.BasePayment, Luck);
        dealRecipe.DesiredEffectsBonusPayment = (int)Core.Pets.Luck.Raise(dealRecipe.DesiredEffectsBonusPayment, Luck);
    }

    [HarmonyPatch(typeof(PawnShopInterface), nameof(PawnShopInterface.FinalizeDeal)), HarmonyPrefix]
    private static void Pawned(ref float amount) => amount = Core.Pets.Luck.Raise(amount, Luck);
}
