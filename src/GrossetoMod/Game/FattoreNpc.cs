using GrossetoMod.Core.Shops;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.NPCs.Relation;
using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using GameNpc = Il2CppScheduleOne.NPCs.NPC;
using GameSupplier = Il2CppScheduleOne.Economy.Supplier;
using static GrossetoMod.Game.Palette;

namespace GrossetoMod.Game;

/// <summary>
/// The supplier of Grosseto, one of the game's own suppliers: orders on credit, debt, meetings and deliveries are the
/// game's. Only the boxes are ours. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public sealed class FattoreNpc : NPC
{
    /// <summary>Written into save files: never change it.</summary>
    internal const string SaveId = ClientLook.Prefix + "fattore";

    /// <summary>Set before the menu, when S1API prepares the characters.</summary>
    internal static (float Least, float Most) Credit { get; set; } = (150f, 1000f);
    internal static string Hint { get; set; } = "";
    internal static IReadOnlyDictionary<string, string> Lines { get; set; } = new Dictionary<string, string>();

    /// <summary>Set while the module runs.</summary>
    internal static bool Works { get; set; }

    internal static ClientLook Look => new("fattore", "Fattore")
    {
        Height = 1.03f, Weight = 0.7f, EyesOpen = 0.45f, Eyebrows = 1.4f,
        Skin = new Color32(200, 146, 112, 255), Hair = new Color(0.45f, 0.42f, 0.38f), HairPath = HairStyle.Receding,
        Face = new[] { (Face.SlightSmile, Color.black), (Eyes.OldPersonWrinkles, new Color(0.34f, 0.2f, 0.14f)), (FacialHair.Goatee, new Color(0.45f, 0.42f, 0.38f)) },
        Clothes = new[]
        {
            ("flannelbuttonupshirt", new Color(0.24f, 0.36f, 0.22f)), ("openvest", new Color(0.4f, 0.3f, 0.18f)), ("jeans", new Color(0.36f, 0.3f, 0.22f)),
            ("belt", DarkBrown), ("combatboots", DarkBrown), ("flatcap", new Color(0.38f, 0.33f, 0.25f)),
        },
    };

    public override bool IsPhysical => true;
    public override bool IsSupplier => true;

    internal static FattoreNpc? Find() => All.OfType<FattoreNpc>().FirstOrDefault(npc => npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    internal GameSupplier AsSupplier => this.ToS1().Cast<GameSupplier>();

    internal void EnsureDressed() => Look.Dress(this);

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(SaveId, Look.Name, "")
            .WithIcon(Portrait.Of(SaveId))
            .WithSpawnPosition(TownWorld.ToWorld(DeadDrops.Stash.Wall + DeadDrops.Stash.Out * 1.5f))
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(Look.Shape)
            .WithRelationshipDefaults(relation => relation.WithDelta(2f).SetUnlocked(false).SetUnlockType(NPCRelationship.UnlockType.Recommendation)
                .WithConnectionsById(FarmGoods.Friends.Select(f => ClientLook.Prefix + f)))
            .WithSupplierDefaults(supplier =>
            {
                supplier.WithOrderLimits(Credit.Least, Credit.Most).WithUnlockHint(Hint).WithStashDeadDrop(DeadDrops.Stash.Guid);
                foreach (var id in FarmGoods.Ids) supplier.WithDeliveryItem(id);
            });

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        foreach (var (key, line) in Lines) Dialogue.SetDialogueLines("Supplier/" + key, line);
    }

    private static bool IsHim(GameNpc? npc) => npc != null && npc.ID == SaveId;

    /// <summary>With the module off nobody gives his number, and he takes no orders. What is already ordered or owed goes on.</summary>
    [HarmonyPatch(typeof(NPCRelationData), nameof(NPCRelationData.GetLockedSuppliers))]
    private static class RecommendPatch
    {
        private static void Postfix(Il2CppSystem.Collections.Generic.List<GameNpc> __result)
        {
            if (Works || __result == null) return;
            for (var i = __result.Count - 1; i >= 0; i--)
                if (IsHim(__result[i])) __result.RemoveAt(i);
        }
    }

    [HarmonyPatch(typeof(GameSupplier), nameof(GameSupplier.DeaddropRequested))]
    private static class OrderPatch
    {
        private static bool Prefix(GameSupplier __instance) => Works || !IsHim(__instance);
    }

    [HarmonyPatch(typeof(GameSupplier), nameof(GameSupplier.MeetupRequested))]
    private static class MeetPatch
    {
        private static bool Prefix(GameSupplier __instance) => Works || !IsHim(__instance);
    }
}
