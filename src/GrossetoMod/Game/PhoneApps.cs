using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.Game;

/// <summary>
/// The apps of the player's phone, shown somewhere else. The phone is really open meanwhile, only out of sight: so the apps
/// follow the game's own rules, and whatever is done in them is done on the phone. Each app goes back to its place before
/// the phone closes.
/// </summary>
internal sealed class PhoneApps
{
    /// <param name="Notices">The red dot, active while there is something new.</param>
    internal sealed record App(string Name, Sprite? Icon, Button Button, GameObject? Notices, TextMeshProUGUI? Count);

    private static bool _elsewhere;

    /// <summary>The phone is open only to lend an app to the laptop.</summary>
    public static bool OnLaptop { get; private set; }

    private RectTransform? _taken;
    private (int Index, Vector2 Low, Vector2 High, Vector2 At, Vector2 Size, Quaternion Turn, Vector3 Scale) _before;

    /// <summary>In the order of the phone, with those that other mods add.</summary>
    public static List<App> All()
    {
        var found = new List<App>();
        if (!PlayerSingleton<HomeScreen>.InstanceExists) return found;
        foreach (var button in PlayerSingleton<HomeScreen>.Instance.appIcons)
        {
            if (button == null || !button.gameObject.activeSelf) continue;
            var name = button.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
            if (name == null) continue;
            var notices = button.transform.Find("Notifications");
            found.Add(new App(name.text, button.transform.Find("Mask/Image")?.GetComponent<Image>()?.sprite, button,
                notices?.gameObject, notices?.Find("Text")?.GetComponent<TextMeshProUGUI>()));
        }
        return found;
    }

    /// <summary>Time and day as the phone shows them. Null without a phone.</summary>
    public static string? Time => PlayerSingleton<HomeScreen>.InstanceExists ? PlayerSingleton<HomeScreen>.Instance.timeText?.text : null;

    public static bool PhoneOpen => Singleton<GameplayMenu>.InstanceExists && Singleton<GameplayMenu>.Instance.IsOpen;

    /// <summary>The app that is open on the phone now. Null if none is, or if it is not one that can be moved.</summary>
    public RectTransform? Shown
    {
        get
        {
            var app = Phone.ActiveApp;
            if (app == null) return null;
            var place = app.GetComponent<RectTransform>();
            if (place == null || !PlayerSingleton<AppsCanvas>.InstanceExists) return null;
            return place == _taken || place.parent == PlayerSingleton<AppsCanvas>.Instance.canvas.transform ? place : null;
        }
    }

    /// <summary>The phone remembers the icon of the last app it opened.</summary>
    public static string ShownName => PlayerSingleton<HomeScreen>.InstanceExists
        ? PlayerSingleton<HomeScreen>.Instance.LastSelectedSelectable?.transform.Find("Label")?.GetComponent<TextMeshProUGUI>()?.text ?? "" : "";

    /// <summary>The player's hands must be free: the phone does not open over another screen.</summary>
    public bool Open(App app)
    {
        if (!Singleton<GameplayMenu>.InstanceExists || app.Button == null) return false;
        OnLaptop = true;
        var menu = Singleton<GameplayMenu>.Instance;
        if (menu.CurrentScreen != GameplayMenu.EGameplayScreen.Phone) menu.SetScreen(GameplayMenu.EGameplayScreen.Phone);
        if (!menu.IsOpen) menu.Open();
        if (!menu.IsOpen) return false;
        if (Phone.ActiveApp != null) PlayerSingleton<Phone>.Instance.RequestCloseApp();
        app.Button.onClick.Invoke();
        return Shown != null;
    }

    public void Take(RectTransform app, Transform holder, float scale)
    {
        GiveBack();
        var size = app.rect.size;
        _before = (app.GetSiblingIndex(), app.anchorMin, app.anchorMax, app.anchoredPosition, app.sizeDelta, app.localRotation, app.localScale);
        _taken = app;
        _elsewhere = true;
        app.SetParent(holder, false);
        app.anchorMin = app.anchorMax = new Vector2(0.5f, 0.5f);
        app.sizeDelta = size;
        app.anchoredPosition = Vector2.zero;
        app.localRotation = Quaternion.identity;
        app.localScale = Vector3.one * scale;
    }

    public void GiveBack()
    {
        _elsewhere = false;
        var app = _taken;
        _taken = null;
        if (app == null || !PlayerSingleton<AppsCanvas>.InstanceExists) return;
        app.SetParent(PlayerSingleton<AppsCanvas>.Instance.canvas.transform, false);
        app.SetSiblingIndex(_before.Index);
        (app.anchorMin, app.anchorMax, app.sizeDelta, app.anchoredPosition) = (_before.Low, _before.High, _before.Size, _before.At);
        (app.localRotation, app.localScale) = (_before.Turn, _before.Scale);
    }

    /// <summary>The way back out of an app.</summary>
    public static void CloseApp()
    {
        if (PlayerSingleton<Phone>.InstanceExists) PlayerSingleton<Phone>.Instance.RequestCloseApp();
    }

    public void PutAway()
    {
        GiveBack();
        CloseApp();
        if (PhoneOpen) Singleton<GameplayMenu>.Instance.Close();
        OnLaptop = false;
    }

    /// <summary>However it was closed: the next time it opens it is in the hand.</summary>
    public static void Settle()
    {
        if (!PhoneOpen) OnLaptop = false;
    }

    /// <summary>This list closes when one clicks outside it, and looks for the mouse with the phone's camera.</summary>
    [HarmonyPatch(typeof(CounterOfferProductSelector), nameof(CounterOfferProductSelector.IsMouseOverSelector))]
    private static class MouseOverSelector
    {
        private static bool Prefix(CounterOfferProductSelector __instance, ref bool __result)
        {
            if (!_elsewhere) return true;
            __result = RectTransformUtility.RectangleContainsScreenPoint(__instance.Container, GameInput.MousePosition, null);
            return false;
        }
    }
}
