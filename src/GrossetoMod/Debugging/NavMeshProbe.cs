using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using MelonLoader;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace GrossetoMod.Debugging;

/// <summary>
/// Answers the riskiest question of the map: can navigation be built while the game
/// runs, far from the original map? Builds a platform cut by a wall, bakes it with the
/// agent type of the game's NPCs and sends a capsule back and forth around the wall.
/// Local only: in co-op the other players do not see it.
/// </summary>
internal sealed class NavMeshProbe
{
    private const float Size = 30f;
    private const float LegTimeout = 30f;
    private const int LegsNeeded = 3;
    private static readonly Vector3 Origin = new(3000f, 50f, 3000f);
    private static readonly Vector3[] Stops = { new(0f, 0f, -10f), new(0f, 0f, 10f) };

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private GameObject? _root;
    private NavMeshAgent? _agent;
    private NavMeshDataInstance _data;
    private bool _hasData;
    private Vector3 _returnTo;
    private int _legs;
    private float _legStarted;
    private bool _finished;

    public NavMeshProbe(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
    }

    public void Toggle()
    {
        if (_root != null)
        {
            GameApi.TeleportPlayer(_returnTo);
            Discard();
            return;
        }
        _returnTo = GameApi.PlayerPosition;
        try
        {
            Build();
            GameApi.TeleportPlayer(Origin + new Vector3(12f, 0.2f, 0f));
            GameApi.Notify(_texts.Get("probe.running"));
        }
        catch (Exception e)
        {
            _log.Error($"[NavMeshProbe] {e}");
            Finish(e.Message);
            Discard();
        }
    }

    public void Update()
    {
        if (_root == null || _agent == null || _finished) return;
        var target = Origin + Stops[(_legs + 1) % Stops.Length];
        var offset = _agent.transform.position - target;
        offset.y = 0f;
        if (offset.magnitude < 1f)
        {
            _legs++;
            _log.Msg($"[NavMeshProbe] leg {_legs} done in {Time.time - _legStarted:0.0}s");
            if (_legs >= LegsNeeded) Finish(null);
            else StartLeg();
        }
        else if (Time.time - _legStarted > LegTimeout)
        {
            Finish($"stuck {offset.magnitude:0.0} m from the target, on NavMesh: {_agent.isOnNavMesh}, path: {_agent.pathStatus}");
        }
    }

    /// <summary>Removes everything without moving the player.</summary>
    public void Discard()
    {
        if (_hasData) NavMesh.RemoveNavMeshData(_data);
        _hasData = false;
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _agent = null;
    }

    private void Build()
    {
        _legs = 0;
        _finished = false;
        _root = new GameObject("GrossetoMod_NavMeshProbe");
        _root.transform.position = Origin;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) _log.Warning("[NavMeshProbe] URP Lit shader not found, colours may be wrong");

        // The wall leaves a gap on one side only, so a straight path is impossible.
        var ground = AddBox("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(Size, 1f, Size), new Color(0.76f, 0.62f, 0.42f), shader);
        var wall = AddBox("Wall", new Vector3(-3f, 1.5f, 0f), new Vector3(Size - 6f, 3f, 1f), new Color(0.72f, 0.4f, 0.3f), shader);

        if (!GameApi.TryGetNpcAgentType(out var agentType))
            _log.Warning("[NavMeshProbe] no NPC agent found, using the default agent type");
        _log.Msg($"[NavMeshProbe] agent type {agentType}");

        try
        {
            BakeWithBuilder(agentType, ground, wall);
            _log.Msg("[NavMeshProbe] baked with NavMeshBuilder");
        }
        catch (Exception e)
        {
            _log.Warning($"[NavMeshProbe] NavMeshBuilder failed, trying NavMeshSurface: {e}");
            BakeWithSurface(agentType);
            _log.Msg("[NavMeshProbe] baked with NavMeshSurface");
        }

        var start = Origin + Stops[0];
        if (!NavMesh.SamplePosition(start, out var hit, 2f, NavMesh.AllAreas))
            throw new InvalidOperationException("no NavMesh on the platform after baking");

        var walker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        walker.name = "Walker";
        // Placed on the NavMesh before the agent exists, or the agent fails to attach.
        walker.transform.position = hit.position + Vector3.up;
        walker.transform.SetParent(_root.transform, true);
        Paint(walker, new Color(0.2f, 0.45f, 0.35f), shader);
        _agent = walker.AddComponent<NavMeshAgent>();
        _agent.agentTypeID = agentType;
        _agent.baseOffset = 1f;
        _agent.speed = 4f;
        _agent.Warp(hit.position);
        StartLeg();
    }

    private void StartLeg()
    {
        _legStarted = Time.time;
        if (!_agent!.SetDestination(Origin + Stops[(_legs + 1) % Stops.Length]))
            Finish($"SetDestination refused, on NavMesh: {_agent.isOnNavMesh}");
    }

    private void BakeWithBuilder(int agentType, params GameObject[] boxes)
    {
        var sources = new Il2CppSystem.Collections.Generic.List<NavMeshBuildSource>();
        foreach (var box in boxes)
        {
            var source = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = box.transform.localScale,
                transform = Matrix4x4.TRS(box.transform.position, Quaternion.identity, Vector3.one),
                area = 0,
            };
            sources.Add(source);
        }
        var data = NavMeshBuilder.BuildNavMeshData(
            NavMesh.GetSettingsByID(agentType), sources,
            new Bounds(Vector3.zero, new Vector3(Size + 2f, 10f, Size + 2f)), Origin, Quaternion.identity);
        if (data == null) throw new InvalidOperationException("BuildNavMeshData returned nothing");
        _data = NavMesh.AddNavMeshData(data);
        _hasData = true;
    }

    private void BakeWithSurface(int agentType)
    {
        var surface = _root!.AddComponent<NavMeshSurface>();
        surface.agentTypeID = agentType;
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
    }

    private GameObject AddBox(string name, Vector3 position, Vector3 scale, Color color, Shader? shader)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(_root!.transform, false);
        box.transform.localPosition = position;
        box.transform.localScale = scale;
        Paint(box, color, shader);
        return box;
    }

    private static void Paint(GameObject target, Color color, Shader? shader)
    {
        if (shader == null) return;
        var material = new Material(shader);
        material.SetColor("_BaseColor", color);
        target.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private void Finish(string? problem)
    {
        _finished = true;
        if (problem == null) _log.Msg("[NavMeshProbe] RESULT: OK");
        else _log.Error($"[NavMeshProbe] RESULT: FAILED, {problem}");
        GameApi.Notify(problem == null ? _texts.Get("probe.ok") : _texts.Get("probe.failed", problem));
    }
}
