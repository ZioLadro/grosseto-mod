using HarmonyLib;
using Il2CppScheduleOne.Messaging;

namespace GrossetoMod.Game;

/// <summary>The game only hides, with the cross in the list, the conversations that show the relation: the one of the boss does not.</summary>
[HarmonyPatch(typeof(MSGConversation), nameof(MSGConversation.SetEntryVisibility))]
internal static class HiddenTalk
{
    private static void Prefix(MSGConversation __instance, bool v, out bool __state)
    {
        __state = !v && !__instance._sender._displayRelationshipInfo && __instance._sender._name == BossNpc.Look.Name;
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
