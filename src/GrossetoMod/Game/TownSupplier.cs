using GrossetoMod.Core.Shops;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs.Relation;
using S1API.Entities;
using UnityEngine;
using GameNpc = Il2CppScheduleOne.NPCs.NPC;
using GameSupplier = Il2CppScheduleOne.Economy.Supplier;

namespace GrossetoMod.Game;

/// <summary>One of our suppliers, apart from the character: S1API makes and remakes those by itself.</summary>
/// <param name="Texts">What the keys of the texts start with.</param>
/// <param name="Money">The box for the cash.</param>
/// <param name="Goods">Ids of what is sold.</param>
/// <param name="Friends">The clients who pass the number on.</param>
internal sealed record SupplierCard(string Texts, DropSpot Money, IReadOnlyList<string> Goods, IReadOnlyList<string> Friends)
{
    /// <summary>Set before the menu, when S1API prepares the characters.</summary>
    public (float Least, float Most) Credit { get; set; } = (150f, 1000f);
    public string Hint { get; set; } = "";
    public IReadOnlyDictionary<string, string> Lines { get; set; } = new Dictionary<string, string>();

    /// <summary>Set while the modules it belongs to run.</summary>
    public bool Works { get; set; }
}

/// <summary>
/// A supplier of Grosseto, one of the game's own suppliers: orders on credit, debt, meetings and deliveries are the
/// game's. Only the boxes are ours. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public abstract class TownSupplier : NPC
{
    internal static readonly SupplierCard Farm = new("supplier", DeadDrops.Stash, FarmGoods.Ids, FarmGoods.Friends);
    internal static readonly SupplierCard Herbs = new("herbalist", DeadDrops.HerbStash, HerbGoods.Ids, HerbGoods.Friends);

    /// <summary>Everybody's, by the id written into save files.</summary>
    internal static readonly IReadOnlyDictionary<string, SupplierCard> Cards = new Dictionary<string, SupplierCard> { [FattoreNpc.SaveId] = Farm, [SpezialaNpc.SaveId] = Herbs };

    internal abstract ClientLook Look { get; }
    internal SupplierCard Card => Cards[Look.SaveId];

    public override bool IsPhysical => true;
    public override bool IsSupplier => true;

    internal static IEnumerable<TownSupplier> Everybody => All.OfType<TownSupplier>().Where(npc => npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    internal GameSupplier AsSupplier => this.ToS1().Cast<GameSupplier>();

    internal virtual void EnsureDressed() => Look.Dress(this);

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(Look.SaveId, Look.Name, "")
            .WithIcon(Portrait.Of(Look.SaveId))
            .WithSpawnPosition(TownWorld.ToWorld(Card.Money.Wall + Card.Money.Out * 1.5f))
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(Look.Shape)
            .WithRelationshipDefaults(relation => relation.WithDelta(2f).SetUnlocked(false).SetUnlockType(NPCRelationship.UnlockType.Recommendation)
                .WithConnectionsById(Card.Friends.Select(f => ClientLook.Prefix + f)))
            .WithSupplierDefaults(supplier =>
            {
                supplier.WithOrderLimits(Card.Credit.Least, Card.Credit.Most).WithUnlockHint(Card.Hint).WithStashDeadDrop(Card.Money.Guid);
                foreach (var id in Card.Goods) supplier.WithDeliveryItem(id);
            });

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        foreach (var (key, line) in Card.Lines) Dialogue.SetDialogueLines("Supplier/" + key, line);
    }

    private static bool Refuses(GameNpc? npc) => npc != null && npc.ID is { } id && Cards.TryGetValue(id, out var card) && !card.Works;

    /// <summary>With the module off nobody gives the number, and no orders are taken. What is already ordered or owed goes on.</summary>
    [HarmonyPatch(typeof(NPCRelationData), nameof(NPCRelationData.GetLockedSuppliers))]
    private static class RecommendPatch
    {
        private static void Postfix(Il2CppSystem.Collections.Generic.List<GameNpc> __result)
        {
            if (__result == null) return;
            for (var i = __result.Count - 1; i >= 0; i--)
                if (Refuses(__result[i])) __result.RemoveAt(i);
        }
    }

    [HarmonyPatch(typeof(GameSupplier), nameof(GameSupplier.DeaddropRequested))]
    private static class OrderPatch
    {
        private static bool Prefix(GameSupplier __instance) => !Refuses(__instance);
    }

    [HarmonyPatch(typeof(GameSupplier), nameof(GameSupplier.MeetupRequested))]
    private static class MeetPatch
    {
        private static bool Prefix(GameSupplier __instance) => !Refuses(__instance);
    }
}
