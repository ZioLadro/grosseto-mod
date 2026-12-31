using GrossetoMod.Core.Shops;
using GrossetoMod.Core.Tutorials;
using S1API.Internal.Abstraction;
using S1API.Quests;
using S1API.Saveables;
using UnityEngine;
using EQuestState = Il2CppScheduleOne.Quests.EQuestState;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class TutorialSave : Saveable
{
    private static TutorialSave? _instance;

    [SaveableField("grossetomod_tutorials")]
    private TutorialState _state = new();

    public TutorialSave() => _instance = this;

    internal static TutorialState State => (_instance ??= new TutorialSave())._state ??= new TutorialState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new TutorialState();
    }
}

/// <summary>
/// A tutorial in the game's own journal, with its lines, sounds, markers and compass. Like <see cref="GangQuest"/>, every PC makes
/// its own from what the host says and nobody saves it: the steps done are in our save.
/// </summary>
internal sealed class TutorialPage : Quest
{
    /// <summary>The class above asks for them before this one has any field of its own.</summary>
    private static string _title = "", _about = "";

    /// <summary>The game's own hardware stores, and Oscar: where its missions point.</summary>
    private static readonly Vector3[] Hardware = { new(-15.3f, -3.72f, 138.33f), new(107.29f, 0.09f, 22.86f) };
    private static readonly Vector3 Oscar = new(-59.88f, -2.1f, 26.76f);

    private readonly List<QuestEntry> _lines = new();
    private readonly List<Vector3?> _marks = new();
    private Tutorial _tutorial = null!;
    private int _done;

    protected override string Title => _title;
    protected override string Description => _about;
    protected override bool AutoBegin => false;

    public bool IsGone => ToS1() == null;
    public bool Tracked => ToS1().IsTracked;

    /// <param name="done">Steps already done: they make no noise.</param>
    public static TutorialPage Open(Tutorial tutorial, int done, bool tracked, int xp, Func<string, string> text)
    {
        _title = text($"tutorial.{tutorial.Id}.title");
        _about = text($"tutorial.{tutorial.Id}.about");
        var page = new TutorialPage { _tutorial = tutorial };
        foreach (var step in tutorial.Steps)
        {
            var at = Place(step.Spot);
            page._marks.Add(at);
            page._lines.Add(page.AddEntry(text($"tutorial.{tutorial.Id}.{step.Key}"), at));
        }
        var quest = page.ToS1();
        // The host says when it is over, and tells everybody.
        quest.AutoCompleteOnAllEntriesComplete = false;
        quest.CompletionXP = xp;
        // The star on yellow of the game's tutorials.
        var model = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.Quests.Quest_WeNeedToCook>(true);
        if (model != null && model.IconPrefab != null) quest.IconPrefab = model.IconPrefab;
        quest.InitializeQuest("");
        // Out of the list that the game saves; the journal has one of its own.
        Il2CppScheduleOne.Quests.Quest.Quests.Remove(quest);
        quest.Begin(false);
        page.Go(done);
        if (!tracked) quest.SetIsTracked(false);
        return page;
    }

    public void Go(int done)
    {
        for (; _done < done; _done++) _lines[_done].ToS1().SetState(EQuestState.Completed, false);
        if (_done < _lines.Count && _lines[_done].ToS1().State != EQuestState.Active) _lines[_done].ToS1().SetState(EQuestState.Active, false);
    }

    /// <summary>Whoever is in the other town is sent to the bus first.</summary>
    public void Point()
    {
        if (_done >= _lines.Count || Place(_tutorial.Steps[_done].Spot) is not { } at || _marks[_done] is { } now && Vector3.Distance(now, at) < 1f) return;
        _marks[_done] = at;
        _lines[_done].POIPosition = at;
    }

    /// <param name="learnt">Over, with the game's sound and experience. If not, it goes in silence.</param>
    public void Close(bool learnt)
    {
        if (learnt)
        {
            Go(_lines.Count);
            ToS1().Complete(false);
        }
        else ToS1().Cancel(false);
        UnityEngine.Object.Destroy(ToS1().gameObject, 5f);
    }

    private static Vector3? Place(TutorialSpot spot)
    {
        if (spot == TutorialSpot.None) return null;
        var me = GameApi.PlayerPosition;
        if (TownWorld.IsInside(me)) return spot switch
        {
            TutorialSpot.Hardware => Shop(TownShops.Furniture),
            TutorialSpot.Market => Shop(TownShops.Market),
            _ => TownWorld.ToWorld(Core.Map.PiazzaDante.BusStop),
        };
        return spot switch
        {
            TutorialSpot.Hardware => Hardware.OrderBy(at => Vector3.Distance(at, me)).First(),
            TutorialSpot.Market => TownTravel.HylandStop,
            _ => Oscar,
        };
    }

    private static Vector3 Shop(string shop) => TownWorld.ToWorld(ClerkNpc.FrontOf(shop).Customer);
}
