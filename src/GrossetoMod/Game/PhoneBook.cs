using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Sting;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Localization;
using Il2CppScheduleOne.Messaging;
using Il2CppScheduleOne.Quests;
using Il2CppScheduleOne.UI.Phone.Messages;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using GameNpc = Il2CppScheduleOne.NPCs.NPC;

namespace GrossetoMod.Game;

/// <summary>
/// What the phone calls the clients of the town: a number until they tell the player who they are, then their name.
/// The conversation is the same all along. The game does not save what is changed here, so a save without the mod is
/// not affected. Every PC does it for itself; the host knows who is saved.
/// </summary>
internal sealed class PhoneBook
{
    private const float Seconds = 0.5f;
    /// <summary>The game's own.</summary>
    private const float BadgeGap = 225f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    /// <summary>What the host says. Null on the host's own PC, and until it has answered.</summary>
    private PhoneState? _told;
    /// <summary>The digits each spare conversation had when last seen.</summary>
    private readonly Dictionary<int, string> _digits = new();
    private float _next;
    private bool _broken;

    public PhoneBook(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
        ContractNamePatch.NameOf = id => IsSaved(id) ? null : NumberOf(id);
        ContractNamePatch.Failed = e => log.Error($"An appointment keeps the client's name: {e}");
    }

    public bool IsSaved(string clientId) =>
        GameApi.Role == SessionRole.Client ? _told?.Saved.Contains(clientId) == true : ClientsSave.State.Saved.Contains(clientId);

    public string NumberOf(string clientId) => Unknown(ClientBook.Of(clientId).Number);

    public void Receive(PhoneState state)
    {
        _told = state;
        Refresh();
    }

    public void Forget()
    {
        _told = null;
        _digits.Clear();
        _next = 0f;
    }

    /// <summary>With the modules on or off: the conversations are in the phone either way.</summary>
    public void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Seconds;
        Refresh();
    }

    public void Refresh()
    {
        if (_broken || !PlayerSingleton<MessagesApp>.InstanceExists) return;
        try
        {
            foreach (var npc in S1API.Entities.NPC.All)
            {
                if (npc is not (ClientNpc or SpareNpc) || npc.gameObject == null || npc.ToS1() is not { MSGConversation: { } talk } game) continue;
                if (npc is ClientNpc client)
                {
                    var saved = IsSaved(client.Look.ClientId);
                    Call(talk, saved ? client.Look.Name : NumberOf(client.Look.ClientId), saved ? game.MugshotSprite : null);
                }
                else Follow(talk, ((SpareNpc)npc).Line);
            }
        }
        catch (Exception e)
        {
            _broken = true;
            _log.Error($"The phone cannot hide the names: {e}");
        }
    }

    private void Follow(MSGConversation talk, int line)
    {
        var digits = DigitsOf(line);
        // Somebody else's messages: they go with the old number.
        if (_digits.TryGetValue(line, out var before) && before != digits && talk.uiCreated) talk.ResetConversation();
        _digits[line] = digits;
        Call(talk, digits.Length == 0 ? _texts.Get("sting.name") : Unknown(digits), null);
        // Not used yet. The first message shows it.
        if (talk.uiCreated && talk.EntryVisible && talk.MessageHistoryCount == 0) talk.SetEntryVisibility(false);
    }

    private string DigitsOf(int line)
    {
        if (GameApi.Role == SessionRole.Client) return _told?.Lines.ElementAtOrDefault(line) ?? "";
        return StingSave.State.Lines.ElementAtOrDefault(line)?.Digits ?? "";
    }

    private string Unknown(string digits) => _texts.Get("sting.number", digits);

    /// <param name="face">Null for a number without a contact.</param>
    private static void Call(MSGConversation talk, string name, Sprite? face)
    {
        if (face == null) name = $"{HidingPatch.Small}{name}</size>";
        var sender = talk._sender;
        if (sender._name == name && sender._displayRelationshipInfo == (face != null)) return;
        sender._name = name;
        sender._icon = face != null ? face : PlayerSingleton<MessagesApp>.Instance.BlankAvatarSprite;
        // How much they like the player, and what they want, would give them away.
        sender._displayRelationshipInfo = face != null;
        talk._sender = sender;
        if (!talk.uiCreated) return;
        talk.SetIsKnown(true);
        // The game places the badge after the name once only, when it creates the entry.
        var label = talk.entry.Find("Name")?.GetComponent<TextMeshProUGUI>();
        var badge = talk.entry.Find("Category")?.GetComponent<RectTransform>();
        if (label != null && badge != null) badge.anchoredPosition = new Vector2(BadgeGap + label.preferredWidth, badge.anchoredPosition.y);
    }
}

/// <summary>The game only hides, with the cross in the list, the conversations that show the relation: numbers without a name do not.</summary>
[HarmonyPatch(typeof(MSGConversation), nameof(MSGConversation.SetEntryVisibility))]
internal static class HidingPatch
{
    /// <summary>How the name of a number begins. At full size the digits, which are what matters, do not fit in the list nor in a notification.</summary>
    internal const string Small = "<size=70%>";

    private static void Prefix(MSGConversation __instance, bool v, out bool __state)
    {
        __state = !v && !__instance._sender._displayRelationshipInfo && (__instance._sender._name?.StartsWith(Small) == true || __instance._sender._name == BossNpc.Look.Name);
        if (__state) ShowRelation(__instance, true);
    }

    private static void Postfix(MSGConversation __instance, bool __state)
    {
        if (__state) ShowRelation(__instance, false);
    }

    private static void ShowRelation(MSGConversation talk, bool shown)
    {
        var sender = talk._sender;
        sender._displayRelationshipInfo = shown;
        talk._sender = sender;
    }
}

/// <summary>An appointment writes the client's name in the journal, on the screen and on the map: a number has none until they meet.</summary>
[HarmonyPatch(typeof(Contract), nameof(Contract.UpdateTiming))]
internal static class ContractNamePatch
{
    /// <summary>What to call a client of the town, or null for the name.</summary>
    internal static Func<string, string?>? NameOf { get; set; }
    internal static Action<Exception>? Failed { get; set; }

    /// <summary>The game calls this at the end of the creation, before anything is shown, and then every minute.</summary>
    private static void Postfix(Contract __instance)
    {
        try
        {
            if (__instance.Customer == null || __instance.Customer.GetComponent<GameNpc>() is not { } npc || npc == null) return;
            if (!npc.ID.StartsWith(ClientLook.Prefix) || NameOf?.Invoke(npc.ID[ClientLook.Prefix.Length..]) is not { } number) return;
            var names = new[] { npc.LongDisplayName, npc.ShortDisplayName, npc.FirstName }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToArray();
            foreach (var key in KeysOf(__instance._localizedTitle, names)) __instance.SetTitleReplacement(key, number);
            foreach (var key in KeysOf(__instance._localizedDescription, names)) __instance.SetDescriptionReplacement(key, number);
            foreach (var entry in __instance.Entries)
                foreach (var key in KeysOf(entry._localizedTitle, names)) entry.SetTitleReplacement(key, number);
        }
        catch (Exception e)
        {
            NameOf = null;
            Failed?.Invoke(e);
        }
    }

    private static List<string> KeysOf(SmartLocalizedString? text, string[] names)
    {
        var keys = new List<string>();
        if (text?._replacements == null) return keys;
        foreach (var pair in text._replacements)
            if (pair.Value != null && names.Contains(pair.Value.Trim())) keys.Add(pair.Key);
        return keys;
    }
}
