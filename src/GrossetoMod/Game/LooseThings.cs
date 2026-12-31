using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using Il2CppInterop.Runtime;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Combat;
using Il2CppScheduleOne.Core.Audio;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.Dragging;
using Il2CppScheduleOne.Interaction;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Benches, bins, chairs, crates and bags become what the drums and the chairs of Hyland Point are: the game's own
/// draggable things. Blows, sounds, dragging, throwing and telling the other players are all its work.
/// </summary>
internal sealed class LooseThings
{
    private const float Lost = -3f, FarEnough = 0.5f;

    private sealed record Thing(TownWorld.Movable From, Rigidbody Body, SceneDraggable Drag);

    private readonly List<Thing> _things = new();

    public LooseThings(MelonLogger.Instance log, IEnumerable<TownWorld.Movable> all)
    {
        foreach (var from in all.Where(m => m.Kind != Prop.Hydrant))
        {
            try { _things.Add(Free(from)); }
            catch (Exception e)
            {
                log.Error($"Streets: a {from.Kind} stays where it is: {e}");
                break;
            }
        }
    }

    public int Count => _things.Count;

    /// <summary>Weight and noise. The game's chair weighs 20 and its drum 35.</summary>
    private static (float Mass, EImpactSound Sound) Of(Prop kind) => kind switch
    {
        Prop.Bench => (45f, EImpactSound.Wood), Prop.TrashCan => (16f, EImpactSound.HollowMetal), Prop.Crate => (12f, EImpactSound.Wood),
        Prop.Chair => (20f, EImpactSound.SmallHollowMetal), _ => (6f, EImpactSound.PlasticBag),
    };

    private static Thing Free(TownWorld.Movable from)
    {
        var holder = from.Holder;
        var on = holder.activeSelf;
        // Complete before it starts.
        holder.SetActive(false);
        var (mass, sound) = Of(from.Kind);
        var body = holder.AddComponent<Rigidbody>();
        body.mass = mass;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        holder.AddComponent<PhysicsDamageable>();
        holder.AddComponent<RBImpactSounds>()._material = sound;

        var text = new LocalizableString();
        text.SetNonLocalizedString("");
        text.SetMode(LocalizableString.EMode.NonLocalized);
        var prompt = holder.AddComponent<InteractableObject>();
        (prompt._defaultMessage, prompt._legacyDefaultMessage) = (text, "");
        prompt.interactionType = InteractableObject.EInteractionType.Key_Press;
        prompt.onHovered ??= new UnityEvent();
        prompt.onInteractStart ??= new UnityEvent();
        prompt.onInteractEnd ??= new UnityEvent();
        var middle = new GameObject("Drag origin").transform;
        middle.SetParent(holder.transform, false);
        middle.localPosition = Vector3.up * MapMesh.SizeOf(from.Kind).Y / 2f;
        prompt.displayLocationPoint = middle;

        var drag = holder.AddComponent<SceneDraggable>();
        drag.DragOrigin = middle;
        drag.BakedGUID = "";
        // The same for every player: it is how the game knows what is being dragged.
        drag.SetGUID(new Il2CppSystem.Guid($"6f1b1a52-7c1e-4d0b-9a37-{from.Index:x12}"));
        // Its scripts wake up now, or the first news about it would find them asleep.
        holder.SetActive(true);
        body.Sleep();
        holder.SetActive(on);
        return new Thing(from, body, drag);
    }

    /// <summary>Everything back in its place.</summary>
    public void Mend()
    {
        foreach (var thing in _things) Home(thing);
    }

    /// <summary>What fell out of the town comes back at once.</summary>
    public void Look()
    {
        foreach (var thing in _things)
            if (thing.From.Holder != null && thing.From.Holder.transform.localPosition.y < Lost) Home(thing);
    }

    public List<Moved> Moved() => _things.Where(t => t.From.Holder != null && (t.From.Holder.transform.localPosition - t.From.Home).magnitude > FarEnough).Select(t =>
    {
        var (at, turn) = (t.From.Holder.transform.localPosition, t.From.Holder.transform.localRotation);
        return new Moved(t.From.Index, at.x, at.y, at.z, turn.x, turn.y, turn.z, turn.w);
    }).ToList();

    public void Follow(IEnumerable<Moved> moved)
    {
        foreach (var m in moved)
            if (_things.Find(t => t.From.Index == m.Index) is { } thing && thing.From.Holder != null) Put(thing, new Vector3(m.X, m.Y, m.Z), new Quaternion(m.Qx, m.Qy, m.Qz, m.Qw));
    }

    /// <summary>They become part of the ground again.</summary>
    public void Discard()
    {
        foreach (var thing in _things)
        {
            if (thing.From.Holder == null) continue;
            Home(thing);
            Il2Cpp.GUIDManager.DeregisterObject(thing.Drag.Cast<IGUIDRegisterable>());
            var holder = thing.From.Holder;
            // Each one leans on the next.
            Object.DestroyImmediate(thing.Drag);
            foreach (var part in new Component?[] { holder.GetComponent<InteractableObject>(), holder.GetComponent<RBImpactSounds>(), holder.GetComponent<PhysicsDamageable>(), holder.GetComponent<Rigidbody>() })
                if (part != null) Object.DestroyImmediate(part);
        }
        _things.Clear();
    }

    private static void Home(Thing thing) => Put(thing, thing.From.Home, thing.From.Turn);

    private static void Put(Thing thing, Vector3 at, Quaternion turn)
    {
        if (thing.From.Holder == null || thing.Body == null) return;
        var place = thing.From.Holder.transform;
        (place.localPosition, place.localRotation) = (at, turn);
        (thing.Body.position, thing.Body.rotation) = (place.position, place.rotation);
        thing.Body.velocity = Vector3.zero;
        thing.Body.angularVelocity = Vector3.zero;
        thing.Body.Sleep();
    }
}
