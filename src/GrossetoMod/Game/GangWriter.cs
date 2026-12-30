using GrossetoMod.Core.Graffiti;
using GrossetoMod.Core.Map;
using HarmonyLib;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.Graffiti;
using Il2CppScheduleOne.NPCs.Behaviour;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// One man of the gang who writes on a wall at night, the way the game's own cartel does: same man, same work, same
/// time, but with the drawings of the Maremmani. Host only.
/// </summary>
internal sealed class GangWriter
{
    public enum Step { None, Written, Stopped }

    /// <summary>Metres: nobody sees him arrive, and nobody has stopped him from further than this.</summary>
    private const float Away = 30f, Hand = 40f;

    private readonly GangCrew _crew;
    private CartelGoon? _man;
    private GraffitiBehaviour? _work;
    private WorldSpraySurface? _surface;
    private Il2CppSystem.Collections.Generic.List<SerializedGraffitiDrawing>? _usual;
    private SerializedGraffitiDrawing? _drawing;

    public GangWriter(GangCrew crew) => _crew = crew;

    /// <summary>Where he is, or was the last time.</summary>
    public PaintWall? Wall { get; private set; }

    public bool Working => _man != null;

    /// <returns>Null if there is no free wall or no man now. Written if nobody was in the town to see him.</returns>
    public Step? Start()
    {
        if (Working) return null;
        var free = TownWalls.All.Where(w => w.Value != null && w.Value.DrawingStrokeCount == 0 && w.Value.CurrentEditor == null && w.Key != TownWalls.Ordered)
            .Where(w => TownWorld.ToWorld(w.Key.Stand) is var at && !TownOfficers.IsSeen(at) && !GameApi.AnyPlayer(p => Vector3.Distance(p, at) < Away)).ToList();
        if (free.Count == 0) return null;
        var (wall, surface) = free[UnityEngine.Random.Range(0, free.Count)];
        var lines = Writings.Draw((Writing)UnityEngine.Random.Range(0, 3), wall.Width, wall.Height);
        if (!GameApi.AnyPlayer(TownWorld.IsInside))
        {
            TownWalls.Write(surface, lines, surface.HasEverBeenMarkedByPlayer, true);
            Wall = wall;
            return Step.Written;
        }
        var man = GangCrew.CallOne(TownWorld.ToWorld(wall.Stand));
        if (man == null) return null;
        if (man.Behaviour.GetBehaviour("Graffiti")?.TryCast<GraffitiBehaviour>() is not { } work)
        {
            man.Despawn();
            return null;
        }
        _drawing = ScriptableObject.CreateInstance<SerializedGraffitiDrawing>();
        _drawing.hideFlags = HideFlags.HideAndDontSave;
        _drawing.Width = wall.Width;
        _drawing.Height = wall.Height;
        _drawing.SetStrokes(TownWalls.ToGame(lines));
        // The same men work in Hyland Point: they get their own drawings back afterwards.
        _usual = work._drawinglist;
        var ours = new Il2CppSystem.Collections.Generic.List<SerializedGraffitiDrawing>();
        ours.Add(_drawing);
        work._drawinglist = ours;
        work.SetSpraySurface_Client(null, surface.NetworkObject);
        work.Enable_Server();
        (_man, _work, _surface, Wall) = (man, work, surface, wall);
        return Step.None;
    }

    /// <summary>About once a second.</summary>
    public Step Update()
    {
        if (_man == null || _surface == null || _work == null) return Step.None;
        if (_surface.DrawingStrokeCount > 0)
        {
            var gone = new List<CartelGoon> { _man };
            Forget();
            _crew.Dismiss(gone);
            return Step.Written;
        }
        var there = _man.IsGoonSpawned;
        var fights = there && (!_man.IsConscious || _man.Behaviour.CombatBehaviour.Active);
        if (there && !fights && _work.Enabled)
        {
            if (_work.Active && _man.Movement.IsMoving) _man.Movement.Stop();
            return Step.None;
        }
        var at = TownWorld.ToWorld(Wall!.Stand);
        var stopped = GameApi.AnyPlayer(p => Vector3.Distance(p, at) < Hand);
        if (there)
        {
            if (_work.Enabled) _work.Disable_Server();
            // If he is fighting he finishes his fight, then he goes.
            if (fights) _crew.LetGo(_man);
            else _crew.Dismiss(new List<CartelGoon> { _man });
        }
        Forget();
        return stopped ? Step.Stopped : Step.None;
    }

    /// <summary>He goes away with nothing done.</summary>
    public void Clear(bool worldIsOpen)
    {
        if (worldIsOpen && _man != null && _man.IsGoonSpawned)
        {
            if (_work != null && _work.Enabled) _work.Disable_Server();
            if (_man.IsConscious) _man.Despawn();
            else _man.Health.Revive();
        }
        Forget();
    }

    private void Forget()
    {
        if (_work != null && _usual != null) _work._drawinglist = _usual;
        if (_drawing != null) Object.Destroy(_drawing);
        (_man, _work, _surface, _usual, _drawing) = (null, null, null, null, null);
    }

    public string Describe() => _man == null ? "nobody writes" : $"writes on {Wall!.Key} at {_man.Movement.FootPosition - TownWorld.Origin}, {_work?._duration} minutes left, active {_man.Behaviour.activeBehaviour?.Name}";

    /// <summary>For the game a man who is stopped takes influence from the Benzies: not when the wall is in Grosseto.</summary>
    [HarmonyPatch(typeof(GraffitiBehaviour), nameof(GraffitiBehaviour.Disable))]
    private static class StopPatch
    {
        private static void Prefix(GraffitiBehaviour __instance)
        {
            if (__instance._spraySurface is { } surface && surface != null && TownWalls.IsOurs(surface)) __instance._graffitiCompleted = true;
        }
    }
}
