using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pets;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>A procedural cat: low poly parts on a small skeleton, moved entirely by code.</summary>
internal sealed class CatBody
{
    private const float Scale = 1.25f;
    private const float Upper = 0.12f, Lower = 0.11f;
    private const int TailParts = 6;
    private static readonly Vector3 NeckBase = new(0f, 0.035f, 0.165f);

    /// <summary>What a pose is made of. Heights and distances in metres, angles in degrees.</summary>
    private enum Part { Height, Pitch, FrontZ, HindZ, HeadY, HeadZ, HeadPitch, HeadYaw, TailUp, TailCurl, TailSide, Eyes, Fold }

    private static readonly Dictionary<PetPose, float[]> Poses = new()
    {
        //                        height  pitch  frontZ hindZ  headY  headZ  hPitch hYaw tailUp curl side eyes  fold
        [PetPose.Stand] = new[]  { 0.235f, 0f,   0.13f, -0.13f, 0.11f, 0.24f, 5f,   0f,  30f,  7f,  0f,  1f,    0f },
        [PetPose.Sit] = new[]    { 0.15f, -45f,  0.115f, 0.03f, 0.11f, 0.22f, -6f,  0f,  50f,  0f,  22f, 1f,    0f },
        [PetPose.Sleep] = new[]  { 0.075f, 0f,   0.2f,  -0.03f, 0.03f, 0.235f, 14f, 30f, -14f, 3f,  28f, 0.06f, 1f },
        [PetPose.Eat] = new[]    { 0.21f, 14f,   0.15f, -0.13f, -0.04f, 0.27f, 52f, 0f,  8f,   4f,  4f,  0.6f,  0f },
        [PetPose.Petted] = new[] { 0.235f, -3f,  0.13f, -0.13f, 0.13f, 0.235f, -18f, 0f, 78f,  3f,  0f,  0.15f, 0f },
        [PetPose.Weak] = new[]   { 0.07f, 0f,    0.2f,  -0.03f, 0f,    0.25f, 24f,  8f,  -14f, 3f,  6f,  0.4f,  1f },
    };

    private readonly record struct Leg(Transform Hip, Transform Knee, Vector3 Socket, bool Front, float Phase);

    public GameObject Root { get; }

    private readonly Transform _body, _neck, _head;
    private readonly Transform[] _tail = new Transform[TailParts];
    private readonly Transform[] _eyes = new Transform[2];
    private readonly List<Leg> _legs = new();
    private readonly List<Object> _owned = new();
    private readonly float[] _now = (float[])Poses[PetPose.Stand].Clone();
    private float _gait, _clock, _blink = 3f;

