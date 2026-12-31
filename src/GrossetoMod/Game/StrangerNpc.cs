using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Sting;
using GrossetoMod.UI;
using Il2CppScheduleOne.Dialogue;
using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using static GrossetoMod.Game.Palette;

namespace GrossetoMod.Game;

/// <summary>
/// Somebody passing through who asks for goods. Out of sight the rest of the time. The same people, in the same clothes,
/// may be officers: only the belt is another. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public abstract class StrangerNpc : NPC
{
    private const string PoliceBelt = "policebelt", OwnBelt = "belt";

    /// <summary>Set before the first save loads.</summary>
    internal static string DisplayName { get; set; } = "???";

    internal abstract int Number { get; }
    internal abstract ClientLook Look { get; }

    public override bool IsPhysical => true;

    internal static StrangerNpc? Find(int number) => All.OfType<StrangerNpc>().FirstOrDefault(npc => npc.Number == number && npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    /// <summary>On every PC.</summary>
    internal void Wear(bool police)
    {
        var look = Look;
        var belt = this.ToS1().Avatar is { } avatar && avatar != null && avatar.Appearance != null && avatar.Appearance.IsAvatarObjectApplied(PoliceBelt);
        if (belt != police && this.ToS1().Avatar.Appearance.IsAvatarObjectApplied(look.Clothes[0].Id)) look.Redress(this, Clothes(look, police));
        else (look with { Clothes = Clothes(look, police) }).Dress(this);
    }

    private static (string Id, Color Color)[] Clothes(ClientLook look, bool police) =>
        look.Clothes.Select(c => c.Id == OwnBelt && police ? (PoliceBelt, Color.white) : c).ToArray();

    internal static Vector3 PlaceOf(string place) => TownWorld.ToWorld(TownHomes.Spot(TownPlan.Map, place, StrangerPlan.SpotNumber));

    internal DialogueController.GreetingOverride? Greet()
    {
        var greeting = new DialogueController.GreetingOverride { _text = Townsfolk.Plain(""), ShouldShow = true };
        if (gameObject.GetComponentInChildren<DialogueController>(true) is not { } controller || controller == null) return null;
        controller.AddGreetingOverride(greeting);
        return greeting;
    }

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(Look.SaveId, DisplayName, "")
            .WithIcon(Portrait.Of(Look.SaveId))
            .WithSpawnPosition(PlaceOf(StrangerPlan.Places[Number]))
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(Look.Shape);

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        ClearConversationCategories();
    }
}

public sealed class FirstStranger : StrangerNpc
{
    internal override int Number => 0;
    internal override ClientLook Look => new("stranger1", DisplayName)
    {
        Height = 1.01f, Weight = 0.35f, EyesOpen = 0.5f, Skin = new Color32(222, 178, 146, 255), Hair = DarkBrown, HairPath = HairStyle.BuzzCut,
        Face = new[] { (Face.SlightSmile, Color.black) },
        Clothes = new[] { ("tshirt", new Color(0.3f, 0.36f, 0.3f)), ("jeans", Denim), (("belt", DarkBrown)), ("sneakers", White) },
    };
}

public sealed class SecondStranger : StrangerNpc
{
    internal override int Number => 1;
    internal override ClientLook Look => new("stranger2", DisplayName)
    {
        Height = 0.98f, Weight = 0.55f, EyesOpen = 0.45f, Skin = new Color32(202, 150, 118, 255), Hair = Black, HairPath = HairStyle.Receding,
        Face = new[] { (Face.SlightFrown, Color.black), (FacialHair.Goatee, Black) },
        Clothes = new[] { ("buttonupshirtrolled", new Color(0.5f, 0.42f, 0.34f)), ("cargopants", Grey), ("belt", Black), ("combatboots", Black) },
    };
}

public sealed class ThirdStranger : StrangerNpc
{
    internal override int Number => 2;
    internal override ClientLook Look => new("stranger3", DisplayName)
    {
        Height = 1.04f, Weight = 0.3f, EyesOpen = 0.55f, Skin = new Color32(236, 200, 176, 255), Hair = new Color(0.5f, 0.36f, 0.2f), HairPath = HairStyle.Spiky,
        Face = new[] { (Face.SmugPout, Color.black) },
        Clothes = new[] { ("vneckshirt", new Color(0.24f, 0.28f, 0.42f)), ("jeans", new Color(0.22f, 0.22f, 0.25f)), ("belt", DarkBrown), ("sneakers", Black) },
    };
}
