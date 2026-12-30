using GrossetoMod.Core.Graffiti;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Graffiti;
using Il2CppScheduleOne.Levelling;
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

    /// <summary>A writing of the gang as it was left, and whether somebody is painting on it.</summary>
    private sealed class Theirs
    {
        public List<Line> Lines { get; init; } = new();
        public bool Marked { get; init; }
        public bool Open { get; set; }
    }

    /// <summary>A writing of the gang is gone. True if painted over, false if cleaned. Host only.</summary>
    public static event Action<bool>? WritingGone;

    private readonly MelonLogger.Instance _log;
    private readonly MuralOrders _orders;
    private readonly Dictionary<PaintWall, Theirs> _theirs = new();
    private readonly Dictionary<PaintWall, bool> _painted = new();
    private PaintWatch _watch = new();
    private string _round = "";
    private float _nextLook;

    public GraffitiModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, ClientsModule clients)
    {
        _log = log;
        _orders = new MuralOrders(log, texts, config, session, clients);
    }

    public ModuleId Id => ModuleId.Graffiti;

    public static bool IsOn => _open != null;

    /// <summary>The walls still free, and those with a writing of the gang, for the maps: only for whoever has something to use on them.</summary>
    /// <param name="inHand">Or it is enough to carry it.</param>
    public static IEnumerable<(Vector3 At, bool Gang)> Marks(bool inHand)
    {
        if (_open == null) return Enumerable.Empty<(Vector3, bool)>();
        bool can = Has(CanId, inHand), cleaner = Has(CleanerId, inHand);
        return !can && !cleaner ? Enumerable.Empty<(Vector3, bool)>()
            : TownWalls.All.Where(w => w.Value != null && w.Key != TownWalls.Ordered && (w.Value.DrawingStrokeCount == 0 ? can : w.Value.ContainsCartelGraffiti))
                .Select(w => (TownWorld.ToWorld(w.Key.Middle), w.Value.DrawingStrokeCount > 0)).ToList();
    }

    /// <summary>The wall that somebody has asked to paint, and the colour. For everybody, with or without a can.</summary>
    public static (Vector3 At, int Color)? Order => _open?._orders.Now is { } order ? (TownWorld.ToWorld(order.Wall.Middle), order.Color) : null;

    /// <summary>Debug.</summary>
    public static string Orders => _open?._orders.Describe() ?? "off";

    /// <summary>Where the gang has written.</summary>
    public static IEnumerable<PaintWall> Written => _open == null ? Enumerable.Empty<PaintWall>()
        : TownWalls.All.Where(w => w.Value != null && w.Value.ContainsCartelGraffiti && w.Value.DrawingStrokeCount > 0).Select(w => w.Key);

    /// <summary>Where the first pair of officers goes tonight instead of its usual round. Host only.</summary>
    public static Beat? Round(int minute) => _open?._watch.Round(minute);

    public void OnStart()
    {
        _open = this;
        _painted.Clear();
        _theirs.Clear();
        _watch = new PaintWatch();
        _round = "";
        _nextLook = 0f;
        _orders.Start();
        _log.Msg($"Module Graffiti: started, {_orders.Describe()}");
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + LookSeconds;
        TownWalls.Ordered = _orders.Now?.Wall;
        foreach (var (wall, surface) in TownWalls.All)
        {
            if (surface == null) continue;
            // Whoever has asked for the drawing has also told the police.
            surface.IsVandalismSurface = wall != TownWalls.Ordered;
            if (!surface.Editable) surface.Editable = true;
            if (GameApi.Role == SessionRole.Client) continue;
            if (Watch(wall, surface) || surface.CurrentEditor != null) continue;
            var painted = surface.DrawingStrokeCount > 0;
            // What was there when the save was opened is not news.
            if (painted && _painted.TryGetValue(wall, out var before) && !before)
            {
                if (wall != TownWalls.Ordered) _watch.Painted(wall, GameApi.Minute);
                _log.Msg($"Graffiti: {wall.Key} is painted");
            }
            _painted[wall] = painted;
        }
        _orders.Update();
        var round = _watch.Round(GameApi.Minute)?.Name ?? "";
        if (round != _round && round.Length > 0) _log.Msg($"Graffiti: the officers go round by {round}");
        _round = round;
    }

    /// <summary>What happens to a writing of the gang.</summary>
    /// <returns>Whether this wall has one, or had it until now.</returns>
    private bool Watch(PaintWall wall, WorldSpraySurface surface)
    {
        var strokes = surface.DrawingStrokeCount;
        if (!_theirs.TryGetValue(wall, out var theirs))
        {
            if (!surface.ContainsCartelGraffiti || strokes == 0) return false;
            _theirs[wall] = new Theirs { Lines = TownWalls.Read(surface), Marked = surface.HasEverBeenMarkedByPlayer };
            _painted[wall] = true;
            return true;
        }
        if (surface.CurrentEditor != null)
        {
            theirs.Open = true;
            return true;
        }
        if (strokes == 0 && !theirs.Open)
        {
            _theirs.Remove(wall);
            _painted[wall] = false;
            NetworkSingleton<LevelManager>.Instance.AddXP(Writings.CleanXp);
            _log.Msg($"Graffiti: the writing on {wall.Key} is cleaned");
            WritingGone?.Invoke(false);
            return true;
        }
        if (!theirs.Open && strokes == theirs.Lines.Count) return true;
        theirs.Open = false;
        var now = TownWalls.Read(surface);
        if (!Writings.IsCovered(theirs.Lines, now))
        {
            // Too little paint, or only the old one taken away: the writing is still theirs.
            TownWalls.Write(surface, theirs.Lines, surface.HasEverBeenMarkedByPlayer, true);
            return true;
        }
        _theirs.Remove(wall);
        // Somebody who starts again from an empty wall has already been rewarded by the game.
        if (!surface.HasEverBeenMarkedByPlayer) NetworkSingleton<LevelManager>.Instance.AddXP(PaintWalls.Xp);
        TownWalls.Write(surface, now, true, false);
        if (wall != TownWalls.Ordered) _watch.Painted(wall, GameApi.Minute);
        _log.Msg($"Graffiti: the writing on {wall.Key} is painted over");
        WritingGone?.Invoke(true);
        return true;
    }

    public void OnStop()
    {
        _open = null;
        _orders.Stop();
        TownWalls.Ordered = null;
        foreach (var surface in TownWalls.All.Values)
            if (surface != null) surface.Editable = false;
        _log.Msg("Module Graffiti: stopped");
    }

    private static bool Has(string item, bool inHand)
    {
        if (!PlayerSingleton<PlayerInventory>.InstanceExists) return false;
        var pockets = PlayerSingleton<PlayerInventory>.Instance;
        if (inHand) return pockets.isAnythingEquipped && pockets.equippedSlot?.ItemInstance?.ID == item;
        foreach (var slot in pockets.hotbarSlots)
            if (slot.ItemInstance?.ID == item) return true;
        return false;
    }
}