    public CatBody(PetKind kind)
    {
        var sphinx = kind == PetKind.Sphinx;
        var coat = Paint(sphinx ? new Color(0.85f, 0.66f, 0.6f) : new Color(0.93f, 0.86f, 0.74f));
        var points = Paint(sphinx ? new Color(0.74f, 0.52f, 0.49f) : new Color(0.24f, 0.17f, 0.14f));
        var iris = Paint(sphinx ? new Color(0.62f, 0.76f, 0.35f) : new Color(0.25f, 0.55f, 0.95f));
        var dark = Paint(new Color(0.05f, 0.05f, 0.06f));
        // The sphinx is thin and all skin and bones.
        var thin = sphinx ? 0.84f : 1f;

        Root = new GameObject($"GrossetoCat_{kind}");
        Root.transform.localScale = Vector3.one * Scale;
        _body = Joint("Body", Root.transform, new Vector3(0f, 0.235f, 0f));
        Shape(_body, coat, new Ring(-0.21f, 0.005f, 0.03f, 0.032f), new Ring(-0.17f, 0.005f, 0.058f * thin, 0.066f * thin),
            new Ring(-0.07f, 0f, 0.056f * thin, 0.063f * thin), new Ring(0.05f, sphinx ? 0.008f : -0.004f, 0.06f * thin, (sphinx ? 0.066f : 0.072f) * thin),
            new Ring(0.14f, 0f, 0.055f * thin, 0.068f * thin), new Ring(0.19f, 0.012f, 0.032f, 0.04f));

        _neck = Joint("Neck", _body, NeckBase);
        // Unit length: stretched every frame to reach the head. Folds of skin on the sphinx.
        if (sphinx)
            Shape(_neck, coat, new Ring(-0.2f, 0f, 0.038f, 0.044f), new Ring(0.2f, 0f, 0.034f, 0.038f), new Ring(0.32f, 0f, 0.041f, 0.044f),
                new Ring(0.44f, 0f, 0.031f, 0.034f), new Ring(0.58f, 0f, 0.038f, 0.04f), new Ring(1f, 0f, 0.028f, 0.03f));
        else Shape(_neck, coat, new Ring(-0.2f, 0f, 0.044f, 0.05f), new Ring(0.4f, 0f, 0.043f, 0.046f), new Ring(1f, 0f, 0.034f, 0.036f));

        _head = Joint("Head", _body, new Vector3(0f, 0.11f, 0.24f));
        Shape(_head, coat, new Ring(-0.045f, 0f, 0.03f, 0.03f), new Ring(-0.02f, 0.002f, 0.052f, 0.046f), new Ring(0.018f, 0.002f, 0.054f, 0.045f), new Ring(0.04f, -0.004f, 0.04f, 0.034f));
        Shape(_head, points, new Ring(0.03f, -0.006f, 0.04f, 0.032f), new Ring(0.052f, -0.014f, 0.027f, 0.021f), new Ring(0.068f, -0.017f, 0.017f, 0.013f));
        Ball(_head, dark, new Vector3(0f, -0.009f, 0.069f), new Vector3(0.012f, 0.008f, 0.008f));
        for (var i = 0; i < 2; i++)
        {
            var side = i == 0 ? -1f : 1f;
            _eyes[i] = Joint("Eye", _head, new Vector3(side * 0.024f, 0.011f, 0.037f));
            Ball(_eyes[i], iris, Vector3.zero, new Vector3(0.024f, 0.022f, 0.016f));
            Ball(_eyes[i], dark, new Vector3(0f, 0f, 0.006f), new Vector3(0.007f, 0.018f, 0.007f));
            var ear = Joint("Ear", _head, new Vector3(side * 0.034f, 0.03f, -0.008f));
            // Lofts run along z: turned to point up and outwards.
            ear.localRotation = Quaternion.Euler(-85f, 0f, 0f) * Quaternion.Euler(0f, side * (sphinx ? 24f : 14f), 0f);
            var size = sphinx ? 1.45f : 1f;
            Shape(ear, points, new Ring(0f, 0f, 0.022f * size, 0.009f), new Ring(0.03f * size, 0f, 0.015f * size, 0.006f), new Ring(0.056f * size, 0f, 0.002f, 0.002f));
        }

        foreach (var front in new[] { true, false })
        foreach (var side in new[] { -1f, 1f })
        {
            var socket = new Vector3(side * 0.036f, -0.03f, front ? 0.13f : -0.13f);
            var hip = Joint("Hip", _body, socket);
            var thick = (front ? 0.021f : 0.03f) * thin;
            // Lofts run along z, legs hang down.
            Shape(Joint("Upper", hip, Vector3.zero, Quaternion.Euler(90f, 0f, 0f)), coat,
                new Ring(-0.02f, 0f, thick, thick * 1.25f), new Ring(0.05f, 0f, thick * 0.9f, thick), new Ring(Upper, 0f, 0.014f, 0.015f));
            var knee = Joint("Knee", hip, new Vector3(0f, -Upper, 0f));
            Shape(Joint("Lower", knee, Vector3.zero, Quaternion.Euler(90f, 0f, 0f)), points,
                new Ring(-0.008f, 0f, 0.015f, 0.016f), new Ring(Lower - 0.02f, 0f, 0.011f, 0.011f), new Ring(Lower - 0.012f, -0.006f, 0.015f, 0.02f), new Ring(Lower, -0.006f, 0.014f, 0.019f));
            // Diagonal pairs move together, as in a trot.
            _legs.Add(new Leg(hip, knee, socket, front, front == side > 0f ? 0f : Mathf.PI));
        }

        var parent = _body;
        for (var i = 0; i < TailParts; i++)
        {
            _tail[i] = Joint("Tail", parent, i == 0 ? new Vector3(0f, 0.025f, -0.2f) : new Vector3(0f, 0f, 0.05f));
            float from = 0.014f - i * 0.0015f, to = from - 0.0015f;
            if (sphinx)
            {
                from *= 0.75f;
                to *= 0.75f;
            }
            Shape(_tail[i], points, new Ring(-0.004f, 0f, from, from), new Ring(0.052f, 0f, to, to));
            parent = _tail[i];
        }
        Animate(PetPose.Stand, 0f, 0f);
    }

