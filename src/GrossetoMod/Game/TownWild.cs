using GrossetoMod.Core.Map;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics.Vector3;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Grass, bushes and trees, with the shapes of Hyland Point and copies of its materials.
/// They are thousands: instead of one object each, whole groups are handed to the graphics card every frame.
/// </summary>
internal sealed class TownWild
{
    private const float PlantCell = 32f, FarPlantCell = 260f, GrassCell = 14f;
    /// <summary>Whole crowns up to here, simple ones further away.</summary>
    private const float CrownWithin = 60f, CrownMargin = 6f;
    private const float PlantShadowWithin = 55f, PlantShadowMargin = 5f;
    /// <summary>A low sun throws the shadow of a tree this far: closer trees count even behind the back.</summary>
    private const float BehindShadowWithin = 40f;
    /// <summary>Hyland Point draws its grass up to 50 metres.</summary>
    private const float GrassWithin = 50f, ThickWithin = 16f;
    /// <summary>The most that one call takes.</summary>
    private const int Most = 1023;

    private sealed record Look(Mesh Mesh, Material Material);
    private sealed class Batch
    {
        public Look Look { get; init; } = null!;
        public Il2CppStructArray<Matrix4x4> Places { get; init; } = null!;
        public Detail Detail { get; init; }
        public Num Middle { get; init; }
        public int Count { get; init; }
        public float Radius { get; init; }
        public bool Grass { get; init; }
        public bool Simple, Shaded;
    }

    private readonly List<Batch> _batches = new();
    private readonly Func<Object, Object> _own;

    public TownWild(MelonLogger.Instance log, MapMesh map, Vector3 origin, Func<Object, Object> own)
    {
        _own = own;
        var meshes = Named<Mesh>("Shrub_LOD1", "Grass_NormalTest");
        var materials = Named<Material>("InstancedShrub", "InstancedGrass");
        Look? Take(string mesh, string skin, float shade = 1f) =>
            meshes.TryGetValue(mesh, out var shape) && materials.TryGetValue(skin, out var original) ? new Look(shape, Copy(original, shade)) : null;
        var looks = new Dictionary<Plant, Look?> { [Plant.Leaves] = Take("Shrub_LOD1", "InstancedShrub"), [Plant.Cypress] = Take("Shrub_LOD1", "InstancedShrub", 0.45f) };
        var grass = Take("Grass_NormalTest", "InstancedGrass");
        if (grass == null || looks.Values.Any(l => l == null)) log.Warning("Town: plants not found in the game, simple shapes instead");

        foreach (var group in map.Plants.GroupBy(p =>
        {
            var size = Far(p.At) ? FarPlantCell : PlantCell;
            return (p.Kind, p.Detail, far: Far(p.At), x: MathF.Floor(p.At.X / size), z: MathF.Floor(p.At.Z / size));
        }))
        {
            var look = looks[group.Key.Kind] ??= Plain();
            var box = look.Mesh.bounds;
            Add(look, group.Key.Detail, false, group.Select(p =>
            {
                var turn = new Quaternion(p.Turn.X, p.Turn.Y, p.Turn.Z, p.Turn.W);
                var scale = new Vector3(p.Size.X / box.size.x, p.Size.Y / box.size.y, p.Size.Z / box.size.z);
                // The middle of the foot of the shape goes to the wanted place.
                var foot = Vector3.Scale(new Vector3(box.center.x, box.min.y, box.center.z), scale);
                var at = origin + new Vector3(p.At.X, p.At.Y, p.At.Z);
                return (at, Matrix4x4.TRS(at - turn * foot, turn, scale), MathF.Max(p.Size.X, p.Size.Y));
            }).ToList());
        }
        if (grass == null) return;
        var random = new System.Random(7);
        foreach (var group in map.Tufts.GroupBy(t => (MathF.Floor(t.X / GrassCell), MathF.Floor(t.Z / GrassCell))))
            // Shuffled: further away only the first ones are drawn.
            Add(grass, Detail.Always, true, group.OrderBy(_ => random.Next()).Select(t =>
            {
                var at = origin + new Vector3(t.X, t.Y - 0.02f, t.Z);
                float wide = 1.1f + (float)random.NextDouble() * 0.6f, high = 0.7f + (float)random.NextDouble() * 0.7f;
                return (at, Matrix4x4.TRS(at, Quaternion.Euler(0f, random.Next(360), 0f), new Vector3(wide, high, wide)), 1f);
            }).ToList());
    }

