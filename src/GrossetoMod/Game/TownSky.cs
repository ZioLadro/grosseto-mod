using HarmonyLib;
using Il2CppScheduleOne.Weather;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// The same sky as in Hyland Point. The game works out sky and weather from where the camera stands, and only within its own map:
/// further away it finds no weather, and hour and light stay as they were. So, for the sky only, whoever is in Grosseto still
/// stands at the bus stop of Hyland Point.
/// </summary>
[HarmonyPatch(typeof(EnvironmentManager))]
internal static class TownSky
{
    [HarmonyPatch(nameof(EnvironmentManager.DetermineWeatherVolumeWithTarget)), HarmonyPrefix]
    private static void Determine(ref Vector3 playerPosition) => Stand(ref playerPosition);

    [HarmonyPatch(nameof(EnvironmentManager.CalculateWeatherBlendsFromVolumes)), HarmonyPrefix]
    private static void Blend(ref Vector3 playerPosition) => Stand(ref playerPosition);

    /// <summary>Rain and thunder are heard as at the bus stop, muffled under a roof of the town.</summary>
    [HarmonyPatch(typeof(WeatherVolume), nameof(WeatherVolume.UpdateVolume)), HarmonyPrefix]
    private static void Hear(ref Vector3 playerPosition, ref float enclosureBlend)
    {
        if (!TownWorld.IsInside(playerPosition)) return;
        Stand(ref playerPosition);
        enclosureBlend = TownRain.Covered;
    }

    private static void Stand(ref Vector3 position)
    {
        if (TownWorld.IsInside(position)) position = TownTravel.HylandArrival + Vector3.up;
    }
}
