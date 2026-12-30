using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.VoiceOver;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>The last fight, up at the fortress: the boss, the two at his sides, and whoever comes when he calls. Host only.</summary>
internal sealed class GangShowdown
{
    /// <summary>Metres from the meeting place: whoever goes further has run away.</summary>
    private const float Arena = 60f;
    private const float AloneSeconds = 8f;
    private const int Reserves = 3;

    private readonly GangCrew _crew;
    private readonly List<CartelGoon> _men = new();
    private bool _called;
    private float _aloneSince;

    public GangShowdown(GangCrew crew) => _crew = crew;

    public bool On { get; private set; }

    /// <param name="first">Whom they go for.</param>
    public void Start(BossNpc boss, Player? first, int health, int rank)
    {
        if (On) return;
        On = true;
        _called = false;
        _aloneSince = 0f;
        _men.AddRange(_crew.TakeEscort());
        var npc = boss.ToS1();
        npc.Health.MaxHealth = health;
        npc.Health.RestoreHealth();
        GangCrew.Arm(new Il2CppScheduleOne.NPCs.NPC[] { npc }, rank);
        GangCrew.Arm(_men, rank);
        npc.PlayVO(EVOLineType.Angry, true);
        Chase(npc, first);
        foreach (var man in _men) Chase(man, first);
    }

    /// <summary>About once a second.</summary>
    /// <param name="shout">When he calls the others.</param>
    public (bool Over, bool Won) Update(BossNpc boss, string shout, int rank)
    {
        if (!On) return (false, false);
        _men.RemoveAll(m => m == null || !m.IsGoonSpawned);
        if (!boss.IsConscious) return End(true);
        var enemy = Nearest(boss.Feet);
        if (enemy != null) _aloneSince = 0f;
        else if (_aloneSince == 0f) _aloneSince = Time.time;
        else if (Time.time > _aloneSince + AloneSeconds)
        {
            var npc = boss.ToS1();
            npc.Behaviour.CombatBehaviour.Disable_Networked(null);
            npc.Health.RestoreHealth();
            return End(false);
        }
        if (enemy == null) return (false, false);
        if (!_called && boss.ToS1().Health.NormalizedHealth <= 0.5f)
        {
            _called = true;
            boss.ToS1().DialogueHandler.ShowRawWorldspaceText(shout, 5f);
            var more = GangCrew.CallAround(enemy, Reserves);
            GangCrew.Arm(more, rank);
            _men.AddRange(more);
        }
        Chase(boss.ToS1(), enemy);
        foreach (var man in _men.Where(m => m.IsConscious)) Chase(man, Nearest(man.Movement.FootPosition));
        return (false, false);
    }

    /// <summary>The world closes, or the module goes off.</summary>
    public void Clear()
    {
        if (On) End(false);
    }

    public string Describe() => On ? $"duel, {_men.Count(m => m != null && m.IsConscious)} men{(_called ? ", all called" : "")}" : "no duel";

    private (bool, bool) End(bool won)
    {
        On = false;
        // Without him nobody wants to go on.
        _crew.Dismiss(_men);
        return (true, won);
    }

    private static void Chase(Il2CppScheduleOne.NPCs.NPC who, Player? whom)
    {
        if (whom != null && !who.Behaviour.CombatBehaviour.Active) who.Behaviour.CombatBehaviour.SetTargetAndEnable_Server(whom.NetworkObject);
    }

    private static Player? Nearest(Vector3 to)
    {
        Player? nearest = null;
        var best = float.MaxValue;
        var players = Player.PlayerList;
        for (var i = 0; i < players.Count; i++)
        {
            if (players[i] is not { } player || player == null || !player.Health.IsAlive || player.IsArrested) continue;
            if (Vector3.Distance(player.PlayerBasePosition, BossNpc.Meeting) > Arena) continue;
            var away = Vector3.Distance(player.PlayerBasePosition, to);
            if (away < best) (nearest, best) = (player, away);
        }
        return nearest;
    }
}