    /// <summary>To be called every frame while somebody looks.</summary>
    public void Draw(Camera camera)
    {
        // Plain numbers from here on: there are thousands of groups, and each sum of Unity's vectors is a call into the game.
        Vector3 from = camera.transform.position, forward = camera.transform.forward;
        Num eye = new(from.x, from.y, from.z), ahead = new(forward.x, forward.y, forward.z);
        // Half the angle from the middle of the picture to its corner.
        float up = MathF.Tan(camera.fieldOfView * MathF.PI / 360f), aspect = camera.aspect;
        var corner = MathF.Atan(MathF.Sqrt(up * up * (1f + aspect * aspect)));
        float sin = MathF.Sin(corner), cos = MathF.Cos(corner);
        foreach (var batch in _batches)
        {
            var towards = batch.Middle - eye;
            var distance = MathF.Max(0f, MathF.Sqrt(towards.X * towards.X + towards.Z * towards.Z) - batch.Radius);
            if (batch.Grass && distance > GrassWithin) continue;
            if (batch.Detail != Detail.Always)
            {
                batch.Simple = distance > CrownWithin + (batch.Simple ? -CrownMargin : 0f);
                if (batch.Simple != (batch.Detail == Detail.Far)) continue;
            }
            // Behind the back: only what may still throw a shadow into the picture.
            var shaded = batch.Shaded = !batch.Grass && distance < PlantShadowWithin + (batch.Shaded ? PlantShadowMargin : 0f);
            var depth = Num.Dot(towards, ahead);
            var aside = MathF.Sqrt(MathF.Max(0f, towards.LengthSquared() - depth * depth));
            var seen = aside * cos - depth * sin < batch.Radius;
            if (!seen && !(shaded && distance < BehindShadowWithin)) continue;
            var count = batch.Count;
            if (batch.Grass) count = (int)(count * (1f - 0.7f * Math.Clamp((distance - ThickWithin) / (GrassWithin - ThickWithin), 0f, 1f)));
            if (count == 0) continue;
            Graphics.DrawMeshInstanced(batch.Look.Mesh, 0, batch.Look.Material, batch.Places, count, null, shaded ? ShadowCastingMode.On : ShadowCastingMode.Off, true, 0);
        }
    }

    private static bool Far(System.Numerics.Vector3 at) => MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Z)) > OldTown.Reach + 90f;

    private void Add(Look look, Detail detail, bool grass, List<(Vector3 At, Matrix4x4 Place, float Size)> all)
    {
        for (var from = 0; from < all.Count; from += Most)
        {
            var some = all.GetRange(from, Math.Min(Most, all.Count - from));
            Vector3 low = some[0].At, high = low;
            foreach (var (at, _, _) in some) (low, high) = (Vector3.Min(low, at), Vector3.Max(high, at));
            _batches.Add(new Batch
            {
                Look = look, Detail = detail, Grass = grass, Places = new Il2CppStructArray<Matrix4x4>(some.Select(s => s.Place).ToArray()),
                Middle = new Num(low.x + high.x, low.y + high.y, low.z + high.z) / 2f, Count = some.Count, Radius = (high - low).magnitude / 2f + some.Max(s => s.Size),
            });
        }
    }

    private static Dictionary<string, T> Named<T>(params string[] names) where T : Object
    {
        var found = new Dictionary<string, T>();
        foreach (var item in Resources.FindObjectsOfTypeAll<T>())
            if (item != null && names.Contains(item.name)) found.TryAdd(item.name, item);
        return found;
    }

    private Material Copy(Material original, float shade)
    {
        var copy = (Material)_own(new Material(original) { name = "Grosseto " + original.name, enableInstancing = true });
        if (shade < 1f)
            foreach (var name in new[] { "_BaseColor", "_Color" })
                if (copy.HasProperty(name)) copy.SetColor(name, copy.GetColor(name) * new Color(shade, shade, shade, 1f));
        return copy;
    }

    /// <summary>A green ball, if a new version of the game has no such plant.</summary>
    private Look Plain()
    {
        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var mesh = ball.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(ball);
        var material = (Material)_own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "GrossetoLeaves", enableInstancing = true });
        material.SetColor("_BaseColor", TownSkin.Tone(Paint.Leaf));
        material.SetFloat("_Smoothness", 0f);
        return new Look(mesh, material);
    }
}
