using GrossetoMod.UI;
using S1API.Entities;
using S1API.Messaging;

namespace GrossetoMod.Game;

/// <summary>
/// A spare conversation for numbers never seen before: a phone contact with nobody in the streets, lent to one number
/// after the other. S1API finds the classes below and creates one of each in every save.
/// </summary>
public abstract class SpareNpc : NPC
{
    /// <summary>Set before the first save loads.</summary>
    internal static string DisplayName { get; set; } = "???";

    /// <summary>A reply button was pressed: line, label. Also works for buttons restored from a save.</summary>
    internal static event Action<int, string>? ReplyChosen;

    /// <summary>Its place in <see cref="Core.Sting.StingState.Lines"/>. No fields here, see <see cref="ClientNpc.Look"/>.</summary>
    internal abstract int Line { get; }

    /// <summary>Written into save files: never change it.</summary>
    private protected abstract string SaveId { get; }

    public override bool IsPhysical => false;

    internal static SpareNpc? Find(int line) => All.OfType<SpareNpc>().FirstOrDefault(npc => npc.Line == line && npc.gameObject != null);

    internal Response Reply(string label, string text)
    {
        var line = Line;
        return new Response { Label = label, Text = text, OnTriggered = () => ReplyChosen?.Invoke(line, label) };
    }

    protected override void ConfigurePrefab(NPCPrefabBuilder builder) =>
        builder.WithIdentity(SaveId, DisplayName, "").WithIcon(Portrait.Unknown());

    protected override void OnCreated()
    {
        base.OnCreated();
        ClearConversationCategories();
    }

    protected override void OnResponseLoaded(Response response)
    {
        var (line, label) = (Line, response.Label);
        response.OnTriggered = () => ReplyChosen?.Invoke(line, label);
    }
}

/// <summary>The only one of the first versions.</summary>
public sealed class UnknownNpc : SpareNpc
{
    internal override int Line => 0;
    private protected override string SaveId => "grossetomod_unknown";
}

public sealed class SecondSpareNpc : SpareNpc
{
    internal override int Line => 1;
    private protected override string SaveId => "grossetomod_unknown2";
}

public sealed class ThirdSpareNpc : SpareNpc
{
    internal override int Line => 2;
    private protected override string SaveId => "grossetomod_unknown3";
}

public sealed class FourthSpareNpc : SpareNpc
{
    internal override int Line => 3;
    private protected override string SaveId => "grossetomod_unknown4";
}
