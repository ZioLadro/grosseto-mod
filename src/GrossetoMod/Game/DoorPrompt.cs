using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Interaction;
using S1API.Entities;
using UnityEngine.Events;

namespace GrossetoMod.Game;

/// <summary>
/// Borrows the game's own talk prompt on a character, which works at any distance, and points it
/// at our screen instead of the usual small talk. Local to each PC.
/// </summary>
internal sealed class DoorPrompt
{
    private readonly NPC _npc;
    private readonly string _text;
    private readonly Action _onUsed;
    private InteractableObject? _prompt;
    private UnityEvent? _oldHovered, _oldStarted;

    public DoorPrompt(NPC npc, string text, Action onUsed)
    {
        _npc = npc;
        _text = text;
        _onUsed = onUsed;
    }

    public void Take()
    {
        if (_prompt != null) return;
        var controller = _npc.gameObject.GetComponentInChildren<DialogueController>(true);
        _prompt = controller == null ? null : controller._interactable;
        if (_prompt == null) throw new InvalidOperationException($"{_npc.ID} has no talk prompt");
        _oldHovered = _prompt.onHovered;
        _oldStarted = _prompt.onInteractStart;
        _prompt.onHovered = new UnityEvent();
        _prompt.onInteractStart = new UnityEvent();
        _prompt.onInteractStart.AddListener((UnityAction)_onUsed);
        Refresh();
    }

    public void Refresh()
    {
        if (_prompt == null) return;
        _prompt.SetMessage(_text);
        _prompt.SetInteractableState(InteractableObject.EInteractableState.Default);
    }

    public void Return()
    {
        if (_prompt == null) return;
        _prompt.onHovered = _oldHovered;
        _prompt.onInteractStart = _oldStarted;
        _prompt = null;
    }
}
