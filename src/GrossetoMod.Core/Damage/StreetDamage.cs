namespace GrossetoMod.Core.Damage;

public enum Breakable { Pane = 1, Hydrant }

/// <param name="X">For a pane: where it was hit, in metres from its lower left corner.</param>
public readonly record struct Break(Breakable Kind, int Index, float X, float Y);

/// <summary>What is broken in the streets today. It is not saved: at night the town is mended, as the game does with its machines.</summary>
public sealed class StreetDamage
{
    /// <summary>Of a blow with the hand or a bat, as for the cash machines of the game. A bullet is always enough.</summary>
    public const float ForceToBreak = 150f;

    private readonly Dictionary<(Breakable, int), Break> _broken = new();
    private readonly int _panes, _hydrants;

    public StreetDamage(int panes, int hydrants) => (_panes, _hydrants) = (panes, hydrants);

    public IReadOnlyCollection<Break> Broken => _broken.Values;

    /// <summary>False if there is no such thing, or it was already broken.</summary>
    public bool Add(Break what)
    {
        var count = what.Kind switch { Breakable.Pane => _panes, Breakable.Hydrant => _hydrants, _ => 0 };
        return what.Index >= 0 && what.Index < count && float.IsFinite(what.X) && float.IsFinite(what.Y) && _broken.TryAdd((what.Kind, what.Index), what);
    }

    public bool IsBroken(Breakable kind, int index) => _broken.ContainsKey((kind, index));

    public void Mend() => _broken.Clear();
}
