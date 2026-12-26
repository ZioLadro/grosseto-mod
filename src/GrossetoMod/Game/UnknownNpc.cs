using GrossetoMod.UI;
using S1API.Entities;
using S1API.Messaging;

namespace GrossetoMod.Game;

/// <summary>The unknown number: a phone contact with nobody in the streets. S1API creates it by itself in every save.</summary>
public sealed class UnknownNpc : NPC
{
    /// <summary>Written into save files: never change it.</summary>
    private const string SaveId = "grossetomod_unknown";

    /// <summary>Set before the first save loads.</summary>
    internal static string DisplayName { get; set; } = "???";

    /// <summary>A reply button was pressed. Also works for buttons restored from a save.</summary>
    internal static event Action<string>? ReplyChosen;

    public override bool IsPhysical => false;

    internal static UnknownNpc? Find() => All.OfType<UnknownNpc>().FirstOrDefault(npc => npc.gameObject != null);

    internal static Response Reply(string label, string text) =>
        new() { Label = label, Text = text, OnTriggered = () => ReplyChosen?.Invoke(label) };

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(SaveId, DisplayName, "").WithIcon(Portrait.Unknown());

    protected override void OnCreated()
    {
        base.OnCreated();
        ClearConversationCategories();
    }

    protected override void OnResponseLoaded(Response response)
    {
        var label = response.Label;
        response.OnTriggered = () => ReplyChosen?.Invoke(label);
    }
}
