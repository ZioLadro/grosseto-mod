using GrossetoMod.Core.Map;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.ObjectScripts;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The lit board that announces the curfew, by the bus stop. A copy of one of the game's, and on the game's own list:
/// the game writes on it as on the others. On every PC.
/// </summary>
internal static class CurfewBoards
{
    private static VMSBoard? _board;

    public static void Create(MelonLogger.Instance log)
    {
        Remove();
        if (NetworkSingleton<CurfewManager>.Instance is not { } law || law == null) return;
        var model = law.VMSBoards?.FirstOrDefault(b => b != null);
        if (model == null)
        {
            log.Warning("Town: the game has no curfew board to copy");
            return;
        }
        // The copy shows what the others are showing now, or stays hidden like them.
        var copy = Object.Instantiate(model.gameObject);
        copy.name = "GrossetoMod_CurfewBoard";
        copy.transform.SetPositionAndRotation(TownWorld.ToWorld(PiazzaDante.Board), Quaternion.Euler(0f, PiazzaDante.BoardDegrees, 0f));
        _board = copy.GetComponent<VMSBoard>();
        law.VMSBoards = new Il2CppReferenceArray<VMSBoard>(law.VMSBoards!.Append(_board).ToArray());
    }

    /// <summary>The game does not check whether a board on its list is still there.</summary>
    public static void Remove()
    {
        if (_board is not { } board) return;
        _board = null;
        if (NetworkSingleton<CurfewManager>.Instance is { } law && law != null && law.VMSBoards != null)
            law.VMSBoards = new Il2CppReferenceArray<VMSBoard>(law.VMSBoards.Where(b => b != null && b.Pointer != board.Pointer).ToArray());
        if (board != null) Object.Destroy(board.gameObject);
    }
}
