using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using UnityEngine;
using UnityEngine.AI;

namespace GrossetoMod.Game;

/// <summary>
/// Some places of the game, like the camper, have no floor for the characters: the officers would wait at the door for
/// ever. Who stays inside is taken all the same, a little later. Each PC looks after its own player, as the game does.
/// </summary>
internal sealed class Cornered
{
    private const float Patience = 7f, Near = 8f;

    private readonly Property _place;
    private float _since;

    public Cornered(Property place) => _place = place;

    /// <returns>False when there is nothing left to wait for.</returns>
    public bool Update()
    {
        var player = Player.Local;
        if (player == null || _place == null || !player.Health.IsAlive || player.IsArrested || player.CrimeData.CurrentPursuitLevel == EPursuitLevel.None) return false;
        if (player.CurrentProperty == null || player.CurrentProperty.PropertyCode != _place.PropertyCode || !AtTheDoor(player)) _since = Time.time;
        else if (_since == 0f) _since = Time.time;
        if (Time.time < _since + Patience) return true;
        player.Arrest_Server();
        return false;
    }

    /// <summary>Somebody is after the player, near, and has no way in.</summary>
    private static bool AtTheDoor(Player player)
    {
        if (!GameApi.TryGetNpcAgentType(out var kind)) return false;
        var filter = new NavMeshQueryFilter { agentTypeID = kind, areaMask = NavMesh.AllAreas };
        var feet = player.PlayerBasePosition;
        var inside = NavMesh.SamplePosition(feet, out var floor, 0.8f, filter);
        var all = PoliceOfficer.Officers;
        var near = false;
        for (var i = 0; i < all.Count; i++)
        {
            var officer = all[i];
            if (officer == null || !officer.IsConscious || !officer.PursuitBehaviour.Enabled || Vector3.Distance(officer.Movement.FootPosition, feet) > Near) continue;
            near = true;
            if (!inside) continue;
            var path = new NavMeshPath();
            if (NavMesh.CalculatePath(officer.Movement.FootPosition, floor.position, filter, path) && path.status == NavMeshPathStatus.PathComplete) return false;
        }
        return near;
    }
}
