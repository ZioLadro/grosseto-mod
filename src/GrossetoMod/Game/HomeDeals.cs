using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using HarmonyLib;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Messaging;
using Il2CppScheduleOne.Quests;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace GrossetoMod.Game;

/// <summary>
/// An appointment at the player's door is the game's own in everything: offer, bargaining, hours, journal, goods and money.
/// Only the words are the client's.
/// </summary>
[HarmonyPatch(typeof(Customer))]
internal static class HomeDeals
{
    /// <summary>Set while the clients module runs, on every PC.</summary>
    internal static Localizer? Texts { get; set; }

    /// <summary>On the host: decides where an offer to the player takes place. False if the client does not write after all.</summary>
    internal static Func<string, ContractInfo, bool>? Arrange { get; set; }

    /// <summary>Clients just served at the door, who have not said goodbye yet.</summary>
    private static readonly HashSet<string> Served = new();

    /// <summary>The client and the place, if the appointment is at a door of the player's.</summary>
    internal static string? PlaceOf(Customer? customer) =>
        customer == null || customer.CurrentContract is not { } contract || contract == null || contract.Dealer != null ? null : HomeDoors.CodeOf(contract);

    [HarmonyPatch(nameof(Customer.NotifyPlayerOfContract)), HarmonyPrefix]
    private static void Offer(Customer __instance, ContractInfo contract, ref ResolvableText requestText, bool canCounterOffer)
    {
        // The answer to a counter-offer comes through here too.
        if (!canCounterOffer || contract == null || HomeDoors.CodeOf(contract.DeliveryLocationGUID) == null || ClientNpc.IdOf(__instance) is not { } id || Texts == null) return;
        var wanted = contract.Products.entries[0];
        requestText = Plain(GameApi.Green(Texts.Get($"{id}.offer{UnityEngine.Random.Range(1, 4)}", wanted.Quantity, ClientNpc.NameOfProduct(wanted.ProductID), (int)contract.Payment)));
    }

    [HarmonyPatch(nameof(Customer.PlayContractAcceptedReaction)), HarmonyPrefix]
    private static bool Accepted(Customer __instance)
    {
        if (__instance.OfferedContractInfo is not { } offer || HomeDoors.CodeOf(offer.DeliveryLocationGUID) is not { } code || ClientNpc.IdOf(__instance) is not { } id || Texts == null) return true;
        var (now, start) = (GameApi.Minute, offer.DeliveryWindow.WindowStartTime);
        var place = GameApi.OwnedPlaces().FirstOrDefault(p => p.PropertyCode == code)?.PropertyName ?? code;
        Write(__instance, Texts.Get(id + ".confirmed", GameClock.Format(GameClock.Meeting(now, start, offer.DeliveryWindow.WindowEndTime)), place), 0.5f);
        return false;
    }

    [HarmonyPatch(nameof(Customer.PlayContractRejectedReaction)), HarmonyPrefix]
    private static bool Rejected(Customer __instance)
    {
        if (__instance.OfferedContractInfo is not { } offer || HomeDoors.CodeOf(offer.DeliveryLocationGUID) == null || ClientNpc.IdOf(__instance) is not { } id || Texts == null) return true;
        Write(__instance, Texts.Get(id + ".rejected"), 0.5f);
        return false;
    }

    /// <summary>What the client says when the player walks up.</summary>
    [HarmonyPatch(nameof(Customer.SetIsAwaitingDelivery)), HarmonyPostfix]
    private static void Waiting(Customer __instance, bool awaiting)
    {
        if (!awaiting || PlaceOf(__instance) == null || ClientNpc.IdOf(__instance) is not { } id || Texts == null || __instance.awaitingDealGreeting == null) return;
        var end = __instance.CurrentContract.DeliveryWindow.WindowEndTime;
        __instance.awaitingDealGreeting.Greeting = Texts.Get(id + ".door", GameClock.Format(GameClock.Absolute(0, end)));
    }

    [HarmonyPatch(nameof(Customer.CurrentContractEnded)), HarmonyPrefix]
    private static void Ended(Customer __instance, EQuestState outcome)
    {
        if (PlaceOf(__instance) == null || ClientNpc.IdOf(__instance) is not { } id || Texts == null) return;
        if (outcome == EQuestState.Completed) Served.Add(id);
        else if (outcome == EQuestState.Expired && GameApi.Role != Core.Net.SessionRole.Client) Write(__instance, Texts.Get(id + ".stoodUp"), 0f);
    }

    [HarmonyPatch(nameof(Customer.ContractWellReceived)), HarmonyPostfix]
    private static void Thanks(Customer __instance, string npcToRecommend)
    {
        if (ClientNpc.IdOf(__instance) is not { } id || !Served.Remove(id) || Texts == null || !string.IsNullOrEmpty(npcToRecommend)) return;
        __instance.NPC.DialogueHandler.ShowRawWorldspaceText(Texts.Get(id + ".sold"), 5f);
    }

    private static void Write(Customer client, string text, float delay) =>
        client.NPC.MSGConversation?.SendMessage(new Message(Plain(text), Message.ESenderType.Other), delay);

    private static ResolvableText Plain(string text) => new(Arg.Literal.Create(text));
}
