using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Pills;

namespace GrossetoMod.Core.Tutorials;

/// <summary>Where the compass points during a step.</summary>
public enum TutorialSpot { None, Hardware, Market, Oscar }

/// <summary>One line of the mission.</summary>
/// <param name="Key">Of its text.</param>
/// <param name="Work">Something made: whoever has got here needs nothing of what comes before.</param>
/// <param name="Proof">Any of these facts is enough, see <see cref="Tutorials.Shows"/>.</param>
public sealed record TutorialStep(string Key, TutorialSpot Spot, bool Work, params string[] Proof);

/// <param name="Id">Written into save files, and what the keys of its texts start with.</param>
/// <param name="Needs">The module that makes the substance.</param>
/// <param name="Start">The first fact that begins it.</param>
public sealed record Tutorial(string Id, ModuleId Needs, string[] Start, params TutorialStep[] Steps)
{
    /// <summary>The substance itself: who has it needs no lesson.</summary>
    public IReadOnlyList<string> Made => Steps[^1].Proof;
}

/// <summary>
/// The missions that teach a substance, like the game's own for the meth and the mushrooms. A fact is the id of an item that
/// somebody has or that stands somewhere, or one of the names below.
/// </summary>
public static class Tutorials
{
    public const string MarketFound = "known:market", HerbalistMet = "known:herbalist", PoppySown = "sown:poppy";
    private const string Scraps = "grossetomod:weedscraps", Sifted = "grossetomod:siftedscraps", PillBase = "grossetomod:pillbase*";

    public static readonly Tutorial Hash = new("hash", ModuleId.Hash, new[] { Scraps },
        new("sieve", TutorialSpot.Hardware, false, "grossetomod:sieve"),
        new("sift", TutorialSpot.None, true, Sifted),
        new("press", TutorialSpot.Hardware, false, "grossetomod:manualpress", "grossetomod:autopress"),
        new("make", TutorialSpot.None, true, HashId.Kind + "/*"));

    public static readonly Tutorial Pills = new("pills", ModuleId.Pills, new[] { MarketFound, PillBase },
        new("base", TutorialSpot.Market, false, PillBase),
        new("press", TutorialSpot.Hardware, false, "grossetomod:pillpress"),
        new("make", TutorialSpot.None, true, PillId.Kind + "/*"));

    public static readonly Tutorial Heroin = new("heroin", ModuleId.Heroin, new[] { HerbalistMet, HeroinId.Seed },
        new("seeds", TutorialSpot.None, false, HeroinId.Seed),
        new("sow", TutorialSpot.None, true, PoppySown),
        new("harvest", TutorialSpot.None, true, HeroinId.Pod),
        new("cauldron", TutorialSpot.Oscar, false, "cauldron"),
        new("gasoline", TutorialSpot.Oscar, false, "gasoline"),
        new("boil", TutorialSpot.None, true, HeroinId.PoppyBase),
        new("oven", TutorialSpot.Oscar, false, "laboven"),
        new("bake", TutorialSpot.None, true, HeroinId.Kind + "/*"));

    public static readonly IReadOnlyList<Tutorial> All = new[] { Hash, Pills, Heroin };

    public static Tutorial? Find(string id) => All.FirstOrDefault(t => t.Id == id);

    /// <param name="proof">An id, or its beginning followed by a star.</param>
    public static bool Shows(string proof, string fact) => proof.EndsWith('*')
        ? fact.StartsWith(proof[..^1], StringComparison.OrdinalIgnoreCase)
        : string.Equals(proof, fact, StringComparison.OrdinalIgnoreCase);
}

/// <summary>What the save remembers.</summary>
public sealed class TutorialState
{
    /// <summary>How many steps are done, by tutorial. Not there: not begun. All of them: over, or never needed.</summary>
    public Dictionary<string, int> Steps { get; set; } = new();
    /// <summary>Things seen since the start of those under way: what has been bought and used up still counts.</summary>
    public List<string> Seen { get; set; } = new();
    /// <summary>Those that the player has taken off the screen from the journal.</summary>
    public List<string> Hidden { get; set; } = new();
}

/// <summary>The host's: which missions begin, and how far they are.</summary>
public sealed class TutorialDesk
{
    private readonly TutorialState _state;

    public TutorialDesk(TutorialState state)
    {
        _state = state;
        state.Steps ??= new();
        state.Seen ??= new();
        state.Hidden ??= new();
    }

    public bool IsOver(Tutorial tutorial) => _state.Steps.TryGetValue(tutorial.Id, out var done) && done >= tutorial.Steps.Length;

    /// <summary>The missions to show, with the steps done.</summary>
    public Dictionary<string, int> Shown(ModuleId running) => Tutorials.All
        .Where(t => running.HasFlag(t.Needs) && _state.Steps.ContainsKey(t.Id))
        .ToDictionary(t => t.Id, t => Math.Clamp(_state.Steps[t.Id], 0, t.Steps.Length));

    /// <summary>What is worth looking for now: nothing, once all is learnt.</summary>
    public List<string> Wanted(ModuleId running) => Tutorials.All
        .Where(t => running.HasFlag(t.Needs) && !IsOver(t))
        .SelectMany(t => _state.Steps.TryGetValue(t.Id, out var done) ? t.Steps.Skip(Math.Max(0, done)).SelectMany(s => s.Proof) : t.Start.Concat(t.Steps.SelectMany(s => s.Proof)))
        .Distinct().ToList();

    /// <param name="facts">What there is now.</param>
    /// <returns>Whether anything has changed.</returns>
    public bool Look(ModuleId running, IReadOnlyCollection<string> facts)
    {
        var changed = false;
        foreach (var tutorial in Tutorials.All)
        {
            if (!running.HasFlag(tutorial.Needs) || IsOver(tutorial)) continue;
            if (!_state.Steps.TryGetValue(tutorial.Id, out var done))
            {
                if (Any(tutorial.Made, facts))
                {
                    // Made before there was a mission for it.
                    _state.Steps[tutorial.Id] = tutorial.Steps.Length;
                    changed = true;
                    continue;
                }
                if (!Any(tutorial.Start, facts)) continue;
                done = 0;
                _state.Steps[tutorial.Id] = 0;
                changed = true;
            }
            foreach (var fact in facts)
                if (!_state.Seen.Contains(fact) && tutorial.Steps.Any(s => Any(s.Proof, new[] { fact }))) _state.Seen.Add(fact);
            var now = Math.Max(0, done);
            for (var i = now; i < tutorial.Steps.Length; i++)
                if (tutorial.Steps[i].Work && Any(tutorial.Steps[i].Proof, _state.Seen)) now = i + 1;
            while (now < tutorial.Steps.Length && Any(tutorial.Steps[now].Proof, _state.Seen)) now++;
            if (now == done) continue;
            _state.Steps[tutorial.Id] = now;
            changed = true;
        }
        if (changed) _state.Seen.RemoveAll(fact => !Tutorials.All.Any(t => _state.Steps.ContainsKey(t.Id) && !IsOver(t) && t.Steps.Any(s => Any(s.Proof, new[] { fact }))));
        return changed;
    }

    private static bool Any(IEnumerable<string> proofs, IEnumerable<string> facts) => proofs.Any(p => facts.Any(f => Tutorials.Shows(p, f)));
}
