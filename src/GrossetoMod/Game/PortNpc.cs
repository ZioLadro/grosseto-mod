using GrossetoMod.UI;
using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using S1API.Messaging;
using UnityEngine;
using static GrossetoMod.Game.Palette;

namespace GrossetoMod.Game;

/// <summary>
/// Who buys for abroad: only a number in the phone. The body is never seen, and is there for the portrait, made like all
/// the others. No fields here, see <see cref="ClientNpc.Look"/>.
/// </summary>
public sealed class PortNpc : NPC
{
    /// <summary>A reply was pressed, by its label. Also works for buttons restored from a save.</summary>
    internal static event Action<string>? ReplyChosen;

    /// <summary>The id is written into save files: never change it.</summary>
    internal static ClientLook Look => new("grossetomod_port", "Nostromo")
    {
        Height = 1f, Weight = 0.6f, EyesOpen = 0.4f, Eyebrows = 1.1f,
        Skin = new Color32(196, 150, 118, 255), Hair = new Color(0.62f, 0.6f, 0.57f), HairPath = HairStyle.CloseBuzzCut,
        Face = new[] { (Face.Neutral, Color.black), (Eyes.OldPersonWrinkles, new Color(0.35f, 0.22f, 0.16f)), (FacialHair.Stubble, new Color(0.5f, 0.48f, 0.45f)) },
        Clothes = new[] { ("buttonupshirtrolled", new Color(0.16f, 0.22f, 0.34f)), ("jeans", new Color(0.2f, 0.24f, 0.32f)), ("belt", DarkBrown), ("combatboots", Black), ("beanie", new Color(0.13f, 0.16f, 0.22f)) },
    };

    public override bool IsPhysical => true;

    internal static PortNpc? Find() => All.OfType<PortNpc>().FirstOrDefault(npc => npc.gameObject != null);

    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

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
        if (!npc.isVisible) return;
        npc.Movement.Stop();
        npc.SetVisible(false, true);
    }

    internal Response Reply(string label, string text) => new() { Label = label, Text = text, OnTriggered = () => ReplyChosen?.Invoke(label) };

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
