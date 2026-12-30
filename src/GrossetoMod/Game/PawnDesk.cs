using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.NPCs.CharacterClasses;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.VoiceOver;
using UnityEngine;
using Line = Il2CppScheduleOne.UI.PawnShopInterface.EPawnShopOwnerLine;
using Person = Il2CppScheduleOne.NPCs.NPC;

namespace GrossetoMod.Game;

/// <summary>
/// The pawn shop screen of the game with our clerk on the other side. The game talks to Mick by name, so while ours is
/// serving the lines, the faces and the anger meant for Mick go to ours. Mick keeps an anger of his own.
/// </summary>
internal static class PawnDesk
{
    /// <summary>What the game takes off every minute.</summary>
    private const float Calm = 1f / 720f;

    private static Person? _clerk, _cross;
    /// <summary>The texts of the screen, and what was in those that name Mick.</summary>
    private static Il2CppTMPro.TMP_Text[] _labels = Array.Empty<Il2CppTMPro.TMP_Text>();
    private static readonly Dictionary<Il2CppTMPro.TMP_Text, string> _names = new();
    private static float _ours, _micks;
    private static int _left, _opened;

    private static int Day => S1API.GameTime.TimeManager.ElapsedDays;

    private static int Now => Core.Clients.GameClock.Absolute(Day, S1API.GameTime.TimeManager.CurrentTime);

    private static bool Serving => _clerk != null;

    /// <summary>Thrown out until midnight.</summary>
    public static bool Offended => ServicesSave.State.AngryDay == Day;

    /// <summary>False if the game has no such screen, or it is in use.</summary>
    public static bool Open(Person clerk)
    {
        if (!Singleton<PawnShopInterface>.InstanceExists || Singleton<PawnShopInterface>.Instance is not { IsOpen: false } screen) return false;
        _micks = screen.NPCAnger;
        _opened = Now;
        _ours = Math.Max(0f, _ours - (_opened - _left) * Calm);
        _clerk = clerk;
        screen.NPCAnger = _ours;
        screen.Open();
        _labels = screen.Canvas.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(true);
        return true;
    }

    /// <summary>Every frame: gives the screen back to Mick as soon as it is closed.</summary>
    public static void Update()
    {
        if (!Serving)
        {
            Cool();
            return;
        }
        var there = Singleton<PawnShopInterface>.InstanceExists;
        if (there && Singleton<PawnShopInterface>.Instance.IsOpen)
        {
            Rename(Singleton<PawnShopInterface>.Instance.PawnShopNPC.FirstName, _clerk!.FirstName);
            return;
        }
        _clerk = null;
        _left = Now;
        foreach (var (label, text) in _names)
            if (label != null) label.text = text;
        _names.Clear();
        _labels = Array.Empty<Il2CppTMPro.TMP_Text>();
        if (!there) return;
        _ours = Singleton<PawnShopInterface>.Instance.NPCAnger;
        Singleton<PawnShopInterface>.Instance.NPCAnger = Math.Max(0f, _micks - (_left - _opened) * Calm);
    }

    /// <summary>At closing time. Whoever is haggling may finish.</summary>
    public static void Shut()
    {
        if (Serving && Singleton<PawnShopInterface>.Instance is { IsOpen: true, CurrentState: PawnShopInterface.EState.WaitingForOffer } screen) screen.Close();
    }

    public static void Stop()
    {
        if (Serving && Singleton<PawnShopInterface>.InstanceExists && Singleton<PawnShopInterface>.Instance.IsOpen) Singleton<PawnShopInterface>.Instance.Close();
        Update();
    }

    public static void Forget()
    {
        _clerk = _cross = null;
        _names.Clear();
        _ours = _micks = 0f;
        _left = _opened = 0;
    }

    /// <summary>Every frame: the game writes them when their part of the screen appears.</summary>
    private static void Rename(string mick, string name)
    {
        foreach (var label in _labels)
        {
            if (label == null || label.text is not { } text || !text.Contains(mick)) continue;
            _names[label] = text;
            label.text = text.Replace(mick, name);
        }
    }

    /// <summary>The face goes back to normal by itself, as the anger goes.</summary>
    private static void Cool()
    {
        if (_cross == null || Offended || _ours - (Now - _left) * Calm >= 0.5f) return;
        Relax(_cross);
        _cross = null;
    }

    private static void Relax(Person clerk)
    {
        clerk.Avatar.EmotionManager.RemoveEmotionOverride("pawn_angry");
        clerk.Avatar.EmotionManager.RemoveEmotionOverride("pawn_annoyed");
    }

    /// <summary>As the game does it for Mick, with our clerk.</summary>
    private static void Anger(PawnShopInterface screen, float change)
    {
        var clerk = _clerk!;
        screen.NPCAnger = Mathf.Clamp01(screen.NPCAnger + change);
        var face = clerk.Avatar.EmotionManager;
        if (screen.NPCAnger >= 0.8f) face.AddEmotionOverride("Angry", "pawn_angry", 0f, 2);
        else if (screen.NPCAnger >= 0.5f) face.AddEmotionOverride("Annoyed", "pawn_annoyed", 0f, 1);
        else Relax(clerk);
        _cross = screen.NPCAnger >= 0.5f ? clerk : null;
        if (screen.NPCAnger < 1f) return;
        ServicesSave.State.AngryDay = Day;
        Say(screen.PawnShopNPC, Line.Angered, 0f);
        if (UnityEngine.Random.Range(0f, 1f) > 0.5f) clerk.Behaviour.CombatBehaviour.SetTargetAndEnable_Server(Player.Local.NetworkObject);
        screen.Close();
    }

    private static void Say(Mick mick, Line line, float amount)
    {
        var text = mick._pawnShopLines.GetRandomString(line);
        if (amount > 0f) text = text.Replace("{Amount}", MoneyManager.FormatAmount(amount));
        _clerk!.DialogueHandler.ShowRawWorldspaceText(text, line is Line.Offer or Line.Counter ? 30f : 3f);
        EVOLineType? voice = line switch
        {
            Line.Think => EVOLineType.Think,
            Line.FinalizeDeal => EVOLineType.Acknowledge,
            Line.Refuse => EVOLineType.No,
            Line.Angered => EVOLineType.Angry,
            _ => null,
        };
        if (voice is { } sound) _clerk.PlayVO(sound);
    }

    [HarmonyPatch(typeof(Mick), nameof(Mick.SayPawnshopLine), typeof(Line), typeof(float))]
    private static class LinePatch
    {
        private static bool Prefix(Mick __instance, Line lineType, float amount)
        {
            if (!Serving) return true;
            Say(__instance, lineType, amount);
            return false;
        }
    }

    [HarmonyPatch(typeof(PawnShopInterface), nameof(PawnShopInterface.ChangeAnger))]
    private static class AngerPatch
    {
        private static bool Prefix(PawnShopInterface __instance, float change)
        {
            if (!Serving) return true;
            Anger(__instance, change);
            return false;
        }
    }

    [HarmonyPatch(typeof(PawnShopInterface), nameof(PawnShopInterface.EndNegotiation))]
    private static class BreakPatch
    {
        private static void Postfix()
        {
            if (Serving) _clerk!.DialogueHandler.HideWorldspaceDialogue();
        }
    }
}
