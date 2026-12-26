using GrossetoMod.Core.Clients;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Interaction;
using Il2CppScheduleOne.Property;
using MelonLoader;
using S1API.Entities;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace GrossetoMod.Game;

/// <summary>Moves one client: hidden at home, walking to the door, waiting there, leaving.</summary>
internal sealed class HomeVisitor
{
    private enum Step { Hidden, Walking, AtDoor, Leaving }

    /// <summary>Game minutes, which are real seconds.</summary>
    private const int TravelMinutes = 40;
    private const float TravelLimit = 75f;
    private const float LeaveLimit = 40f;

    private readonly NPC _npc;
    private readonly MelonLogger.Instance _log;
    private readonly string _promptText;
    private readonly Action _onUsed;
    private readonly Func<IReadOnlyList<Vector3>> _othersAt;
    private InteractableObject? _prompt;
    private UnityEvent? _oldHovered, _oldStarted;
    private Step _step;
    private Vector3 _door, _lookAt, _start;
    private float _stepStarted, _nextOrder;

    /// <param name="othersAt">Where other visitors are standing or heading.</param>
    public HomeVisitor(NPC npc, string promptText, Action onUsed, Func<IReadOnlyList<Vector3>> othersAt, MelonLogger.Instance log)
    {
        _othersAt = othersAt;
        _npc = npc;
        _log = log;
        _promptText = promptText;
        _onUsed = onUsed;
    }

    public bool Usable => _npc != null && _npc.gameObject != null;

    /// <summary>The place taken at a door, if any.</summary>
    public Vector3? Spot => _step is Step.Walking or Step.AtDoor ? _door : null;

    public bool AtDoor => _step == Step.AtDoor;

    public bool Hurt => !_npc.IsConscious;

    /// <returns>True when the client reaches the door.</returns>
    public bool Update(Visit? visit, int minute)
    {
        var expected = visit != null && (visit.Stage == VisitStage.Waiting
            || (visit.Stage == VisitStage.Scheduled && minute >= visit.ActualArrivalMinute - TravelMinutes));
        switch (_step)
        {
            case Step.Hidden or Step.Leaving when expected:
                return Depart(visit!);
            case Step.Hidden:
                SetVisible(false);
                return false;
            case Step.Walking or Step.AtDoor when !expected:
                Leave();
                return false;
            case Step.Walking:
                return Walk();
            case Step.AtDoor:
                RefreshPrompt();
                if (Distance(_door) > 2.5f) Order(_door);
                else if (!_npc.Movement.IsMoving) _npc.Movement.FacePoint(LookTarget());
                return false;
            default:
                if (Distance(_start) < 3f || Time.time - _stepStarted > LeaveLimit) Hide();
                else Order(_start);
                return false;
        }
    }

    public void Hide()
    {
        ReturnPrompt();
        _npc.Movement.Stop();
        _npc.Movement.Warp(ClientNpc.Home);
        SetVisible(false);
        _step = Step.Hidden;
    }

    private bool Depart(Visit visit)
    {
        var agent = _npc.gameObject.GetComponentInChildren<NavMeshAgent>(true);
        var property = FindProperty(visit.PlaceCode);
        if (agent == null || property == null)
            throw new InvalidOperationException($"no {(agent == null ? "navigation agent" : $"property '{visit.PlaceCode}'")}");
        if (!Doorstep.TryFind(property, agent, _othersAt(), out _door, out _lookAt, out var source))
        {
            // Better in a slightly odd place than a visit that cannot happen.
            source = "fallback, no walkable point";
            _door = _lookAt = property.SpawnPoint != null ? property.SpawnPoint.position : property.transform.position;
        }

        // A save made while the client was already at the door.
        var direct = visit.Stage == VisitStage.Waiting;
        var found = Doorstep.TryFindStart(agent, _door, GameApi.PlayerPosition, out _start);
        _npc.Movement.Warp(direct ? _door : _start);
        SetVisible(true);
        _step = Step.Walking;
        _stepStarted = Time.time;
        _nextOrder = 0f;
        _log.Msg($"{_npc.ID}: going to {visit.PlaceCode}, {source} at {_door}, from {(found ? _start.ToString() : "the door itself")}");
        return Walk();
    }

    private bool Walk()
    {
        if (Distance(_door) > 1.5f)
        {
            if (Time.time - _stepStarted < TravelLimit)
            {
                Order(_door);
                return false;
            }
            _log.Warning($"{_npc.ID}: stuck at {_npc.Position}, moved to the door");
            _npc.Movement.Warp(_door);
        }
        _npc.Movement.Stop();
        _npc.Movement.FacePoint(LookTarget());
        TakePrompt();
        _step = Step.AtDoor;
        _log.Msg($"{_npc.ID}: at the door after {Time.time - _stepStarted:0}s");
        return true;
    }

    private void Leave()
    {
        ReturnPrompt();
        _step = Step.Leaving;
        _stepStarted = Time.time;
        _nextOrder = 0f;
    }

    /// <summary>
    /// Uses the game's own talk prompt on the character, which works at any distance, and points it
    /// at our screen instead of the usual small talk.
    /// </summary>
    private void TakePrompt()
    {
        if (_prompt != null) return;
        var controller = _npc.gameObject.GetComponentInChildren<DialogueController>(true);
        _prompt = controller == null ? null : controller._interactable;
        if (_prompt == null) throw new InvalidOperationException($"{_npc.ID} has no talk prompt");
        _oldHovered = _prompt.onHovered;
        _oldStarted = _prompt.onInteractStart;
        _prompt.onHovered = new UnityEvent();
        _prompt.onInteractStart = new UnityEvent();
        _prompt.onInteractStart.AddListener((UnityAction)_onUsed);
        RefreshPrompt();
    }

    private void RefreshPrompt()
    {
        if (_prompt == null) return;
        _prompt.SetMessage(_promptText);
        _prompt.SetInteractableState(InteractableObject.EInteractableState.Default);
    }

    private void ReturnPrompt()
    {
        if (_prompt == null) return;
        _prompt.onHovered = _oldHovered;
        _prompt.onInteractStart = _oldStarted;
        _prompt = null;
    }

    /// <summary>Repeated now and then: the game's own behaviours can interrupt a walk.</summary>
    private void Order(Vector3 destination)
    {
        if (Time.time < _nextOrder) return;
        _nextOrder = Time.time + 2f;
        _npc.Movement.SetDestination(destination);
    }

    private Vector3 LookTarget() => Distance(GameApi.PlayerPosition) < 6f ? GameApi.PlayerPosition : _lookAt;

    private float Distance(Vector3 point) => Vector3.Distance(_npc.Movement.FootPosition, point);

    private void SetVisible(bool visible)
    {
        if (_npc.IsVisible != visible) _npc.ToS1().SetVisible(visible, true);
    }

    private static Property? FindProperty(string code)
    {
        foreach (var property in GameApi.OwnedPlaces())
            if (property.PropertyCode == code) return property;
        return null;
    }
}
