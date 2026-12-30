using GrossetoMod.UI;
using S1API.Quests;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// The last mission in the journal. Every PC makes its own from what the host says, and neither the game nor S1API ever
/// saves it: the gang's own save is enough to have it back.
/// </summary>
internal sealed class GangQuest
{
    public enum Step { None, Go, Fight }

    private Page? _page;
    private Step _step;

    /// <param name="won">Why there is no step any more.</param>
    /// <returns>Whether the mission has just been completed.</returns>
    public bool Show(Step step, bool won, Func<string, string> text)
    {
        // The journal is emptied when the world closes.
        if (_page != null && _page.IsGone) (_page, _step) = (null, Step.None);
        if (step == _step) return false;
        var before = _step;
        _step = step;
        if (step == Step.Fight && _page != null)
        {
            _page.Next();
            return false;
        }
        var done = step == Step.None && won && before != Step.None;
        _page?.Close(done);
        _page = null;
        if (step == Step.None) return done;
        _page = Page.Open(text("gang.mission"), text("gang.mission.about"), text("gang.mission.go"), text("gang.mission.fight"));
        if (step == Step.Fight) _page.Next();
        return false;
    }

    public void Clear()
    {
        if (_page is { IsGone: false }) _page.Close(false);
        _page = null;
        _step = Step.None;
    }

    private sealed class Page : Quest
    {
        /// <summary>The class above asks for them before this one has any field of its own.</summary>
        private static string _title = "", _about = "";

        private QuestEntry _go = null!, _fight = null!;

        protected override string Title => _title;
        protected override string Description => _about;
        protected override bool AutoBegin => false;
        protected override Sprite? QuestIcon => Portrait.Of(BossNpc.Look.SaveId);

        public bool IsGone => ToS1() == null;

        public static Page Open(string title, string about, string go, string fight)
        {
            (_title, _about) = (title, about);
            var page = new Page();
            page._go = page.AddEntry(go);
            page._fight = page.AddEntry(fight);
            var quest = page.ToS1();
            quest.InitializeQuest("");
            // Out of the list that the game saves; the journal has one of its own.
            Il2CppScheduleOne.Quests.Quest.Quests.Remove(quest);
            quest.Begin(false);
            page._go.ToS1().SetState(Il2CppScheduleOne.Quests.EQuestState.Active, false);
            return page;
        }

        public void Next()
        {
            _go.ToS1().SetState(Il2CppScheduleOne.Quests.EQuestState.Completed, false);
            _fight.ToS1().SetState(Il2CppScheduleOne.Quests.EQuestState.Active, false);
        }

        public void Close(bool done)
        {
            // The second line completes the whole.
            if (done) _fight.ToS1().SetState(Il2CppScheduleOne.Quests.EQuestState.Completed, false);
            if (done) ToS1().Complete(false);
            else ToS1().Cancel(false);
            UnityEngine.Object.Destroy(ToS1().gameObject, 5f);
        }
    }
}
