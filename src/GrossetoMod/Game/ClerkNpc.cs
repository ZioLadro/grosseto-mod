using GrossetoMod.Core.Map;
using GrossetoMod.Core.Shops;
using GrossetoMod.UI;
using Il2CppScheduleOne.Dialogue;
using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using S1API.Messaging;
using UnityEngine;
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
        var choice = Townsfolk.AddChoice(this, text, onChosen);
        if (choice != null)
            gameObject.GetComponentInChildren<DialogueController>(true).AddGreetingOverride(new DialogueController.GreetingOverride { _text = Townsfolk.Plain(greeting), ShouldShow = true });
        return choice;
    }

    internal void EnsureDressed()
    {
        Look.Dress(this);
        Townsfolk.TidyTalk(this);
    }

    /// <summary>A reply button was pressed: shop, label.</summary>
    internal static event Action<string, string>? ReplyChosen;

    internal Response Reply(string label, string text)
    {
        var shop = Shop;
        return new Response { Label = label, Text = text, OnTriggered = () => ReplyChosen?.Invoke(shop, label) };
    }

    protected override void OnResponseLoaded(Response response)
    {
        var (shop, label) = (Shop, response.Label);
        response.OnTriggered = () => ReplyChosen?.Invoke(shop, label);
    }

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(Look.SaveId, Look.Name, "")
            .WithIcon(Portrait.Of(Look.SaveId))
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
        Skin = new Color32(230, 186, 160, 255), Hair = Grey, HairPath = HairStyle.SidePartBob,
        Face = new[] { (Face.Smile, Color.black), (Eyes.OldPersonWrinkles, new Color(0.45f, 0.28f, 0.22f)) },
        Clothes = new[] { ("buttonupshirtrolled", new Color(0.72f, 0.82f, 0.86f)), ("apron", new Color(0.2f, 0.42f, 0.3f)), ("jeans", Denim), ("sneakers", White), ("smallroundglasses", DarkBrown) },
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
        Face = new[] { (Face.SlightSmile, Color.black), (FacialHair.Goatee, DarkBrown) },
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
    };
}
/// <summary>Has cut the hair of three mayors, and speaks of none of them.</summary>
public sealed class BarberNpc : ClerkNpc
{
    internal override string Shop => TownShops.Barber;
    internal override ClientLook Look => new("clerk_barber", "Otello")
    {
        Height = 0.98f, Weight = 0.5f, Eyebrows = 1.2f,
        Skin = new Color32(222, 176, 148, 255), Hair = Grey, HairPath = HairStyle.LongSlicked,
        Face = new[] { (Face.SlightSmile, Color.black), (FacialHair.Swirl, Grey), (Eyes.OldPersonWrinkles, new Color(0.45f, 0.28f, 0.22f)) },
        Clothes = new[] { ("buttonupshirtrolled", White), ("openvest", new Color(0.45f, 0.12f, 0.14f)), ("jeans", Black), ("dressshoes", Black) },
    };
}

/// <summary>Never wrong about a size.</summary>
public sealed class TailorNpc : ClerkNpc
{
    internal override string Shop => TownShops.Clothes;
    internal override ClientLook Look => new("clerk_clothes", "Loredana")
    {
        Gender = 1f, Height = 1.01f, Weight = 0.35f, Eyebrows = 0.7f,
        Skin = new Color32(234, 192, 166, 255), Hair = new Color(0.42f, 0.2f, 0.1f), HairPath = HairStyle.LowBun,
        Face = new[] { (Face.Smile, Color.black), (Eyes.EyeShadow, new Color(0.35f, 0.42f, 0.6f)) },
        Clothes = new[] { ("blazer", new Color(0.16f, 0.22f, 0.38f)), ("tshirt", White), ("longskirt", Grey), ("flats", Black), ("smallroundglasses", DarkBrown) },
    };
}

/// <summary>Has run out of room on both arms.</summary>
public sealed class TattooistNpc : ClerkNpc
{
    internal override string Shop => TownShops.Tattoo;
    internal override ClientLook Look => new("clerk_tattoo", "Ruggine")
    {
        Height = 1.03f, Weight = 0.4f, EyesOpen = 0.42f, Eyebrows = 1f,
        Skin = new Color32(206, 158, 130, 255), Hair = new Color(0.55f, 0.2f, 0.08f), HairPath = HairStyle.BuzzCut,
        Face = new[] { (Face.Neutral, Color.black), (FacialHair.Stubble, DarkBrown) },
        Clothes = new[] { ("tshirt", Black), ("jeans", Black), ("combatboots", Black), ("gloves", Black), ("chain", Grey) },
    };
}

