using GrossetoMod.Core.Map;
using static GrossetoMod.Core.Map.Shapes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Combat;
using Il2CppScheduleOne.Core.Audio;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The game's hydrants, which there only stand still. Here they come off, and the water of its taps goes up from the pipe.</summary>
internal sealed class BurstHydrants
{
    private const float Mass = 60f, Audible = 26f, Dying = 6f;
    private const uint Pipe = 0x4A4F52;

    private sealed class One
    {
        public TownWorld.Movable From = null!;
        public Rigidbody Body = null!;
        public GameObject? Jet;
        public ParticleSystem? Water;
        public AudioSource? Voice;
        public float Since;
        public bool Dry;
    }

    private readonly MelonLogger.Instance _log;
    private readonly Transform _town;
    private readonly float _seconds;
    private readonly List<One> _all = new();
    private readonly List<Object> _owned = new();
    private readonly Material _pipe;
    private readonly Mesh _stub;

    public BurstHydrants(MelonLogger.Instance log, Transform town, IEnumerable<TownWorld.Movable> all, float seconds, Action<int, Impact> hit)
    {
        (_log, _town, _seconds) = (log, town, seconds);
        _pipe = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Grosseto pipe", color = TownSkin.Tone(Pipe) };
        var shape = new MapMesh();
        shape.Turned(Frame.Standing(System.Numerics.Vector3.Zero), Pipe, 10, false, new Core.Map.Shapes.Ring(0f, 0.17f, 0.17f), new Core.Map.Shapes.Ring(0.05f, 0.17f, 0.17f), new Core.Map.Shapes.Ring(0.05f, 0.09f, 0.09f), new Core.Map.Shapes.Ring(0.14f, 0.09f, 0.09f));
        var corners = shape.Triangles.SelectMany(t => new[] { t.A, t.B, t.C }).Select(p => new Vector3(p.X, p.Y, p.Z)).ToArray();
        _stub = new Mesh { name = "Grosseto pipe" };
        _stub.vertices = new Il2CppStructArray<Vector3>(corners);
        _stub.SetTriangles(new Il2CppStructArray<int>(Enumerable.Range(0, corners.Length).ToArray()), 0);
        _stub.RecalculateNormals();
        _owned.AddRange(new Object[] { _pipe, _stub });
        foreach (var from in all.Where(m => m.Kind == Prop.Hydrant))
        {
            var index = _all.Count;
            var on = from.Holder.activeSelf;
            from.Holder.SetActive(false);
            var body = from.Holder.AddComponent<Rigidbody>();
            (body.mass, body.isKinematic) = (Mass, true);
            var damageable = from.Holder.AddComponent<PhysicsDamageable>();
            from.Holder.AddComponent<RBImpactSounds>()._material = EImpactSound.HollowMetal;
            damageable.add_OnImpacted((Il2CppSystem.Action<Impact>)(Action<Impact>)(impact => hit(index, impact)));
            from.Holder.SetActive(true);
            from.Holder.SetActive(on);
            _all.Add(new One { From = from, Body = body });
        }
    }

    public int Count => _all.Count;

    public Vector3 At(int index) => TownWorld.Origin + _all[index].From.Home;

    /// <param name="flying">False for what was already broken when we arrived.</param>
    public void Break(int index, bool flying)
    {
        var one = _all[index];
        if (one.Jet != null || one.From.Holder == null) return;
        one.Body.isKinematic = false;
        var outwards = one.From.Turn * Vector3.forward;
        if (flying) one.Body.velocity = Vector3.up * 5.5f + outwards * 1.6f;
        else
        {
            one.From.Holder.transform.localPosition = one.From.Home + outwards * 0.9f + Vector3.up * 0.4f;
            one.From.Holder.transform.localRotation = one.From.Turn * Quaternion.Euler(90f, 0f, 0f);
        }
        // It must not land on its feet.
        one.Body.angularVelocity = one.From.Turn * new Vector3(6.5f, 0f, 2f);

        one.Jet = new GameObject("GrossetoMod_Jet");
        one.Jet.transform.SetParent(_town, false);
        one.Jet.transform.localPosition = one.From.Home;
        one.Jet.AddComponent<MeshFilter>().sharedMesh = _stub;
        one.Jet.AddComponent<MeshRenderer>().sharedMaterial = _pipe;
        (one.Since, one.Dry) = (0f, false);
        Flow(one);
    }

    public void Update()
    {
        foreach (var one in _all)
        {
            if (one.Jet == null || one.Dry) continue;
            one.Since += Time.deltaTime;
            // The pressure goes down at the end.
            var strength = Mathf.Clamp01((_seconds - one.Since) / Dying);
            if (one.Water != null) one.Water.main.startSpeed = new ParticleSystem.MinMaxCurve(Mathf.Lerp(1f, 7f, strength), Mathf.Lerp(1.5f, 9f, strength));
            if (one.Voice != null) one.Voice.volume = 0.8f * strength * GameApi.MasterVolume;
            if (strength > 0f) continue;
            one.Dry = true;
            if (one.Water != null) one.Water.Stop();
            if (one.Voice != null) one.Voice.Stop();
        }
    }

    public void Mend()
    {
        foreach (var one in _all)
        {
            if (one.Jet != null) Object.Destroy(one.Jet);
            (one.Jet, one.Water, one.Voice) = (null, null, null);
            if (one.From.Holder == null || one.Body == null) continue;
            one.Body.isKinematic = true;
            (one.From.Holder.transform.localPosition, one.From.Holder.transform.localRotation) = (one.From.Home, one.From.Turn);
        }
    }

    public void Discard()
    {
        Mend();
        foreach (var one in _all)
        {
            if (one.From.Holder == null) continue;
            foreach (var part in new Component?[] { one.From.Holder.GetComponent<RBImpactSounds>(), one.From.Holder.GetComponent<PhysicsDamageable>(), one.Body })
                if (part != null) Object.DestroyImmediate(part);
        }
        _all.Clear();
        foreach (var item in _owned)
            if (item != null) Object.Destroy(item);
        _owned.Clear();
    }

    /// <summary>The drops and the sound of the game's tap, many more and upwards.</summary>
    private void Flow(One one)
    {
        try
        {
            var tap = Object.FindObjectsOfType<Tap>(true).FirstOrDefault(t => t != null && t._waterParticles != null) ?? throw new InvalidOperationException("no tap");
            var jet = Object.Instantiate(tap._waterParticles.gameObject, one.Jet!.transform);
            jet.transform.localPosition = Vector3.up * 0.14f;
            jet.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            jet.transform.localScale = Vector3.one;
            jet.SetActive(true);
            var water = one.Water = jet.GetComponent<ParticleSystem>();
            var main = water.main;
            main.maxParticles = 1400;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.22f);
            var emission = water.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(800f);
            var shape = water.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = 0.06f;
            water.Play();

            foreach (var source in tap.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.clip == null || !source.clip.name.Contains("unning water")) continue;
                var voice = one.Voice = one.Jet.AddComponent<AudioSource>();
                (voice.clip, voice.loop, voice.spatialBlend, voice.rolloffMode, voice.minDistance, voice.maxDistance, voice.pitch) = (source.clip, true, 1f, AudioRolloffMode.Linear, 2f, Audible, 0.8f);
                voice.volume = 0.8f * GameApi.MasterVolume;
                voice.Play();
                break;
            }
        }
        catch (Exception e)
        {
            _log.Error($"Streets: the hydrant stays dry: {e}");
        }
    }
}
