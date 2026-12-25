using System.Collections;
using MelonLoader;
using PrimaMod.Helpers;
using UnityEngine;
using UnityEngine.InputSystem;
#if MONO
using FishNet;
using ScheduleOne;
using ScheduleOne.UI;
#else
using Il2CppFishNet;
using Il2CppScheduleOne;
using Il2CppScheduleOne.UI;
#endif

[assembly: MelonInfo(
    typeof(PrimaMod.PrimaMod),
    PrimaMod.BuildInfo.Name,
    PrimaMod.BuildInfo.Version,
    PrimaMod.BuildInfo.Author
)]
[assembly: MelonColor(1, 255, 0, 0)]
[assembly: MelonGame("TVGS", "Schedule I")]

// Specify platform domain based on build target (remove this if your mod supports both via S1API)
#if MONO
[assembly: MelonPlatformDomain(MelonPlatformDomainAttribute.CompatibleDomains.MONO)]
#else
[assembly: MelonPlatformDomain(MelonPlatformDomainAttribute.CompatibleDomains.IL2CPP)]
#endif

namespace PrimaMod;

public static class BuildInfo
{
    public const string Name = "PrimaMod";
    public const string Description = "does stuff i guess";
    public const string Author = "me";
    public const string Version = "1.0.0";
}

public class PrimaMod : MelonMod
{
    private static MelonLogger.Instance Logger;
    private static MelonPreferences_Entry<Key> _messageKey;

    public override void OnInitializeMelon()
    {
        Logger = LoggerInstance;

        // Salvato in UserData/MelonPreferences.cfg, dove il tasto si può cambiare
        var category = MelonPreferences.CreateCategory("PrimaMod");
        _messageKey = category.CreateEntry("MessageKey", Key.F8, "Tasto del messaggio");

        Logger.Msg($"PrimaMod initialized, tasto messaggio: {_messageKey.Value}");
    }

    public override void OnUpdate()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || _messageKey.Value == Key.None)
            return;
        if (!keyboard[_messageKey.Value].wasPressedThisFrame || GameInput.IsTyping)
            return;

        ShowMessage("PrimaMod", "Hai premuto il tasto rapido!");
    }

    private static void ShowMessage(string title, string text)
    {
        // Le notifiche esistono solo dentro una partita, non nel menu principale
        if (!NotificationsManager.InstanceExists)
        {
            Logger.Msg("Tasto premuto, ma le notifiche non sono disponibili: entra in una partita");
            return;
        }

        NotificationsManager.Instance.SendNotification(title, text, null, 5f, true);
        Logger.Msg($"Notifica mostrata: {text}");
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        Logger.Debug($"Scene loaded: {sceneName}");
        if (sceneName == "Main")
        {
            Logger.Debug("Main scene loaded, waiting for player");
            MelonCoroutines.Start(Utils.WaitForPlayer(DoStuff()));
        }
    }

    private IEnumerator DoStuff()
    {
        Logger.Msg("Player ready, doing stuff...");
        yield return new WaitForSeconds(2f);
        Logger.Msg("Did some stuff!");
    }
}
