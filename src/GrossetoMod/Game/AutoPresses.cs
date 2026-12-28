using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne.EntityFramework;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>The automatic presses in the world: prompt, moving head, light and screen. Every PC shows the same.</summary>
internal sealed class AutoPresses
{
    private const float ScanSeconds = 1f, StrokeSeconds = 5f, AudibleDistance = 9f;

    private sealed class Placed
    {
        public GameObject Object = null!;
        public Transform Model = null!, Head = null!, Cake = null!;
        public Renderer Light = null!;
        public TMP_Text? Screen;
        public AudioSource Sound = null!;
        public float RestHeight, Phase;
        public bool Lit;
    }

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Action<string> _onUsed;
    private readonly Dictionary<string, Placed> _placed = new();
    private readonly HashSet<string> _unusable = new();
    private float _nextScan;
    private AudioClip? _thud, _hiss;

    /// <summary>For the game, when somebody wants to pick a press up: the reason why not, or null.</summary>
    private static Func<string, string?>? _whyNotRemovable;

    /// <param name="onUsed">Gets the id of the press.</param>
    /// <param name="whyNotRemovable">Gets the id of the press; null if it can be picked up.</param>
    public AutoPresses(MelonLogger.Instance log, Localizer texts, Action<string> onUsed, Func<string, string?> whyNotRemovable)
    {
        _log = log;
        _texts = texts;
        _onUsed = onUsed;
        _whyNotRemovable = whyNotRemovable;
    }

    /// <summary>Placed objects die with their save.</summary>
    public void Forget()
    {
        _placed.Clear();
        _unusable.Clear();
    }

    public Transform? ModelOf(string id) => _placed.TryGetValue(id, out var press) && press.Object != null ? press.Model : null;

    /// <param name="stateOf">What is in a press; null for nothing.</param>
    /// <param name="minutesLeft">Of the running cycle.</param>
    public void Update(Func<string, AutoPress?> stateOf, Func<AutoPress, int> minutesLeft, Action<string> onRemoved)
    {
        if (Time.unscaledTime >= _nextScan)
        {
            _nextScan = Time.unscaledTime + ScanSeconds;
            foreach (var (id, place, item) in GameApi.PlacedWithId(StationItems.AutoPressId))
                if (!_placed.ContainsKey(id) && !_unusable.Contains(id)) Wire(id, place, item);
            foreach (var (id, press) in _placed.ToList())
            {
                if (press.Object == null)
                {
                    _placed.Remove(id);
                    onRemoved(id);
                }
                else ShowState(press, stateOf(id), minutesLeft);
            }
        }
        foreach (var (id, press) in _placed)
            if (press.Object != null) Move(press, stateOf(id) is { Queued: > 0 });
    }

    private void ShowState(Placed press, AutoPress? state, Func<AutoPress, int> minutesLeft)
    {
        var ready = state?.Ready ?? 0;
        press.Cake.gameObject.SetActive(state is { Empty: false });
        if (press.Lit != ready > 0)
        {
            press.Lit = ready > 0;
            StationModels.SetLight(press.Light, press.Lit);
        }
        if (press.Screen == null) return;
        var lines = new List<string>();
        if (state is { Queued: > 0 }) lines.Add(_texts.Get("autopress.screenQueue", state.Queued, minutesLeft(state)));
        if (ready > 0) lines.Add(_texts.Get("autopress.screenReady", ready));
        var text = lines.Count == 0 ? "-" : string.Join("\n", lines);
        if (press.Screen.text != text) press.Screen.text = text;
    }

    /// <summary>Down, a moment of pressure, and up again.</summary>
    private void Move(Placed press, bool working)
    {
        var height = press.Head.localPosition.y;
        if (!working && height >= press.RestHeight) return;
        var before = press.Phase;
        press.Phase = (press.Phase + Time.deltaTime / StrokeSeconds) % 1f;
        var down = press.Phase switch
        {
            < 0.25f => Mathf.SmoothStep(0f, 1f, press.Phase / 0.25f),
            < 0.65f => 1f,
            < 0.9f => Mathf.SmoothStep(1f, 0f, (press.Phase - 0.65f) / 0.25f),
            _ => 0f,
        };
        press.Head.localPosition = press.Head.localPosition with { y = press.RestHeight - down * StationModels.AutoTravel };
        if (before < 0.25f && press.Phase >= 0.25f) Play(press, _thud != null ? _thud : _thud = Sfx.Thud());
        if (before < 0.65f && press.Phase >= 0.65f) Play(press, _hiss != null ? _hiss : _hiss = Sfx.Hiss());
    }

    private static void Play(Placed press, AudioClip clip)
    {
        if (Vector3.Distance(press.Model.position, GameApi.PlayerPosition) < AudibleDistance) press.Sound.PlayOneShot(clip, 0.3f * GameApi.MasterVolume);
    }

    private void Wire(string id, string place, GameObject item)
    {
        try
        {
            ReachBox.RemoveHiddenTemplate(item);
            var parts = item.GetComponentsInChildren<Transform>(true);
            Transform Part(string name) => parts.First(t => t.name == name);
            var head = Part(StationModels.AutoHead);
            var model = head.parent;
            var screen = Part(StationModels.AutoScreen);
            foreach (var canvas in screen.GetComponentsInChildren<Canvas>(true)) canvas.enabled = true;
            var sound = model.gameObject.AddComponent<AudioSource>();
            sound.spatialBlend = 1f;
            sound.minDistance = 1f;
            sound.maxDistance = AudibleDistance;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.playOnAwake = false;
            ReachBox.Add(model, new Vector3(0f, 1.1f, -0.05f), new Vector3(1.95f, 2.2f, 0.95f), _texts.Get("autopress.use"), 3f, head, () => _onUsed(id));
            var title = parts.FirstOrDefault(t => t.name == "Title")?.GetComponent<TMP_Text>();
            if (title != null) title.text = _texts.Get("autopress.screenTitle");
            _placed[id] = new Placed
            {
                Object = item, Model = model, Head = head, Cake = Part(StationModels.AutoCake), Light = Part(StationModels.AutoLight).GetComponentInChildren<Renderer>(true),
                Screen = parts.FirstOrDefault(t => t.name == "Progress")?.GetComponent<TMP_Text>(), Sound = sound, RestHeight = head.localPosition.y,
            };
            _log.Msg($"Automatic press ready in {place} at {item.transform.position}");
        }
        catch (Exception e)
        {
            _unusable.Add(id);
            _log.Error($"An automatic press cannot be used: {e}");
        }
    }

    /// <summary>As with the game's own stations: first take what is inside.</summary>
    [HarmonyPatch(typeof(BuildableItem), nameof(BuildableItem.CanBeDestroyed))]
    private static class PickUpPatch
    {
        private static void Postfix(BuildableItem __instance, ref string reason, ref bool __result)
        {
            if (!__result || __instance.ItemInstance?.ID != StationItems.AutoPressId || _whyNotRemovable?.Invoke(__instance.GUID.ToString()) is not { } why) return;
            __result = false;
            reason = why;
        }
    }
}
