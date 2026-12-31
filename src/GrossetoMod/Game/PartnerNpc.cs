using GrossetoMod.Core.Clients;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Quests;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.ContactsApp;
using Il2CppScheduleOne.UI.Phone.Messages;
using S1API.Entities;
using S1API.Map;
using UnityEngine;
using UnityEngine.AI;
using GameNpc = Il2CppScheduleOne.NPCs.NPC;

namespace GrossetoMod.Game;

/// <summary>
/// Dude once he works for the player. The game cannot turn a client into a dealer, so there are two of them, alike in
/// everything: one is always out of sight. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public sealed class PartnerNpc : NPC
{
    /// <summary>Written into save files: never change it.</summary>
    internal const string SaveId = ClientLook.Prefix + "dude_dealer";

    /// <summary>Set before the menu, when S1API prepares the characters.</summary>
    internal static float Fee { get; set; } = 2000f;
    internal static float Cut { get; set; } = 0.2f;

    public override bool IsPhysical => true;
    public override bool IsDealer => true;

    internal static PartnerNpc? Find() => All.OfType<PartnerNpc>().FirstOrDefault(npc => npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    internal Dealer AsDealer => this.ToS1().Cast<Dealer>();

    internal bool Hired => IsReady && AsDealer.IsRecruited;

    internal static Vector3 Doorstep => ClientBook.Doorstep(Partnership.Who);

    internal void EnsureDressed() => DudeNpc.Appear.Dress(this);

    protected override void ConfigurePrefab(NPCPrefabBuilder builder)
    {
        var look = DudeNpc.Appear;
        var day = ClientBook.Of(Partnership.Who);
        var home = ClientBook.HouseOf(Partnership.Who);
        builder.WithIdentity(SaveId, look.Name, "")
            .WithIcon(Portrait.Of(look.SaveId))
            .WithSpawnPosition(Doorstep)
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(look.Shape)
            .WithDealerDefaults(dealer => dealer.WithSigningFee(Fee).WithCut(Cut).WithHomeName(home))
            .WithSchedule(plan =>
            {
                foreach (var stop in day.Stops) plan.WalkTo(ClientBook.Spot(Partnership.Who, stop.At), stop.From, warpIfSkipped: true, name: "Grosseto " + stop.From);
                plan.StayInBuilding(Building.GetByName(home), day.BackHome, day.MinutesAtHome, name: "Grosseto home");
            });
    }

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
    }

    /// <summary>S1API builds dealers with the legs of another character, for whom the town has no ground, and with an employee's greeting.</summary>
    internal void Prepare(ClientNpc twin)
    {
        var legs = twin.ToS1().GetComponentInChildren<NavMeshAgent>(true);
        foreach (var agent in this.ToS1().GetComponentsInChildren<NavMeshAgent>(true)) agent.agentTypeID = legs.agentTypeID;
        var controller = gameObject.GetComponentInChildren<DialogueController>(true);
        if (controller != null) controller.GreetingOverrides = new Il2CppSystem.Collections.Generic.List<DialogueController.GreetingOverride>();
    }

    internal static bool CanTalk(Dealer dealer) => dealer.DialogueController != null && dealer.recruitChoice != null;

    /// <summary>His part of the save, if it had to wait. See <see cref="PartnerPatches.Load"/>.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool LoadNow()
    {
        if (PartnerPatches.Load.Waiting is not { } saved) return false;
        PartnerPatches.Load.Waiting = null;
        AsDealer.Load(saved.Data, saved.Npc);
        return true;
    }

    /// <summary>The same thing can happen to who joins a game: hired, but with nothing to say about it.</summary>
    /// <returns>Whether it was so.</returns>
    internal bool MendTalk()
    {
        var dealer = AsDealer;
        if (!dealer.IsRecruited || dealer.collectCashChoice != null) return false;
        dealer.IsRecruited = false;
        dealer.RpcLogic___SetIsRecruited_328543758(null);
        return true;
    }

    /// <summary>What he carries, one text of the game for each slot in use.</summary>
    internal List<string> Goods()
    {
        var goods = new List<string>();
        foreach (var slot in this.ToS1().Inventory.ItemSlots)
            if (slot.ItemInstance != null) goods.Add(slot.ItemInstance.GetItemData().GetJson(false));
        return goods;
    }

    internal void TakeBack(IEnumerable<string> goods)
    {
        foreach (var text in goods)
            if (Il2CppScheduleOne.Persistence.ItemDeserializer.LoadItem(text) is { } item) this.ToS1().Inventory.InsertItem(item, true);
    }
}

/// <summary>Everything about the game's dealers that Dude does in his own way.</summary>
internal static class PartnerPatches
{
    /// <summary>Set while the module runs.</summary>
    internal static Partnership? Rules { get; set; }

    /// <summary>Client of the town, units: on the host, for every sale the game completes.</summary>
    internal static Action<string, int, bool>? UnitsSold;

