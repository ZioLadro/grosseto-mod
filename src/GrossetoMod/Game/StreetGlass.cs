using GrossetoMod.Core.Damage;
using GrossetoMod.Core.Map;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Combat;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The panes of the shop windows. The game has no glass that breaks like this: the hole and its pieces are ours.</summary>
internal sealed class StreetGlass
{
    /// <summary>One above the other, far enough not to flicker.</summary>
    private const float EdgeAt = 0.006f, HoleAt = 0.012f;
    private const float Thick = 0.05f;

    private sealed class Piece
    {
        public Transform Body = null!;
        public Vector3 From, Speed, Axis;
        public float Lift, Time, Lands, Turn;
    }

    private readonly IReadOnlyList<Pane> _panes;
    private readonly GameObject _holder;
    private readonly List<Object> _owned = new();
    private readonly Dictionary<int, GameObject> _broken = new();
    private readonly List<Piece> _falling = new();
    private readonly Material _dark, _edge, _shard;

    public StreetGlass(Transform town, IReadOnlyList<Pane> panes, Action<int, Impact> hit)
    {
        _panes = panes;
        _holder = new GameObject("GrossetoMod_Glass");
        _holder.transform.SetParent(town, false);
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game's shader is missing");
        Material New(uint color, float smooth)
        {
            var material = new Material(shader) { name = "Grosseto broken glass", color = TownSkin.Tone(color) };
            material.SetFloat("_Smoothness", smooth);
            _owned.Add(material);
            return material;
        }
        (_dark, _edge, _shard) = (New(0x14181B, 0f), New(0xC4D6DB, 0.4f), New(0x9DB6BE, 0.5f));
        for (var i = 0; i < panes.Count; i++)
        {
            var (index, pane) = (i, panes[i]);
            var body = new GameObject($"Pane {i}");
            body.transform.SetParent(_holder.transform, false);
            body.transform.localPosition = To(pane.Frame.At(pane.Width / 2f, pane.Height / 2f, -Thick / 2f + 0.01f));
            body.transform.localRotation = Quaternion.LookRotation(To(pane.Frame.Out));
            body.AddComponent<BoxCollider>().size = new Vector3(pane.Width, pane.Height, Thick);
            body.AddComponent<PhysicsDamageable>().add_OnImpacted((Il2CppSystem.Action<Impact>)(Action<Impact>)(impact => hit(index, impact)));
        }
    }

    public int Count => _panes.Count;

    /// <summary>Where a point of the world is on a pane.</summary>
    public (float X, float Y) On(int index, Vector3 point)
    {
        var frame = _panes[index].Frame;
        var way = point - TownWorld.Origin - To(frame.Origin);
        return (Vector3.Dot(way, To(frame.Right)), way.y);
    }

    public Vector3 Middle(int index) => TownWorld.Origin + To(_panes[index].Frame.At(_panes[index].Width / 2f, _panes[index].Height / 2f));

