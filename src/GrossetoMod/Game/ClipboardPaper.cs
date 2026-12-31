using HarmonyLib;
using Il2CppScheduleOne.Tools;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// The town is so far from the middle of the game's map that the clipboard's writing sinks into its paper.
/// While it is opened in town the writing stands about a millimetre off; elsewhere it stays where the game puts it.
/// </summary>
[HarmonyPatch(typeof(ManagementClipboard), nameof(ManagementClipboard.Open))]
internal static class ClipboardPaper
{
    private const float Off = 0.0026f;

    private static Transform? _writing;
    private static float _native;

    private static void Prefix(ManagementClipboard __instance)
    {
        if (_writing == null)
        {
            _writing = __instance.ClipboardTransform.Find("ManagementInterface");
            if (_writing == null) return;
            _native = _writing.localPosition.z;
        }

        var at = _writing.localPosition;
        var inTown = GameApi.PlayerPosition.x > TownWorld.Origin.x / 2f;
        _writing.localPosition = new Vector3(at.x, at.y, inTown ? _native + Off : _native);
    }
}
