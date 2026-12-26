using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pets;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;

namespace GrossetoMod.Game;

/// <summary>Moves one cat around. Host only.</summary>
internal sealed class CatBrain
{
    private const float WalkSpeed = 1f, RunSpeed = 5f;
    private const float EatSeconds = 6f, PettedSeconds = 3.5f;
    /// <summary>Following cats that fall this far behind catch up out of sight.</summary>
    private const float LostMetres = 30f;

    private readonly MelonLogger.Instance _log;
    private readonly Cat _cat;
    private readonly NavMeshAgent? _agent;
    private readonly bool _outdoorsOnly;
    private string _placeCode = "";
    private List<Vector3> _home = new();
    private Vector3? _bowl;
    private PetActivity _activity = PetActivity.Sit;
    private Vector3 _goal;
    private float _until, _pettedUntil, _eatUntil, _nextOrder, _nextMeow;
    private bool _wasFollowing, _slippedIn;

    /// <param name="wandersHome">False for strays and runaways, which stay where they are.</param>
    public CatBrain(MelonLogger.Instance log, Cat cat, bool wandersHome)
    {
        _log = log;
        _cat = cat;
        _outdoorsOnly = !wandersHome;
        _nextMeow = Time.time + 5f;
        if (!GameApi.TryGetNpcAgentType(out var type) || !CatPlaces.TryWalkable(cat.Transform.position, 1f, out _)) return;
        _agent = cat.Transform.gameObject.AddComponent<NavMeshAgent>();
        _agent.agentTypeID = type;
        _agent.radius = 0.12f;
        _agent.height = 0.4f;
        _agent.baseOffset = 0f;
        _agent.angularSpeed = 540f;
        _agent.acceleration = 14f;
        _agent.stoppingDistance = 0.1f;
        _agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    public void Pet() => _pettedUntil = Time.time + PettedSeconds;

    /// <summary>The meal itself is already counted: this is only what the player sees.</summary>
    public void EatAt(Vector3 bowl)
    {
        _bowl = bowl;
        if (_agent != null && CatPlaces.TryWalkable(bowl, 0.8f, out var floor) && Math.Abs(floor.y - bowl.y) < 0.4f)
        {
            _eatUntil = Time.time + 25f;
            return;
        }
        // Small places like the camper have no paths indoors: the cat slips in and out again.
        _eatUntil = Time.time + EatSeconds;
        if (_agent != null) _agent.enabled = false;
        _slippedIn = true;
        var toPlayer = (GameApi.PlayerPosition - bowl) with { y = 0f };
        var side = Quaternion.Euler(0f, _cat.Kind == PetKind.Sphinx ? 70f : -70f, 0f) * (toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : Vector3.forward);
        _cat.Transform.SetPositionAndRotation(bowl + side * 0.42f, Quaternion.LookRotation(-side));
    }

    /// <summary>Hand-fed on the spot.</summary>
    public void EatHere()
    {
        _bowl = null;
        _eatUntil = Time.time + EatSeconds;
    }

    public void Update(Pet pet, Property? home, Player? followed)
    {
        Speak(pet);
        var pose = Decide(pet, home, followed);
        _cat.Animate(pose);
    }

    /// <summary>Somebody came: the siamese has something to say.</summary>
    public void Greet()
    {
        if (_nextMeow > Time.time + 1.5f) _nextMeow = Time.time + UnityEngine.Random.Range(0.2f, 1.5f);
    }

    private PetPose Decide(Pet pet, Property? home, Player? followed)
    {
        if (Time.time < _pettedUntil)
        {
            Halt();
            Face(GameApi.PlayerPosition);
            return PetPose.Petted;
        }
        if (Time.time < _eatUntil) return Eat();
        if (_slippedIn)
        {
            _slippedIn = false;
            var outside = _home.Count > 0 ? _home[UnityEngine.Random.Range(0, _home.Count)] : _cat.Transform.position;
            _cat.Transform.position = outside;
            if (_agent != null) _agent.enabled = true;
            _until = 0f;
        }
        if (_outdoorsOnly) return PetPose.Sit;
        if (home != null && home.PropertyCode != _placeCode) MoveIn(home, followed != null);
        if (followed != null)
        {
            _wasFollowing = true;
            return Follow(pet, followed);
        }
        if (_wasFollowing)
        {
            _wasFollowing = false;
            GoHome();
        }
        return AtHome(pet, home);
    }

    private PetPose Eat()
    {
        if (_bowl is not { } bowl)
        {
            Halt();
            return PetPose.Eat;
        }
        if (FlatDistance(bowl) > 0.55f && _agent != null && _agent.enabled && Time.time < _eatUntil - EatSeconds)
        {
            // Stops with its head, not its feet, over the bowl.
            var side = (_cat.Transform.position - bowl) with { y = 0f };
            Go(bowl + side.normalized * 0.42f, 2f);
            return PetPose.Stand;
        }
        Halt();
        Face(bowl);
        _eatUntil = Mathf.Min(_eatUntil, Time.time + EatSeconds);
        _bowl = FlatDistance(bowl) > 0.55f ? null : _bowl;
        return PetPose.Eat;
    }

    private PetPose Follow(Pet pet, Player player)
    {
        var target = player.PlayerBasePosition;
        var distance = FlatDistance(target);
        var near = _cat.Kind == PetKind.Sphinx ? 1.7f : 3f;
        if (distance < near || _agent == null || player.IsInVehicle)
        {
            Halt();
            Face(target);
            return PetPose.Sit;
        }
        if (distance > LostMetres)
        {
            var behind = target - player.transform.forward * 6f;
            if (CatPlaces.TryWalkable(behind, 4f, out var point)) _agent.Warp(point);
            return PetPose.Stand;
        }
        if (CatPlaces.TryWalkable(target, 3f, out var step)) Go(step, pet.Food <= 0 ? 2.5f : distance > 4f ? RunSpeed : 2.2f);
        return Moving ? PetPose.Stand : PetPose.Sit;
    }

    private PetPose AtHome(Pet pet, Property? home)
    {
        if (Time.time >= _until)
        {
            var activity = PetMind.Choose(pet.Kind, pet.Food, GameApi.Minute % GameClock.Day / 60, UnityEngine.Random.Range(0, 100));
            // A cat that is already asleep does not get up only to lie down elsewhere.
            var settled = activity == _activity && activity is PetActivity.Sleep or PetActivity.Weak;
            _activity = activity;
            _until = Time.time + PetMind.Seconds(activity) * UnityEngine.Random.Range(0.7f, 1.4f);
            var player = GameApi.PlayerPosition;
            var playerNear = FlatDistance(player) < 12f && home != null && FlatDistanceTo(player, home.transform.position) < 25f;
            if (!settled)
                _goal = activity switch
                {
                    PetActivity.Sit or PetActivity.Weak => _cat.Transform.position,
                    PetActivity.Beg when !playerNear => _cat.Transform.position,
                    PetActivity.Beg or PetActivity.Company when playerNear => player + Beside(player) * 1.3f,
                    PetActivity.Sleep when pet.Kind == PetKind.Sphinx && home != null && CatPlaces.WarmSpot(home) is { } warm => warm,
                    _ => _home.Count > 0 ? _home[UnityEngine.Random.Range(0, _home.Count)] : _cat.Transform.position,
                };
        }
        if (_agent != null && FlatDistance(_goal) > 0.35f && Go(_goal, pet.Food <= 0 ? 0.5f : WalkSpeed))
        {
            if (Moving) return PetPose.Stand;
        }
        else Halt();
        if (_activity is PetActivity.Beg or PetActivity.Company) Face(GameApi.PlayerPosition);
        return _activity switch
        {
            PetActivity.Sleep => PetPose.Sleep,
            PetActivity.Weak => PetPose.Weak,
            PetActivity.Wander => PetPose.Stand,
            _ => PetPose.Sit,
        };
    }

    /// <summary>Each cat keeps to its own side of the player, or they would sit on top of each other.</summary>
    private Vector3 Beside(Vector3 player)
    {
        var direction = (_cat.Transform.position - player) with { y = 0f };
        if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
        return Quaternion.Euler(0f, _cat.Kind == PetKind.Sphinx ? 35f : -35f, 0f) * direction.normalized;
    }

    private void MoveIn(Property home, bool following)
    {
        _placeCode = home.PropertyCode;
        bool indoors;
        (_home, indoors) = CatPlaces.Around(home);
        _log.Msg($"{_cat.Kind}: lives in {_placeCode}, {_home.Count} places to walk {(indoors ? "indoors" : "around the entrance")}, walks {_agent != null}");
        if (!following) GoHome();
    }

    private void GoHome()
    {
        _until = 0f;
        if (_agent == null || _home.Count == 0 || _home.Min(FlatDistance) < 15f) return;
        _agent.Warp(_home[UnityEngine.Random.Range(0, _home.Count)]);
    }

    private void Speak(Pet pet)
    {
        if (Time.time >= _nextMeow)
        {
            _cat.Meow();
            _nextMeow = float.MaxValue;
        }
        // Strays call too, so that they can be found.
        var every = _outdoorsOnly ? 14f : PetMind.MeowEvery(pet.Kind, pet.Food);
        if (every <= 0f)
        {
            if (_nextMeow > Time.time + 2f) _nextMeow = float.MaxValue;
        }
        else if (_nextMeow > Time.time + every * 2f) _nextMeow = Time.time + every * UnityEngine.Random.Range(0.6f, 1.4f);
    }

    private bool Moving => _agent != null && (_agent.pathPending || _agent.velocity.sqrMagnitude > 0.02f || _agent.hasPath && _agent.remainingDistance > 0.15f);

    private bool Go(Vector3 target, float speed)
    {
        if (_agent == null || !_agent.isOnNavMesh) return false;
        _agent.speed = speed;
        if (Time.time < _nextOrder) return true;
        _nextOrder = Time.time + 0.4f;
        _agent.isStopped = false;
        return _agent.SetDestination(target);
    }

    private void Halt()
    {
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh && _agent.hasPath) _agent.ResetPath();
    }

    private void Face(Vector3 point)
    {
        var direction = (point - _cat.Transform.position) with { y = 0f };
        if (direction.sqrMagnitude < 0.01f) return;
        _cat.Transform.rotation = Quaternion.RotateTowards(_cat.Transform.rotation, Quaternion.LookRotation(direction), 240f * Time.deltaTime);
    }

    private float FlatDistance(Vector3 point) => FlatDistanceTo(_cat.Transform.position, point);

    private static float FlatDistanceTo(Vector3 a, Vector3 b) => ((a - b) with { y = 0f }).magnitude;
}
