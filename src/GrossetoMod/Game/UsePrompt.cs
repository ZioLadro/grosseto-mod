using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.Interaction;
using UnityEngine;
using UnityEngine.Events;

namespace GrossetoMod.Game;

/// <summary>
/// The game's "press E" prompt, on an object with a collider. S1API 3.3.0 has a builder for this,
/// but on game 0.4.8 it leaves the default message empty: the component then fails in Awake,
/// Unity disables it and the game never selects it.
/// </summary>
internal sealed class UsePrompt
{
    private readonly InteractableObject _prompt;

    /// <param name="holder">Must be inactive, so the component starts only once it is complete.</param>
    public UsePrompt(GameObject holder, string message, float range, Transform? textPosition, Action onUsed)
    {
        if (holder.activeSelf) throw new ArgumentException("The object must be inactive", nameof(holder));
        var text = new LocalizableString();
        text.SetNonLocalizedString(message);
        text.SetMode(LocalizableString.EMode.NonLocalized);

        _prompt = holder.AddComponent<InteractableObject>();
        _prompt._defaultMessage = text;
        _prompt._legacyDefaultMessage = "";
        _prompt.interactionType = InteractableObject.EInteractionType.Key_Press;
        _prompt.interactionState = InteractableObject.EInteractableState.Default;
        _prompt.MaxInteractionRange = range;
        _prompt.Priority = 5;
        _prompt.LimitInteractionAngle = false;
        if (textPosition != null) _prompt.displayLocationPoint = textPosition;
        _prompt.onHovered ??= new UnityEvent();
        _prompt.onInteractStart ??= new UnityEvent();
        _prompt.onInteractEnd ??= new UnityEvent();
        _prompt.onInteractStart.AddListener((UnityAction)onUsed);
        _prompt.SetMessage(message);
        holder.SetActive(true);
    }

    /// <summary>False once the object it belongs to has been destroyed.</summary>
    public bool Exists => _prompt != null;

    /// <summary>False if the game's component failed to start: the prompt would never appear.</summary>
    public bool Works => _prompt != null && _prompt.enabled;

    public Vector3 Position => _prompt.transform.position;
}
