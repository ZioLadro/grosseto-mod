using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs.CharacterClasses;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Somebody of ours who finds employees as Manny does in Hyland Point: his own words, his fees, his choice of properties.
/// From the rank that opens the black market there.
/// </summary>
internal sealed class Recruiter
{
    private const string Talk = "Fixer_OfferEmployee";

    private readonly DialogueController.DialogueChoice _choice;
    private readonly ControlledDialogueHandler _handler;
    private readonly DialogueController _own;
    private readonly DialogueController_Fixer _fixer;

    private Recruiter(DialogueController.DialogueChoice choice, ControlledDialogueHandler handler, DialogueController own, DialogueController_Fixer fixer)
    {
        _choice = choice;
        _handler = handler;
        _own = own;
        _fixer = fixer;
    }

    /// <returns>Null if the game has no such dialogue any more.</returns>
    public static Recruiter? Hire(ClerkNpc clerk, string words)
    {
        var npc = clerk.ToS1();
        var handler = npc.GetComponentInChildren<ControlledDialogueHandler>(true);
        if (handler == null || Conversation() is not { } talk) return null;
        Recruiter? recruiter = null;
        var choice = Townsfolk.AddChoice(clerk, words, () => recruiter?.TakeOver());
        if (choice == null) return null;
        choice.Conversation = talk;
        // Switched off, so that it does nothing by itself: only the dialogue asks it what to say.
        var mind = new GameObject("GrossetoMod_Recruiter");
        mind.SetActive(false);
        mind.transform.SetParent(handler.transform, false);
        var fixer = mind.AddComponent<DialogueController_Fixer>();
        fixer.npc = npc;
        fixer.handler = handler;
        return recruiter = new Recruiter(choice, handler, handler.controller, fixer);
    }

    public void Update(bool atWork)
    {
        if (_handler == null || _fixer == null) return;
        _choice.Enabled = atWork && Known;
        if (_handler.controller == _fixer && !_handler.IsDialogueInProgress) _handler.controller = _own;
    }

    private static bool Known => NetworkSingleton<DarkMarket>.InstanceExists && NetworkSingleton<LevelManager>.InstanceExists
        && NetworkSingleton<LevelManager>.Instance.GetFullRank().GetRankIndex() >= NetworkSingleton<DarkMarket>.Instance.UnlockRank.GetRankIndex();

    private void TakeOver() => _handler.controller = _fixer;

    private static Conversation? Conversation()
    {
        var manny = Object.FindObjectOfType<Fixer>(true);
        var choices = manny == null ? null : manny.GetComponentInChildren<DialogueController>(true)?.Choices;
        for (var i = 0; i < (choices?.Count ?? 0); i++)
            if (choices![i].Conversation is { } talk && talk.name == Talk) return talk;
        return null;
    }
}
