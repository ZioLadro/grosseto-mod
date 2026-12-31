using GrossetoMod.Core.Pills;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Storage;
using Book = GrossetoMod.Core.Tutorials.Tutorials;

namespace GrossetoMod.Game;

/// <summary>
/// What a tutorial can see: what the players carry, what stands in their properties and what is in it. The game counts what is
/// bought in variables of its own, for its own items only.
/// </summary>
internal sealed class TutorialFacts
{
    private int _place;

    public void Forget() => _place = 0;

    /// <summary>
    /// The first missions of the game are over: its own tutorials for the other drugs wait as well, and a new player finds scraps in
    /// the very first pot. The rank is for saves whose missions went another way.
    /// </summary>
    public static bool Settled => GameApi.Rank > 0
        || UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.Quests.Quest_OnTheGrind>(true) is { State: Il2CppScheduleOne.Quests.EQuestState.Completed };

    /// <summary>What this player carries, the bag included.</summary>
    public static IEnumerable<string> Carried()
    {
        var pockets = Il2CppScheduleOne.DevUtilities.PlayerSingleton<PlayerInventory>.Instance.hotbarSlots;
        for (var i = 0; i < pockets.Count; i++)
            if (pockets[i].ItemInstance is { } item) yield return item.ID;
        foreach (var slot in BagSlots.Mine)
            if (slot.ItemInstance is { } item) yield return item.ID;
    }

    /// <summary>Our products that are in the products app. The game's do not matter here.</summary>
    public static IEnumerable<string> Known()
    {
        var products = Il2CppScheduleOne.Product.ProductManager.DiscoveredProducts;
        for (var i = 0; products != null && i < products.Count; i++)
            if (products[i] is { } product && product != null && NewProducts.IsOurs(product.ID)) yield return product.ID;
        if (MarketSave.State.Known) yield return Book.MarketFound;
        if (TownSupplier.Everybody.Any(who => who is SpezialaNpc && who.Card.Works && who.IsReady && who.AsSupplier.RelationData.Unlocked)) yield return Book.HerbalistMet;
    }

    /// <summary>One property at a time, a different one at each call: some hold hundreds of things.</summary>
    public IEnumerable<string> NextPlace()
    {
        var places = GameApi.OwnedPlaces();
        if (places.Count == 0) yield break;
        var things = places[_place++ % places.Count].BuildableItems;
        for (var i = 0; things != null && i < things.Count; i++)
        {
            var thing = things[i];
            if (thing == null || thing.IsDestroyed || thing.ItemInstance == null) continue;
            yield return thing.ItemInstance.ID;
            if (thing.TryCast<Pot>() is { } pot)
            {
                if (pot.Plant is { } plant && plant != null && plant.SeedDefinition?.ID == HeroinId.Seed) yield return Book.PoppySown;
                continue;
            }
            var slots = thing.TryCast<IItemSlotOwner>()?.ItemSlots ?? thing.GetComponentInChildren<StorageEntity>()?.ItemSlots;
            for (var s = 0; slots != null && s < slots.Count; s++)
                if (slots[s]?.ItemInstance is { } item) yield return item.ID;
        }
    }
}
