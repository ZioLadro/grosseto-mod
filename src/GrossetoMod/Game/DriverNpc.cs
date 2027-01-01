using GrossetoMod.UI;
using Il2CppScheduleOne.Messaging;
using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using static GrossetoMod.Game.Palette;
using Response = S1API.Messaging.Response;

namespace GrossetoMod.Game;

/// <summary>
/// The driver: a contact in the phone, and who sits in the van. He never gets out. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public sealed class DriverNpc : NPC
{
    /// <summary>A reply was pressed, by its label. Also works for buttons restored from a save.</summary>
    internal static event Action<string>? ReplyChosen;

    /// <summary>The id is written into save files: never change it.</summary>
    internal static ClientLook Look => new("driver", "Gasolio")
    {
        Height = 1.02f, Weight = 0.75f, EyesOpen = 0.45f, Eyebrows = 1.2f,
        Skin = new Color32(208, 164, 132, 255), Hair = new Color(0.2f, 0.15f, 0.11f), HairPath = HairStyle.CloseBuzzCut,
        Face = new[] { (Face.Neutral, Color.black), (FacialHair.Goatee, new Color(0.17f, 0.12f, 0.09f)) },
        Clothes = new[] { ("tshirt", new Color(0.72f, 0.7f, 0.64f)), ("jeans", new Color(0.18f, 0.22f, 0.3f)), ("belt", DarkBrown), ("combatboots", Black), ("cap", new Color(0.55f, 0.16f, 0.12f)), ("openvest", new Color(0.24f, 0.28f, 0.2f)) },
    };

    public override bool IsPhysical => true;

    internal static DriverNpc? Find() => All.OfType<DriverNpc>().FirstOrDefault(npc => npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    /// <summary>Out of everybody's way until he sits in the van.</summary>
    private static Vector3 Corner => DropBox.Port.At + Vector3.up * 0.1f;

    internal void EnsureDressed()
    {
        Look.Dress(this);
        Townsfolk.TidyTalk(this);
    }

    /// <summary>Host only: the others are told by the game.</summary>
    internal void Hide()
    {
        var npc = this.ToS1();
        if (npc.IsInVehicle) npc.ExitVehicle();
        if (!npc.isVisible) return;
        npc.Movement.Stop();
        npc.SetVisible(false, true);
    }

    /// <summary>Host only.</summary>
    internal void Board(Il2CppScheduleOne.Vehicles.LandVehicle van)
    {
        var npc = this.ToS1();
        if (npc.IsInVehicle) return;
        if (!npc.isVisible) npc.SetVisible(true, true);
        npc.EnterVehicle(null, van);
    }

    internal Response Reply(string label, string text) => new() { Label = label, Text = text, OnTriggered = () => ReplyChosen?.Invoke(label) };

    /// <summary>
    /// What the players can write to him, with the button of the game for new messages. On every PC and always in the same
    /// order: the game sends their number, and then tells everybody that it was sent.
    /// </summary>
    internal static void Offer(MSGConversation talk, string text, Func<bool> shown, Action sent)
    {
        var message = talk.CreateSendableMessage(new ResolvableText(new ResolvableArg(EResolverType.Literal, text)));
        message.ShouldShowCheck = (Func<SendableMessage, bool>)(_ => shown());
        message.add_OnSent((Il2CppSystem.Action)sent);
    }

    protected override void OnResponseLoaded(Response response)
    {
        var label = response.Label;
        response.OnTriggered = () => ReplyChosen?.Invoke(label);
    }

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(Look.SaveId, Look.Name, "")
            .WithIcon(Portrait.Of(Look.SaveId))
            .WithSpawnPosition(Corner)
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(Look.Shape);

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        IsInvincible = true;
        ClearConversationCategories();
    }
}