    /// <param name="falling">False for what was already broken when we arrived.</param>
    public void Break(Break what, bool falling)
    {
        if (_broken.ContainsKey(what.Index)) return;
        var pane = _panes[what.Index];
        var shape = BrokenGlass.Of(pane.Width, pane.Height, new(what.X, what.Y), what.Index);
        var holder = _broken[what.Index] = new GameObject($"Broken {what.Index}");
        holder.transform.SetParent(_holder.transform, false);
        Fan(holder, pane, shape.Hit, shape.Edge, EdgeAt, _edge);
        Fan(holder, pane, shape.Hit, shape.Hole, HoleAt, _dark);

        var middle = To(pane.Frame.At(pane.Width / 2f, 0f, 0.5f));
        var ground = Physics.Raycast(TownWorld.Origin + middle, Vector3.down, out var hit, 3f, 1 << LayerMask.NameToLayer("Default"), QueryTriggerInteraction.Ignore) ? hit.point.y : TownWorld.Origin.y + pane.Frame.Origin.Y - 0.45f;
        var random = new System.Random(what.Index);
        float Next(float from, float to) => from + (to - from) * (float)random.NextDouble();
        foreach (var (a, b, c) in shape.Shards)
        {
            var center = (a + b + c) / 3f;
            var corners = new[] { a, b, c }.Select(p => (p - center) * 0.62f).Select(p => To(pane.Frame.Right * p.X + pane.Frame.Up * p.Y)).ToArray();
            var body = new GameObject("Shard");
            body.transform.SetParent(holder.transform, false);
            var mesh = New(new[] { corners[0], corners[1], corners[2], corners[0], corners[2], corners[1] });
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = body.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _shard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var from = To(pane.Frame.At(center.X, center.Y, 0.03f));
            var lift = Next(0f, 1.2f);
            var piece = new Piece
            {
                Body = body.transform, From = from, Lift = lift, Speed = To(pane.Frame.Out) * Next(0.3f, 1.5f) + To(pane.Frame.Right) * Next(-0.5f, 0.5f),
                Lands = BrokenGlass.FallTime(from.y + TownWorld.Origin.y - ground - Next(0.012f, 0.03f), lift), Turn = Next(-400f, 400f), Axis = new Vector3(Next(-1f, 1f), Next(-0.3f, 0.3f), Next(-1f, 1f)).normalized,
            };
            if (falling) _falling.Add(piece);
            else piece.Time = piece.Lands;
            Move(piece, pane);
        }
    }

    public void Update()
    {
        for (var i = _falling.Count - 1; i >= 0; i--)
        {
            var piece = _falling[i];
            if (piece.Body == null) { _falling.RemoveAt(i); continue; }
            piece.Time = Mathf.Min(piece.Time + Time.deltaTime, piece.Lands);
            Move(piece, null);
            if (piece.Time >= piece.Lands) _falling.RemoveAt(i);
        }
    }

    public void Mend()
    {
        _falling.Clear();
        foreach (var broken in _broken.Values)
        {
            if (broken == null) continue;
            foreach (var filter in broken.GetComponentsInChildren<MeshFilter>(true)) Object.Destroy(filter.sharedMesh);
            Object.Destroy(broken);
        }
        _broken.Clear();
    }

    public void Discard()
    {
        Mend();
        if (_holder != null) Object.Destroy(_holder);
        foreach (var item in _owned)
            if (item != null) Object.Destroy(item);
        _owned.Clear();
    }

    private static void Move(Piece piece, Pane? first)
    {
        piece.Body.localPosition = piece.From + piece.Speed * piece.Time + Vector3.up * BrokenGlass.Lift(piece.Lift, piece.Time);
        // On the ground they lie flat: their face was upright.
        if (piece.Time < piece.Lands) piece.Body.localRotation = Quaternion.AngleAxis(piece.Turn * piece.Time, piece.Axis);
        else
        {
            var filter = piece.Body.GetComponent<MeshFilter>().sharedMesh;
            piece.Body.localRotation = Quaternion.AngleAxis(piece.Turn, Vector3.up) * Quaternion.FromToRotation(filter.normals[0], Vector3.up);
        }
    }

    private void Fan(GameObject holder, Pane pane, System.Numerics.Vector2 middle, IReadOnlyList<System.Numerics.Vector2> around, float z, Material look)
    {
        var corners = new List<Vector3>();
        for (var i = 0; i < around.Count; i++)
            // Unity looks at the side from which the corners go clockwise.
            foreach (var p in new[] { middle, around[(i + 1) % around.Count], around[i] }) corners.Add(To(pane.Frame.At(p.X, p.Y, z)));
        if (Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), To(pane.Frame.Out)) < 0f)
            for (var i = 0; i < corners.Count; i += 3) (corners[i + 1], corners[i + 2]) = (corners[i + 2], corners[i + 1]);
        var part = new GameObject("Hole");
        part.transform.SetParent(holder.transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = New(corners);
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = look;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Mesh New(IReadOnlyList<Vector3> corners)
    {
        var mesh = new Mesh { name = "Grosseto glass" };
        mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        mesh.SetTriangles(new Il2CppStructArray<int>(Enumerable.Range(0, corners.Count).ToArray()), 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 To(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}
