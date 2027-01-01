using Il2CppScheduleOne.Dialogue;
using MelonLoader;
using S1API.Entities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Teaches a clerk of ours to sell skateboards as the one of Hyland Point does: the same words of the game, the same boards
/// at the same prices, the same payment in cash and the same trophy for the golden one. On every PC.
/// </summary>
internal static class SkateSeller
{
    /// <summary>After the choice has been added: that is the one that starts the sale.</summary>
    public static void Teach(ClerkNpc clerk, MelonLogger.Instance log)
    {
        var old = clerk.gameObject.GetComponentInChildren<DialogueController>(true);
        if (old == null) return;
        if (old.TryCast<DialogueController_SkateboardSeller>() is { } taught)
        {
            // Shops switched off and on again: the question is a new one.
            Sell(taught);
            return;
        }
        var seller = Object.FindObjectsOfType<DialogueController_SkateboardSeller>(true).Where(s => s._sellConversation != null && s.Options is { Count: > 0 }).OrderBy(s => s.name, StringComparer.Ordinal).FirstOrDefault();
        if (seller == null || old.Choices.Count == 0)
        {
            log.Warning("The game has no seller of skateboards to learn from");
            return;
        }
        var talk = old.gameObject;
        // The interaction would call both of them.
        old._interactable.onHovered.RemoveAllListeners();
        old._interactable.onInteractStart.RemoveAllListeners();
        var made = talk.AddComponent<DialogueController_SkateboardSeller>();
        (made._interactable, made.DialogueEnabled, made.UseDialogueBehaviour) = (old._interactable, old.DialogueEnabled, old.UseDialogueBehaviour);
        (made.Choices, made.GreetingOverrides, made.Options, made._sellConversation) = (old.Choices, old.GreetingOverrides, seller.Options, seller._sellConversation);
        Sell(made);
        if (talk.GetComponent<ControlledDialogueHandler>() is { } handler) handler.controller = made;
        Object.DestroyImmediate(old);
        log.Msg($"Shop skate: {made.Options.Count} boards, as sold by {seller.npc?.FirstName}");
    }

    /// <summary>All that one can ask this clerk is a skateboard.</summary>
    private static void Sell(DialogueController_SkateboardSeller clerk)
    {
        foreach (var choice in clerk.Choices) choice.Conversation = clerk._sellConversation;
    }
}
