using GrossetoMod.Core.Gang;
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
/// The boss of the Maremmani: a number in the phone, and somebody to meet up at the fortress. Out of sight the rest of
/// the time. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public sealed class BossNpc : NPC
{
    /// <summary>The reply to a tribute was pressed. Also works for buttons restored from a save.</summary>
    internal static event Action? Refused;

    /// <summary>The id is written into save files: never change it.</summary>
    internal static ClientLook Look => new("maremmani_boss", "Show Bib")
    {
        Height = 1.05f, Weight = 0.3f, EyesOpen = 0.32f, Eyebrows = 1.2f,
        // Olive skin.
        Skin = new Color32(172, 140, 98, 255), Hair = new Color(0.13f, 0.09f, 0.07f), HairPath = HairStyle.CloseBuzzCut,
        // He has not slept for days: bags under the eyes, and dark all around them.
        Face = new[]
        {
            (Face.FrownPout, Color.black), (Eyes.EyeShadow, new Color(0.2f, 0.11f, 0.13f)), (Eyes.TiredEyes, new Color(0.14f, 0.07f, 0.09f)),
            (Eyes.OldPersonWrinkles, new Color(0.3f, 0.2f, 0.14f)), (FacialHair.Stubble, Black),
        },
        Clothes = new[]
        {
            ("openvest", new Color(0.32f, 0.2f, 0.12f)), ("tshirt", new Color(0.5f, 0.14f, 0.12f)), ("cargopants", new Color(0.25f, 0.24f, 0.17f)),
            ("belt", DarkBrown), ("combatboots", Black), ("chain", new Color(0.85f, 0.68f, 0.25f)),
        },
    };

    public override bool IsPhysical => true;

    internal static BossNpc? Find() => All.OfType<BossNpc>().FirstOrDefault(npc => npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    private static (string Name, System.Numerics.Vector3 At, float Degrees) Place => TownPlan.Map.Places.First(p => p.Name == GangPlan.MeetingPlace);

    internal static Vector3 Meeting => TownWorld.ToWorld(Place.At);

    internal void EnsureDressed()
    {
        if (this.ToS1().Avatar?._attachmentAnchorProvider?.Head is { } head && head != null) Dreadlocks.Wear(this.ToS1().Avatar.transform, head, Look.Hair);
        Look.Dress(this);
        if (this.ToS1().MSGConversation is not { } talk) return;
        // A loaded game gives him the badge of the clients.
        if (talk.Categories is { Count: > 0 }) talk.Categories.Clear();
        if (talk.uiCreated && talk.entry.Find("Category") is { } badge && badge != null && badge.gameObject.activeSelf) badge.gameObject.SetActive(false);
        // There is no friendship to show with him.
        if (!talk._sender._displayRelationshipInfo) return;
        var sender = talk._sender;
        sender._displayRelationshipInfo = false;
        talk._sender = sender;
    }

    /// <summary>At the meeting place, or nowhere. Host only.</summary>
    internal void Show(bool there)
    {
        var npc = this.ToS1();
        if (npc.isVisible == there && (!there || Vector3.Distance(npc.Movement.FootPosition, Meeting) < 3f)) return;
        npc.Movement.Stop();
        npc.Movement.Warp(Meeting);
        npc.SetVisible(there, true);
        if (there) npc.Movement.FaceDirection(Quaternion.Euler(0f, Place.Degrees, 0f) * Vector3.forward, 0f);
    }

    internal DialogueController.DialogueChoice? AddChoice(string text, Action onChosen) => Townsfolk.AddChoice(this, text, onChosen);

    internal void Greet(string text) =>
        gameObject.GetComponentInChildren<DialogueController>(true)?.AddGreetingOverride(new DialogueController.GreetingOverride { _text = Townsfolk.Plain(text), ShouldShow = true });

    internal Response Refusal(string text) => new() { Label = "stop", Text = text, OnTriggered = () => Refused?.Invoke() };

    protected override void OnResponseLoaded(Response response) => response.OnTriggered = () => Refused?.Invoke();

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(Look.SaveId, Look.Name, "")
            .WithIcon(Portrait.Of(Look.SaveId))
            .WithSpawnPosition(Meeting)
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(Look.Shape);

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        // Until the last mission nobody can get rid of him.
        IsInvincible = true;
        ClearConversationCategories();
    }
}
