using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Net;
using GrossetoMod.UI;
using S1API.Quests;
using UnityEngine;
using EQuestState = Il2CppScheduleOne.Quests.EQuestState;

namespace GrossetoMod.Game;

/// <summary>
/// The load for the port in the game's own journal, with the time left like the bulk deals of the cartel. Like
/// <see cref="GangQuest"/>, every PC makes its own from what the host says and nobody saves it.
/// </summary>
internal sealed class ExportPage : Quest
{
    public enum Step { None, Fill, Sea, Money }

    /// <summary>The class above asks for them before this one has any field of its own.</summary>
    private static string _title = "", _about = "";

    private readonly List<QuestEntry> _lines = new();
    private Step _step;
    private string? _key;

    protected override string Title => _title;
    protected override string Description => _about;
    protected override bool AutoBegin => false;
    protected override Sprite? QuestIcon => Portrait.Of(PortNpc.Look.SaveId);

    public bool IsGone => ToS1() == null;

    public static Step StepOf(ExportNews news) => news.Product != null ? Step.Fill : news.AtSea ? Step.Sea : news.Money ? Step.Money : Step.None;

    /// <summary>Whether this page still tells the same story: after the money, or a refusal, another begins.</summary>
    public bool Follows(ExportNews news) => StepOf(news) is var step && (step > _step || step == _step && (step != Step.Fill || _key == KeyOf(news)));

    private static string KeyOf(ExportNews news) => $"{news.Product} {news.Units} {news.By}";

    public static ExportPage Open(ExportNews news, Func<string, object[], string> text)
    {
        (_title, _about) = (text("export.quest", Array.Empty<object>()), text("export.quest.about", Array.Empty<object>()));
        var page = new ExportPage { _key = KeyOf(news) };
        var crate = DropBox.Port.At + Vector3.up;
        // Who comes back to a load already at sea does not need the first line.
        if (news.Product != null) page._lines.Add(page.AddEntry(text("export.quest.fill", new object[] { news.Units, news.Product }), crate));
        page._lines.Add(page.AddEntry(text("export.quest.sea", Array.Empty<object>())));
        page._lines.Add(page.AddEntry(text("export.quest.money", Array.Empty<object>()), crate));
        var quest = page.ToS1();
        quest.AutoCompleteOnAllEntriesComplete = false;
        // A minute later than the host decides: the game would tell the others about a mission that they do not know by number.
        var end = news.By + 1;
        if (news.Product != null) quest.ConfigureExpiry(true, new Il2CppScheduleOne.GameTime.GameDateTime(end / GameClock.Day, end % GameClock.Day / 60 * 100 + end % 60));
        quest.InitializeQuest("");
        // Out of the list that the game saves; the journal has one of its own.
        Il2CppScheduleOne.Quests.Quest.Quests.Remove(quest);
        quest.Begin(false);
        page.Go(StepOf(news));
        return page;
    }

    public void Go(Step step)
    {
        if (step == _step) return;
        _step = step;
        var now = _lines.Count - 1 - (Step.Money - step);
        for (var i = 0; i < _lines.Count; i++)
        {
            var line = _lines[i].ToS1();
            var state = i < now ? EQuestState.Completed : i == now ? EQuestState.Active : EQuestState.Inactive;
            if (line.State != state) line.SetState(state, false);
        }
        var quest = ToS1();
        if (step != Step.Fill && quest.Expires)
        {
            quest.ConfigureExpiry(false, quest.Expiry);
            if (quest.journalEntry != null) quest.journalEntry.Find("Expiry")?.gameObject.SetActive(false);
        }
    }

    /// <param name="over">What the host said last. Null: the page goes in silence.</param>
    public void Close(ExportNews? over)
    {
        var quest = ToS1();
        if (over == null) quest.Cancel(false);
        else if (_step == Step.Money)
        {
            _lines[^1].ToS1().SetState(EQuestState.Completed, false);
            quest.Complete(false);
        }
        else if (_step == Step.Fill) quest.Expire(false);
        else quest.Fail(false);
        UnityEngine.Object.Destroy(quest.gameObject, 5f);
    }
}