/// <summary>Has heard every sad story, and gives half for each.</summary>
public sealed class PawnbrokerNpc : ClerkNpc
{
    internal override string Shop => TownShops.Pawn;
    internal override ClientLook Look => new("clerk_pawn", "Oreste")
    {
        Height = 0.95f, Weight = 0.7f, EyesOpen = 0.4f, Eyebrows = 1.4f,
        Skin = new Color32(218, 170, 142, 255), Hair = Grey, HairPath = HairStyle.Balding,
        Face = new[] { (Face.Neutral, Color.black), (Eyes.OldPersonWrinkles, new Color(0.45f, 0.28f, 0.22f)), (FacialHair.Goatee, Grey) },
        Clothes = new[] { ("buttonupshirtrolled", new Color(0.86f, 0.82f, 0.7f)), ("openvest", new Color(0.18f, 0.2f, 0.28f)), ("jeans", DarkBrown), ("dressshoes", Black), ("smallroundglasses", Black) },
    };
}

/// <summary>Never asks why, and never forgets a face: he has made half of them.</summary>
public sealed class SurgeonNpc : ClerkNpc
{
    internal override string Shop => TownShops.Surgeon;
    internal override ClientLook Look => new("clerk_surgeon", "Dottor Ferri")
    {
        Height = 1.02f, Weight = 0.3f, EyesOpen = 0.45f, Eyebrows = 0.8f,
        Skin = new Color32(226, 182, 156, 255), Hair = Grey, HairPath = HairStyle.Receding,
        Face = new[] { (Face.SlightSmile, Color.black) },
        Clothes = new[] { ("collarjacket", White), ("buttonupshirt", new Color(0.62f, 0.8f, 0.8f)), ("jeans", Grey), ("dressshoes", Black), ("gloves", new Color(0.55f, 0.75f, 0.78f)), ("rectangularframeglasses", Black) },
    };
}

/// <summary>Has fallen off every step of the town, and recommends most of them.</summary>
public sealed class SkaterNpc : ClerkNpc
{
    internal override string Shop => TownShops.Skate;
    internal override ClientLook Look => new("clerk_skate", "Brando")
    {
        Height = 1.01f, Weight = 0.2f, EyesOpen = 0.38f, Eyebrows = 0.9f,
        Skin = new Color32(224, 176, 146, 255), Hair = new Color(0.5f, 0.33f, 0.16f), HairPath = HairStyle.MessyBob,
        Face = new[] { (Face.SlightSmile, Color.black), (FacialHair.Goatee, DarkBrown) },
        Clothes = new[] { ("tshirt", new Color(0.95f, 0.72f, 0.1f)), ("jorts", Denim), ("sneakers", Black), ("cap", new Color(0.55f, 0.14f, 0.16f)) },
    };
}

/// <summary>Talks to the plants, and never asks what yours are.</summary>
public sealed class GardenerNpc : ClerkNpc
{
    internal override string Shop => TownShops.Garden;
    internal override ClientLook Look => new("clerk_garden", "Ersilia")
    {
        Gender = 1f, Height = 1f, Weight = 0.45f, Eyebrows = 0.9f,
        Skin = new Color32(206, 152, 120, 255), Hair = DarkBrown, HairPath = HairStyle.SidePartBob,
        Face = new[] { (Face.Smile, Color.black), (Eyes.OldPersonWrinkles, new Color(0.45f, 0.28f, 0.22f)) },
        Clothes = new[] { ("flannelbuttonupshirt", new Color(0.62f, 0.5f, 0.2f)), ("overalls", new Color(0.24f, 0.38f, 0.2f)), ("combatboots", DarkBrown), ("gloves", new Color(0.55f, 0.42f, 0.26f)), ("buckethat", new Color(0.8f, 0.72f, 0.5f)) },
    };
}

/// <summary>Can tell the year of a car from its rust.</summary>
public sealed class PainterNpc : ClerkNpc
{
    internal override string Shop => TownShops.Paint;
    internal override ClientLook Look => new("clerk_paint", "Nedo")
    {
        Height = 1.05f, Weight = 0.65f, Eyebrows = 1.2f,
        Skin = new Color32(202, 150, 118, 255), Hair = Black, HairPath = HairStyle.CloseBuzzCut,
        Face = new[] { (Face.SlightSmile, Color.black), (FacialHair.Stubble, Black) },
        Clothes = new[] { ("tshirt", White), ("overalls", new Color(0.2f, 0.32f, 0.5f)), ("combatboots", Black), ("gloves", Grey), ("cap", new Color(0.62f, 0.22f, 0.16f)) },
    };
}