    /// <param name="speed">Over the ground, metres per second.</param>
    public void Animate(PetPose pose, float speed, float seconds)
    {
        _clock += seconds;
        var target = Poses[pose];
        var blend = 1f - Mathf.Exp(-6f * seconds);
        for (var i = 0; i < _now.Length; i++) _now[i] = Mathf.Lerp(_now[i], target[i], blend);

        var pitch = At(Part.Pitch);
        var bob = speed > 0.05f ? 0.006f * Mathf.Sin(2f * _gait) : 0f;
        var height = At(Part.Height) + bob;
        _body.localPosition = new Vector3(0f, height, 0f);
        _body.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        _body.localScale = new Vector3(1f, 1f + 0.018f * Mathf.Sin(_clock * (pose == PetPose.Sleep ? 1.6f : 2.6f)), 1f);

        var nod = pose == PetPose.Eat ? 6f * Mathf.Sin(_clock * 9f) : 0f;
        var glance = pose is PetPose.Stand or PetPose.Sit && speed < 0.05f ? 22f * Mathf.Sin(_clock * 0.45f) * Mathf.Sin(_clock * 0.17f) : 0f;
        var headAt = new Vector3(0f, At(Part.HeadY), At(Part.HeadZ));
        _head.localPosition = headAt;
        // The head ignores the tilt of the body.
        _head.localRotation = Quaternion.Euler(-pitch, 0f, 0f) * Quaternion.Euler(At(Part.HeadPitch) + nod, At(Part.HeadYaw) + glance, 0f);
        var neck = headAt - NeckBase;
        _neck.localRotation = Quaternion.LookRotation(neck);
        _neck.localScale = new Vector3(1f, 1f, neck.magnitude);

        _blink -= seconds;
        if (_blink < -0.12f) _blink = UnityEngine.Random.Range(2f, 6f);
        foreach (var eye in _eyes) eye.localScale = new Vector3(1f, _blink < 0f ? 0.08f : At(Part.Eyes), 1f);

        MoveLegs(speed, seconds, height, pitch);

        var swish = pose is PetPose.Sleep or PetPose.Weak ? 0f : 5f * Mathf.Sin(_clock * (pose == PetPose.Sit ? 2.6f : 1.4f));
        for (var i = 0; i < TailParts; i++)
            _tail[i].localRotation = i == 0
                ? Quaternion.Euler(-At(Part.TailUp), 180f + swish, 0f)
                : Quaternion.Euler(-At(Part.TailCurl), At(Part.TailSide) + swish * i * 0.35f, 0f);
    }

    /// <summary>Unity does not free meshes and materials with the object.</summary>
    public void Destroy()
    {
        foreach (var thing in _owned)
            if (thing != null) Object.Destroy(thing);
        _owned.Clear();
        if (Root != null) Object.Destroy(Root);
    }

    private void MoveLegs(float speed, float seconds, float height, float pitch)
    {
        speed /= Scale;
        var stride = Mathf.Clamp(speed * 0.075f, 0f, 0.085f);
        // Fast enough for a foot on the ground not to slide.
        if (speed > 0.05f) _gait = Mathf.Repeat(_gait + seconds * Mathf.PI * speed / (2f * Mathf.Max(stride, 0.02f)), 2f * Mathf.PI);
        var fold = At(Part.Fold);
        foreach (var leg in _legs)
        {
            var socket = Quaternion.Euler(pitch, 0f, 0f) * leg.Socket;
            var phase = _gait + leg.Phase;
            var footZ = At(leg.Front ? Part.FrontZ : Part.HindZ) + stride * Mathf.Sin(phase);
            var footY = speed > 0.05f ? Mathf.Max(0f, Mathf.Cos(phase)) * Mathf.Min(0.035f, stride * 0.6f) : 0f;
            float dy = footY - (height + socket.y), dz = footZ - socket.z;
            var reach = Mathf.Clamp(Mathf.Sqrt(dy * dy + dz * dz), 0.03f, Upper + Lower - 0.001f);
            var line = Mathf.Atan2(-dz, -dy) * Mathf.Rad2Deg;
            var hip = Mathf.Acos((Upper * Upper + reach * reach - Lower * Lower) / (2f * Upper * reach)) * Mathf.Rad2Deg;
            var knee = 180f - Mathf.Acos((Upper * Upper + Lower * Lower - reach * reach) / (2f * Upper * Lower)) * Mathf.Rad2Deg;
            // Elbows point backwards, knees forwards.
            var bend = leg.Front ? 1f : -1f;
            leg.Hip.localRotation = Quaternion.Euler(Mathf.Lerp(line + bend * hip - pitch, -80f, fold), 0f, 0f);
            leg.Knee.localRotation = Quaternion.Euler(Mathf.Lerp(-bend * knee, leg.Front ? 155f : 165f, fold), 0f, 0f);
        }
    }

    private float At(Part part) => _now[(int)part];

    private static Transform Joint(string name, Transform parent, Vector3 position, Quaternion? rotation = null)
    {
        var joint = new GameObject(name).transform;
        joint.SetParent(parent, false);
        joint.localPosition = position;
        joint.localRotation = rotation ?? Quaternion.identity;
        return joint;
    }

    private void Shape(Transform parent, Material material, params Ring[] rings)
    {
        var mesh = LoftMesh.Build(rings);
        _owned.Add(mesh);
        var shape = Joint("Shape", parent, Vector3.zero).gameObject;
        shape.AddComponent<MeshFilter>().sharedMesh = mesh;
        shape.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void Ball(Transform parent, Material material, Vector3 position, Vector3 size)
    {
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(ball.GetComponent<SphereCollider>());
        ball.transform.SetParent(parent, false);
        ball.transform.localPosition = position;
        ball.transform.localScale = size;
        ball.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private Material Paint(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.15f);
        _owned.Add(material);
        return material;
    }
}
