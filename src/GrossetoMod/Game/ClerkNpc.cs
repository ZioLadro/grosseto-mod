using GrossetoMod.Core.Map;
using GrossetoMod.Core.Shops;
using GrossetoMod.UI;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.Dialogue;
using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using UnityEngine.Events;
using static GrossetoMod.Game.Palette;

namespace GrossetoMod.Game;

/// <summary>
/// Who stands behind the counter of a shop. S1API finds the classes below and creates one of each in every save.
/// The host moves them, the game shows them to everybody. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public abstract class ClerkNpc : NPC
{
    /// <summary>One of <see cref="TownShops"/>.</summary>
    internal abstract string Shop { get; }

    internal abstract ClientLook Look { get; }

    public override bool IsPhysical => true;

    private static readonly Dictionary<string, int> Stuck = new();

    internal static ClerkNpc? Find(string shop) => All.OfType<ClerkNpc>().FirstOrDefault(npc => npc.Shop == shop && npc.gameObject != null);

    internal static ShopFront FrontOf(string shop) => TownPlan.Map.Fronts.First(f => f.Shop == shop);

    /// <summary>Name of the building behind the counter, where the clerk waits for the next morning.</summary>
    internal static string HouseOf(string shop) => "grossetomod_shop_" + shop;

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    internal bool AtWork => IsReady && !this.ToS1().isInBuilding && IsVisible && Vector3.Distance(this.ToS1().Movement.FootPosition, Post) < 2f;

    private Vector3 Post => TownWorld.ToWorld(FrontOf(Shop).Clerk);

    /// <summary>To the counter, or back into the shop. Host only, about once a second.</summary>
    internal void Send(bool toWork)
    {
        var npc = this.ToS1();
        // Somebody who is lying on the ground, running away or fighting has other things to do.
        if (!npc.IsConscious || npc.Behaviour.activeBehaviour != null) return;
        var front = FrontOf(Shop);
        var post = Post;
        if (toWork)
        {
            if (npc.isInBuilding && npc.CurrentBuilding != null)
            {
                npc.ExitBuilding(npc.CurrentBuilding);
                return;
            }
            if (!npc.isVisible) npc.SetVisible(true, true);
            var away = Vector3.Distance(npc.Movement.FootPosition, post);
            // Pushed somewhere without a way back, for example under a car.
            Stuck[Shop] = away > 0.45f && !npc.Movement.IsMoving ? Stuck.GetValueOrDefault(Shop) + 1 : 0;
            if (away > 25f || Stuck[Shop] > 5) npc.Movement.Warp(post);
            else if (away > 0.45f)
            {
                if (!npc.Movement.IsMoving) npc.Movement.SetDestination(post);
            }
            else if (Vector3.Angle(npc.transform.forward, Out(front)) > 12f && !npc.Movement.FaceDirectionInProgress) npc.Movement.FaceDirection(Out(front), 0.5f);
            return;
        }
        if (npc.isInBuilding)
        {
            // Whoever goes in while the save is loading is shown again by the game.
            if (npc.isVisible) npc.SetVisible(false, true);
            return;
        }
        if (TownPeople.ShopHouse(Shop) is not { } house) return;
        if (Vector3.Distance(npc.Movement.FootPosition, post) is var far && far > 25f) npc.Movement.Warp(post);
        else if (far > 1.5f)
        {
            if (!npc.Movement.IsMoving) npc.Movement.SetDestination(post);
        }
        else npc.EnterBuilding(null, house, 0);
    }

    private static Vector3 Out(ShopFront front) => new(front.Door.Out.X, front.Door.Out.Y, front.Door.Out.Z);

    /// <summary>The same words as in the shops of Hyland Point. On every PC.</summary>
    internal DialogueController.DialogueChoice? AddChoice(string text, string greeting, Action onChosen)
    {
        var controller = gameObject.GetComponentInChildren<DialogueController>(true);
        if (controller == null) return null;
        var choice = new DialogueController.DialogueChoice { Enabled = false, _choiceText = Plain(text), onChoosen = new UnityEvent() };
        choice.onChoosen.AddListener((UnityAction)onChosen);
        controller.AddDialogueChoice(choice, 10);
        controller.AddGreetingOverride(new DialogueController.GreetingOverride { _text = Plain(greeting), ShouldShow = true });
        return choice;
    }

    private static LocalizableString Plain(string text)
    {
        var plain = new LocalizableString();
        plain.SetNonLocalizedString(text);
        plain.SetMode(LocalizableString.EMode.NonLocalized);
        return plain;
    }

    internal void EnsureDressed() => Look.Dress(this);

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(Look.SaveId, Look.Name, "")
            .WithIcon(Portrait.Create(Look))
            .WithSpawnPosition(TownWorld.ToWorld(FrontOf(Shop).Clerk))
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(Look.Shape);

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        ClearConversationCategories();
    }
}

/// <summary>Knows the price of everything by heart.</summary>
public sealed class GrocerNpc : ClerkNpc
{
    internal override string Shop => TownShops.Grocery;
    internal override ClientLook Look => new("clerk_grocery", "Norma")
    {
        Gender = 1f, Height = 0.96f, Weight = 0.6f, Eyebrows = 0.7f,
        Skin = new Color32(230, 186, 160, 255), Hair = Grey, HairPath = HairStyle.SidePartBob, LongHair = true,
        Face = new[] { (Face.Smile, Color.black), (Eyes.OldPersonWrinkles, new Color(0.45f, 0.28f, 0.22f)) },
        Clothes = new[] { ("buttonupshirtrolled", new Color(0.72f, 0.82f, 0.86f)), ("apron", new Color(0.2f, 0.42f, 0.3f)), ("jeans", Denim), ("sneakers", White), ("smallroundglasses", DarkBrown) },
        Glasses = Glasses.Clear,
    };
}

/// <summary>Has carried every wardrobe of the town up the stairs.</summary>
public sealed class FurnitureSellerNpc : ClerkNpc
{
    internal override string Shop => TownShops.Furniture;
    internal override ClientLook Look => new("clerk_furniture", "Ivo")
    {
        Height = 1.07f, Weight = 0.75f, Eyebrows = 1.3f,
        Skin = new Color32(214, 162, 130, 255), Hair = DarkBrown, HairPath = HairStyle.Receding,
        Face = new[] { (Face.SlightSmile, Color.black), (FacialHair.Goatee, DarkBrown) }, Moustache = true,
        Clothes = new[] { ("flannelbuttonupshirt", new Color(0.5f, 0.2f, 0.14f)), ("overalls", DarkBrown), ("combatboots", Black) },
    };
}

/// <summary>Says little, and never the same name twice.</summary>
public sealed class MarketSellerNpc : ClerkNpc
{
    internal override string Shop => TownShops.Market;
    internal override ClientLook Look => new("clerk_market", "Il Talpa")
    {
        Height = 0.94f, Weight = 0.3f, EyesOpen = 0.35f, Eyebrows = 1.2f,
        Skin = new Color32(198, 148, 118, 255), Hair = Black, HairPath = HairStyle.CloseBuzzCut,
        Face = new[] { (Face.Neutral, Color.black), (FacialHair.Stubble, Black), (Eyes.TiredEyes, new Color(0.3f, 0.18f, 0.16f)) },
        Clothes = new[] { ("collarjacket", new Color(0.16f, 0.17f, 0.2f)), ("tshirt", Grey), ("jeans", Black), ("combatboots", Black), ("fingerlessgloves", Black), ("beanie", new Color(0.2f, 0.2f, 0.22f)) },
        Hat = new Color(0.2f, 0.2f, 0.22f),
    };
}
