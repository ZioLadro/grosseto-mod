using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The clients on the PC of a player who is not the host. The game copies movements, messages and
/// replies by itself; who is about and who waits at a door comes from the host's mod.
/// </summary>
internal sealed class GuestDoors
{
    private const float AskSeconds = 5f;

    /// <summary>The host answers every question: silence means its module is off.</summary>
    private const float SilenceSeconds = 20f;

    private readonly IReadOnlyList<string> _clientIds;
    private readonly Action _ask;
    private readonly Func<ClientNpc, DoorPrompt> _newPrompt;
    private readonly Action<Vector3> _knock;
    private readonly Dictionary<string, (ClientNpc npc, DoorPrompt prompt)> _prompts = new();
    private DoorState? _state;
    private float _nextAsk, _heardAt;

    public GuestDoors(IReadOnlyList<string> clientIds, Action ask, Func<ClientNpc, DoorPrompt> newPrompt, Action<Vector3> knock)
    {
        _clientIds = clientIds;
        _ask = ask;
        _newPrompt = newPrompt;
        _knock = knock;
    }

    public DoorVisit? At(string clientId) => _state?.At(clientId);

    public void Receive(DoorState state)
    {
        _heardAt = Time.unscaledTime;
        foreach (var door in state.Doors)
            if (_state != null && _state.At(door.ClientId) == null && ClientNpc.Find(door.ClientId) is { } npc) _knock(npc.Position);
        _state = state;
    }

    public void Update()
    {
        if (Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskSeconds;
            _ask();
        }
        if (_state != null && Time.unscaledTime - _heardAt > SilenceSeconds) _state = null;

        foreach (var id in _clientIds)
        {
            var npc = ClientNpc.Find(id);
            if (npc == null)
            {
                _prompts.Remove(id);
                continue;
            }
            npc.ShowLocally(_state != null && _state.Visible.Contains(id));
            if (_prompts.TryGetValue(id, out var taken) && taken.npc != npc) _prompts.Remove(id);
            if (At(id) == null) ReturnPrompt(id);
            else if (_prompts.TryGetValue(id, out taken)) taken.prompt.Refresh();
            else
            {
                var prompt = _newPrompt(npc);
                prompt.Take();
                _prompts[id] = (npc, prompt);
            }
        }
    }

    /// <summary>Gives the characters their own talk back.</summary>
    public void Stop()
    {
        foreach (var id in _prompts.Keys.ToList())
            if (_prompts[id].npc.gameObject != null) ReturnPrompt(id);
        _prompts.Clear();
        _state = null;
    }

    private void ReturnPrompt(string id)
    {
        if (_prompts.Remove(id, out var taken)) taken.prompt.Return();
    }
}