    private static bool IsPartner(Dealer? dealer) => dealer != null && dealer.ID == PartnerNpc.SaveId;

    private static bool OfTown(Customer customer) => customer.NPC != null && customer.NPC.ID.StartsWith(ClientLook.Prefix);

    /// <summary>
    /// A hired dealer is read from the save before he can talk: S1API fails on that and drops the rest, goods, cash,
    /// customers and deals. His part of the save waits here until he is ready, see <see cref="PartnerNpc.LoadNow"/>.
    /// </summary>
    [HarmonyPatch(typeof(Dealer), nameof(Dealer.Load), typeof(DynamicSaveData), typeof(NPCData))]
    [HarmonyPriority(Priority.First)]
    internal static class Load
    {
        internal static (DynamicSaveData Data, NPCData Npc)? Waiting { get; set; }

        private static bool Prefix(Dealer __instance, DynamicSaveData __0, NPCData __1)
        {
            if (!IsPartner(__instance) || PartnerNpc.CanTalk(__instance)) return true;
            Waiting = (__0, __1);
            return false;
        }
    }

    [HarmonyPatch(typeof(Dealer), nameof(Dealer.CheckAttendStart))]
    internal static class Late
    {
        private static bool Prefix(Dealer __instance)
        {
            if (!IsPartner(__instance)) return true;
            if (Rules == null) return false;
            foreach (var contract in __instance.ActiveContracts)
                if (contract?.DeliveryWindow is { } window && Rules.Leaves(contract.GetMinsUntilExpiry(), Partnership.Between(window.WindowStartTime, window.WindowEndTime))) return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Dealer), nameof(Dealer.ShouldAcceptContract))]
    internal static class Accepts
    {
        private static bool Prefix(Dealer __instance, ref bool __result)
        {
            if (!IsPartner(__instance) || Rules != null) return true;
            return __result = false;
        }
    }

    /// <summary>The list of people to entrust to the dealer chosen in the phone.</summary>
    [HarmonyPatch(typeof(CustomerSelector), nameof(CustomerSelector.Open))]
    internal static class Choose
    {
        private static void Postfix(CustomerSelector __instance)
        {
            var dealer = Il2CppScheduleOne.DevUtilities.PlayerSingleton<DealerManagementApp>.Instance.SelectedDealer;
            if (dealer == null) return;
            foreach (var entry in __instance.customerEntries)
            {
                if (!entry.gameObject.activeSelf || !__instance.entryToCustomer.TryGetValue(entry, out var customer) || customer == null) continue;
                var himself = customer.NPC?.ID == ClientLook.Prefix + Partnership.Who && PartnerNpc.Find()?.Hired == true;
                if (himself || !Partnership.CanServe(IsPartner(dealer), OfTown(customer))) entry.gameObject.SetActive(false);
            }
        }
    }

    [HarmonyPatch]
    internal static class Sales
    {
        private static System.Reflection.MethodBase TargetMethod() =>
            typeof(Customer).GetMethods().First(m => m.Name.StartsWith("RpcLogic___ProcessHandoverServerSide"));

        private static void Prefix(Customer __instance, Il2CppSystem.Collections.Generic.List<ItemInstance> __0, float __2)
        {
            if (UnitsSold == null || __2 <= 0f || __0 == null || !OfTown(__instance)) return;
            var units = 0;
            var heroin = false;
            foreach (var item in __0)
            {
                if (item?.TryCast<ProductItemInstance>() is not { } product) continue;
                units += product.Quantity * Math.Max(1, product.Amount);
                heroin |= HeroinProducts.IsHeroin(product.ID);
            }
            if (units > 0) UnitsSold(__instance.NPC.ID[ClientLook.Prefix.Length..], units, heroin);
        }
    }

    /// <summary>He is on the map of Grosseto, not on the game's own.</summary>
    [HarmonyPatch(typeof(ContactsDetailPanel), nameof(ContactsDetailPanel.ShowOnMap))]
    internal static class OnMap
    {
        private static void Prefix(ContactsDetailPanel __instance)
        {
            if (__instance.SelectedNPC?.TryCast<Dealer>() is { } dealer && IsPartner(dealer)) PhoneMap.Wanted = dealer.Movement.FootPosition;
        }
    }

    /// <summary>What he still asks for, on his card in the phone.</summary>
    [HarmonyPatch(typeof(ContactsDetailPanel), nameof(ContactsDetailPanel.Open))]
    internal static class Card
    {
        /// <summary>What to write on his card before he is hired, or null.</summary>
        internal static Func<string?>? Progress { get; set; }

        private static void Postfix(ContactsDetailPanel __instance, GameNpc __0)
        {
            if (__0 == null || __0.ID != ClientLook.Prefix + Partnership.Who) return;
            if (Progress?.Invoke() is { } text)
            {
                __instance.UnlockHintLabel.gameObject.SetActive(true);
                __instance.UnlockHintLabel.text = text;
            }
        }
    }
}
