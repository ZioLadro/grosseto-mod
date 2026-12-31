using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.NPCs.Schedules;
using S1API.Entities;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace GrossetoMod.Game;

/// <summary>What the characters who live in the town have in common.</summary>
internal static class Townsfolk
{
    /// <summary>In the phone, for whoever is not a client: a loaded game gives them the badge of the clients and a friendship to show.</summary>
    public static void TidyTalk(NPC who)
    {
        if (who.ToS1().MSGConversation is not { } talk) return;
        if (talk.Categories is { Count: > 0 }) talk.Categories.Clear();
        if (talk.uiCreated && talk.entry.Find("Category") is { } badge && badge != null && badge.gameObject.activeSelf) badge.gameObject.SetActive(false);
        if (!talk._sender._displayRelationshipInfo) return;
        var sender = talk._sender;
        sender._displayRelationshipInfo = false;
        talk._sender = sender;
    }

    /// <summary>Away from the day's round. Host only.</summary>
    public static void LeaveTown(NPC who)
    {
        who.Schedule.Disable();
        var npc = who.ToS1();
        if (npc.isInBuilding && npc.CurrentBuilding != null) npc.ExitBuilding(npc.CurrentBuilding);
        npc.Movement.Stop();
    }

    /// <summary>On with the day, from here. Host only.</summary>
    public static void ReturnToTown(NPC who, Vector3 from)
    {
        var npc = who.ToS1();
        npc.Movement.Stop();
        npc.Movement.Warp(from);
        if (!npc.isVisible) npc.SetVisible(true, true);
        who.Schedule.Enable();
        who.Schedule.EnforceState();
    }

    /// <summary>Out of sight and still. Host only.</summary>
    public static void Retire(NPC who, Vector3 where)
    {
        LeaveTown(who);
        var npc = who.ToS1();
        npc.Movement.Warp(where);
        npc.SetVisible(false, true);
    }

    /// <summary>At a place, or on the way back to it. Host only, about once a second.</summary>
    /// <param name="onShown">Just before they can be seen.</param>
    /// <returns>Whether they are there.</returns>
    public static bool Stand(NPC who, Vector3 post, Vector3 facing, Action? onShown = null)
    {
        var npc = who.ToS1();
        // Fighting, running away or on the ground.
        if (!who.IsConscious || npc.Behaviour.activeBehaviour != null) return false;
        if (!npc.isVisible)
        {
            // Nobody appears out of nothing.
            if (TownOfficers.IsSeen(post)) return false;
            npc.Movement.Warp(post);
            onShown?.Invoke();
            npc.SetVisible(true, true);
            npc.Movement.FaceDirection(facing, 0f);
            return true;
        }
        if (Vector3.Distance(npc.Movement.FootPosition, post) > 1f)
        {
            if (!npc.Movement.IsMoving) npc.Movement.SetDestination(post);
            return false;
        }
        if (!npc.Movement.IsMoving && !who.Dialogue.IsDialogueInProgress && Vector3.Angle(npc.transform.forward, facing) > 12f && !npc.Movement.FaceDirectionInProgress) npc.Movement.FaceDirection(facing, 0.5f);
        return true;
    }

    /// <summary>Gone, as soon as nobody looks. Host only.</summary>
    public static bool Vanish(NPC who, bool atOnce)
    {
        var npc = who.ToS1();
        if (!npc.isVisible || !atOnce && TownOfficers.IsSeen(npc.Movement.FootPosition)) return false;
        if (!who.IsConscious) npc.Health.Revive();
        npc.Movement.Stop();
        npc.SetVisible(false, true);
        return true;
    }

    /// <summary>S1API only corrects the height of the places to walk to: some would end up inside a wall.</summary>
    /// <returns>How many were moved, and how many have no ground nearby.</returns>
    public static (int moved, int lost) CheckRound(NPC who, Vector3 home)
    {
        int moved = 0, lost = 0;
        var agent = who.ToS1().GetComponentInChildren<NavMeshAgent>(true);
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        foreach (var walk in who.ToS1().GetComponentsInChildren<NPCSignal_WalkToLocation>(true))
        {
            if (walk.Destination == null) continue;
            if (FindReachable(home, walk.Destination.position, filter) is not { } spot) lost++;
            else if (Vector3.Distance(spot, walk.Destination.position) > 0.1f)
            {
                walk.Destination.position = spot;
                moved++;
            }
        }
        return (moved, lost);
    }

    /// <summary>The nearest ground is not enough: it can be a patch on top of a kerb or a step that no road leads to.</summary>
    private static Vector3? FindReachable(Vector3 from, Vector3 wanted, NavMeshQueryFilter filter)
    {
        const int directions = 8;
        const float widest = 5f;
        for (var away = 0f; away <= widest; away += 1f)
            for (var i = 0; i < (away == 0f ? 1 : directions); i++)
            {
                var angle = i * 2f * MathF.PI / directions;
                var near = wanted + new Vector3(MathF.Cos(angle) * away, 0f, MathF.Sin(angle) * away);
                if (!NavMesh.SamplePosition(near, out var hit, 1f, filter)) continue;
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(from, hit.position, filter, path) && path.status == NavMeshPathStatus.PathComplete) return hit.position;
            }
        return null;
    }

    /// <summary>One more thing to say to them, hidden for now. On every PC.</summary>
    public static DialogueController.DialogueChoice? AddChoice(NPC who, string text, Action onChosen, int priority = 10)
    {
        var controller = who.gameObject.GetComponentInChildren<DialogueController>(true);
        if (controller == null) return null;
        var choice = new DialogueController.DialogueChoice { Enabled = false, _choiceText = Plain(text), onChoosen = new UnityEvent() };
        choice.onChoosen.AddListener((UnityAction)onChosen);
        controller.AddDialogueChoice(choice, priority);
        return choice;
    }

    public static LocalizableString Plain(string text)
    {
        var plain = new LocalizableString();
        plain.SetNonLocalizedString(text);
        plain.SetMode(LocalizableString.EMode.NonLocalized);
        return plain;
    }
}
