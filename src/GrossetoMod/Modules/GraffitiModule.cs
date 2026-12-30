using GrossetoMod.Core.Graffiti;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>Painting the walls of Grosseto. The walls and what is on them are there also with the module off, see <see cref="TownWalls"/>.</summary>
internal sealed class GraffitiModule : IGameModule
{
    public const string CanId = "spraypaint", CleanerId = "graffiticleaner";
    private const float LookSeconds = 1f;

    private static GraffitiModule? _open;

    private readonly MelonLogger.Instance _log;
    private readonly Dictionary<PaintWall, bool> _painted = new();
    private PaintWatch _watch = new();
    private string _round = "";
    private float _nextLook;

    public GraffitiModule(MelonLogger.Instance log) => _log = log;

    public ModuleId Id => ModuleId.Graffiti;

    /// <summary>The walls still free, for the maps: only for whoever has a can.</summary>
    /// <param name="inHand">Or it is enough to carry it.</param>
    public static IEnumerable<Vector3> Marks(bool inHand) => _open == null || !HasCan(inHand) ? Enumerable.Empty<Vector3>()
        : TownWalls.All.Where(w => w.Value != null && w.Value.DrawingStrokeCount == 0).Select(w => TownWorld.ToWorld(w.Key.Middle)).ToList();

    /// <summary>Where the first pair of officers goes tonight instead of its usual round. Host only.</summary>
    public static Beat? Round(int minute) => _open?._watch.Round(minute);

    public void OnStart()
    {
        _open = this;
        _painted.Clear();
        _watch = new PaintWatch();
        _round = "";
        _nextLook = 0f;
        _log.Msg("Module Graffiti: started");
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + LookSeconds;
        foreach (var (wall, surface) in TownWalls.All)
        {
            if (surface == null) continue;
            if (!surface.Editable) surface.Editable = true;
            if (GameApi.Role == SessionRole.Client || surface.CurrentEditor != null) continue;
            var painted = surface.DrawingStrokeCount > 0;
            // What was there when the save was opened is not news.
            if (painted && _painted.TryGetValue(wall, out var before) && !before)
            {
                _watch.Painted(wall, GameApi.Minute);
                _log.Msg($"Graffiti: {wall.Key} is painted");
            }
            _painted[wall] = painted;
        }
        var round = _watch.Round(GameApi.Minute)?.Name ?? "";
        if (round != _round && round.Length > 0) _log.Msg($"Graffiti: the officers go round by {round}");
        _round = round;
    }

    public void OnStop()
    {
        _open = null;
        foreach (var surface in TownWalls.All.Values)
            if (surface != null) surface.Editable = false;
        _log.Msg("Module Graffiti: stopped");
    }

    private static bool HasCan(bool inHand)
    {
        if (!PlayerSingleton<PlayerInventory>.InstanceExists) return false;
        var pockets = PlayerSingleton<PlayerInventory>.Instance;
        if (inHand) return pockets.isAnythingEquipped && pockets.equippedSlot?.ItemInstance?.ID == CanId;
        foreach (var slot in pockets.hotbarSlots)
            if (slot.ItemInstance?.ID == CanId) return true;
        return false;
    }
}
