using HarmonyLib;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.PlayerScripts;

namespace GrossetoMod.Game;

/// <summary>
/// Whoever saves in Grosseto is written at the bus stop in Hyland Point. Without the mod the town
/// does not exist, and the save would start in the void.
/// </summary>
[HarmonyPatch(typeof(Player), nameof(Player.GetPlayerData))]
internal static class SafePosition
{
    private static void Postfix(PlayerData __result)
    {
        if (__result != null && TownWorld.IsInside(__result.Position)) __result.Position = TownTravel.HylandArrival + UnityEngine.Vector3.up;
    }
}
