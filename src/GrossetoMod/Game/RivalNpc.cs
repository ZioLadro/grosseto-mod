using GrossetoMod.Core.Gang;
using GrossetoMod.UI;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Product;
using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using static GrossetoMod.Game.Palette;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Who sells for the Maremmani, during a war. On a corner in the evening, out of sight the rest of the time. No fields
/// here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public sealed class RivalNpc : NPC
{
    /// <summary>What the game puts in the pockets of the cartel's own dealers.</summary>
    private const int FewestKinds = 2, MostKinds = 4, MostOfAKind = 10, LeastCash = 50, MostCash = 300;

    /// <summary>The id is written into save files: never change it.</summary>
    internal static ClientLook Look => new("maremmani_dealer", "Il Buttero")
    {
        Height = 1.02f, Weight = 0.45f, EyesOpen = 0.42f, Eyebrows = 1.1f,
        Skin = new Color32(206, 156, 122, 255), Hair = DarkBrown, HairPath = HairStyle.CloseBuzzCut,
        Face = new[] { (Face.SlightFrown, Color.black), (FacialHair.Goatee, DarkBrown) },
        Clothes = new[]
        {
            ("collarjacket", new Color(0.36f, 0.24f, 0.14f)), ("tshirt", new Color(0.5f, 0.14f, 0.12f)), ("jeans", Denim), ("belt", DarkBrown),
            ("combatboots", DarkBrown), ("cowboyhat", new Color(0.24f, 0.17f, 0.11f)),
        },
    };

    public override bool IsPhysical => true;

    internal static RivalNpc? Find() => All.OfType<RivalNpc>().FirstOrDefault(npc => npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    internal Vector3 Feet => this.ToS1().Movement.FootPosition;

    /// <summary>Not fighting, running away or on the ground.</summary>
    internal bool IsCalm => IsConscious && this.ToS1().Behaviour.activeBehaviour == null;

    internal static Vector3 PlaceOf(int corner) => TownWorld.ToWorld(new System.Numerics.Vector3(GangPlan.Corners[corner].At.X, 0.1f, GangPlan.Corners[corner].At.Y));

    private static Vector3 FacingOf(int corner) => Quaternion.Euler(0f, GangPlan.Corners[corner].Degrees, 0f) * Vector3.forward;

    internal static Vector3 InFrontOf(int corner) => PlaceOf(corner) + FacingOf(corner) * 1.3f;

    internal void EnsureDressed() => Look.Dress(this);

    internal void Greet(string text) =>
        gameObject.GetComponentInChildren<DialogueController>(true)?.AddGreetingOverride(new DialogueController.GreetingOverride { _text = Townsfolk.Plain(text), ShouldShow = true });

    /// <summary>On the corner, or on the way back to it. Host only, about once a second.</summary>
    /// <returns>Whether he is there.</returns>
    internal bool Stand(int corner)
    {
        var npc = this.ToS1();
        if (!IsCalm) return false;
        var post = PlaceOf(corner);
        var away = Vector3.Distance(npc.Movement.FootPosition, post);
        if (!npc.isVisible)
        {
            // Nobody appears out of nothing.
            if (TownOfficers.IsSeen(post)) return false;
            npc.Movement.Warp(post);
            Stock();
            npc.SetVisible(true, true);
            npc.Movement.FaceDirection(FacingOf(corner), 0f);
            return true;
        }
        if (away > 1f)
        {
            if (!npc.Movement.IsMoving) npc.Movement.SetDestination(post);
            return false;
        }
        if (!npc.Movement.IsMoving && Vector3.Angle(npc.transform.forward, FacingOf(corner)) > 12f && !npc.Movement.FaceDirectionInProgress) npc.Movement.FaceDirection(FacingOf(corner), 0.5f);
        return true;
    }

    /// <summary>The game only makes him complain about the first blows. Host only.</summary>
    internal void HitBack(Il2CppScheduleOne.PlayerScripts.Player player)
    {
        var fight = this.ToS1().Behaviour.CombatBehaviour;
        if (IsConscious && !fight.Active) fight.SetTargetAndEnable_Server(player.NetworkObject);
    }

    /// <summary>Gone, as soon as nobody looks. Host only.</summary>
    internal void Leave(bool atOnce = false)
    {
        var npc = this.ToS1();
        if (!npc.isVisible || !atOnce && TownOfficers.IsSeen(npc.Movement.FootPosition)) return;
        if (!IsConscious) npc.Health.Revive();
        npc.Movement.Stop();
        npc.SetVisible(false, true);
        npc.Inventory.Clear();
    }

    /// <summary>What he sells, packed: whoever beats him can take it.</summary>
    private void Stock()
    {
        var pockets = this.ToS1().Inventory;
        pockets.Clear();
        if (Object.FindObjectOfType<CartelDealer>(true) is { } model && model != null && model.RandomProducts is { Length: > 0 } products)
            for (var kinds = UnityEngine.Random.Range(FewestKinds, MostKinds + 1); kinds > 0; kinds--)
            {
                var goods = products[UnityEngine.Random.Range(0, products.Length)].GetDefaultInstance(UnityEngine.Random.Range(1, MostOfAKind + 1)).Cast<ProductItemInstance>();
                goods.SetQuality(model.ProductQuality);
                goods.SetPackaging(model.DefaultPackaging);
                if (pockets.CanItemFit(goods)) pockets.InsertItem(goods, true);
            }
        var cash = Il2CppScheduleOne.DevUtilities.NetworkSingleton<MoneyManager>.Instance.GetCashInstance(UnityEngine.Random.Range(LeastCash, MostCash + 1));
        if (pockets.CanItemFit(cash)) pockets.InsertItem(cash, true);
    }

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(Look.SaveId, Look.Name, "")
            .WithIcon(Portrait.Of(Look.SaveId))
            .WithSpawnPosition(PlaceOf(0))
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(Look.Shape);

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        // He hits back instead of running for the police.
        Aggressiveness = 1f;
        ClearConversationCategories();
    }
}
