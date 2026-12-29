using System.Runtime.InteropServices;
using GrossetoMod.Core.Map;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Weather;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics.Vector3;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Rain over Grosseto: the game's own falls only over Hyland Point. As strong as it is there, stopped by the roofs of the town,
/// drawn with a copy of the material of the game's drops. Its sound is the game's, see <see cref="TownSky"/>.
/// </summary>
internal sealed class TownRain
{
    private const int Most = 1800;
    private const float Length = 0.75f, Width = 0.011f, SplashSize = 0.05f, Bright = 1.25f;

    private readonly Shelter _shelter;
    private readonly Mesh _mesh;
    private readonly Material? _material;
    private readonly Il2CppStructArray<Vector3> _corners = new(Most * 4);
    private readonly Il2CppStructArray<Color> _colors = new(Most * 4);
    private readonly float[] _places = new float[Most * 12], _inks = new float[Most * 16];
    private int _drawn;

    /// <summary>From 0 to 1: how covered is who watches. For the sound.</summary>
    public static float Covered { get; private set; }

    public TownRain(MelonLogger.Instance log, MapMesh map, Func<Object, Object> own)
    {
        _shelter = new Shelter(map);
        _mesh = (Mesh)own(new Mesh { name = "GrossetoRain" });
        _mesh.MarkDynamic();
        var uv = new Vector2[Most * 4];
        var index = new int[Most * 6];
        for (var i = 0; i < Most; i++)
        {
            (uv[i * 4], uv[i * 4 + 1], uv[i * 4 + 2], uv[i * 4 + 3]) = (new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f));
            var k = 0;
            foreach (var corner in new[] { 0, 2, 1, 0, 3, 2 }) index[i * 6 + k++] = i * 4 + corner;
        }
        _mesh.vertices = _corners;
        _mesh.uv = uv;
        _mesh.colors = _colors;
        _mesh.triangles = index;
        // Always around the eyes: never cut away.
        _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        var original = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m != null && m.name == "RainCapsuleMat");
        if (original == null) log.Warning("Town: the game's drops were not found, no rain in Grosseto");
        else _material = (Material)own(new Material(original) { name = "GrossetoRain" });
    }

    /// <summary>To be called every frame while somebody looks.</summary>
    public void Draw(Camera camera, Vector3 origin)
    {
        var eye = camera.transform.position;
        var local = eye - origin;
        var at = new Num(local.x, local.y, local.z);
        var weather = Weather();
        var strength = weather?.WeatherProfile.Conditions?.Rainy > 0f ? weather.WeatherProfile.RainSettings?.RainStrength ?? 1f : 0f;
        Covered = strength > 0f ? _shelter.Cover(at) : 0f;
        if (_material == null || strength <= 0f) return;
        var count = (int)(Most * MathF.Sqrt(Math.Clamp(strength, 0f, 1f)));
        double time = Time.time;
        var right = camera.transform.right;
        var side = new Num(right.x, right.y, right.z);
        var fall = Num.Normalize(new Num(-Drops.Slant, -1f, 0f));
        // The colour comes from the weather: red under the blood moon.
        var tint = weather!.WeatherProfile.RainSettings?.RainColour ?? Color.grey;
        var ink = new Num(tint.r, tint.g, tint.b) * Bright;
        var used = 0;
        for (var i = 0; i < count; i++)
        {
            if (Drops.At(i, time, at, _shelter) is not { } drop) continue;
            var middle = drop.At;
            var towards = at - middle;
            var distance = towards.Length();
            Num along, across;
            float alpha;
            if (drop.Splashed > 0f)
            {
                var size = SplashSize * (0.5f + drop.Splashed);
                across = side * size;
                along = Num.UnitY * size;
                middle += along;
                alpha = 0.6f * (1f - drop.Splashed);
            }
            else
            {
                // Wide enough to be seen from afar.
                across = Num.Normalize(Num.Cross(fall, towards)) * (Width * MathF.Max(0.6f, distance / 6f));
                along = fall * (-Length / 2f);
                alpha = 0.62f * Math.Clamp(distance / 1.5f, 0f, 1f) * Math.Clamp((Drops.Side / 2f - distance) / 4f + 0.4f, 0f, 1f);
            }
            Put(used * 4, middle - across - along, ink, alpha);
            Put(used * 4 + 1, middle + across - along, ink, alpha);
            Put(used * 4 + 2, middle + across + along, ink, alpha);
            Put(used * 4 + 3, middle - across + along, ink, alpha);
            used++;
        }
        // What is left of the last frame shrinks to nothing.
        if (used < _drawn) Array.Clear(_places, used * 12, (_drawn - used) * 12);
        _drawn = used;
        Send(_places, _corners);
        Send(_inks, _colors);
        _mesh.vertices = _corners;
        _mesh.colors = _colors;
        Graphics.DrawMesh(_mesh, Matrix4x4.Translate(origin), _material, 0, null, 0, null, ShadowCastingMode.Off, false);
    }

    private void Put(int corner, Num at, Num ink, float alpha)
    {
        var p = corner * 3;
        (_places[p], _places[p + 1], _places[p + 2]) = (at.X, at.Y, at.Z);
        var c = corner * 4;
        (_inks[c], _inks[c + 1], _inks[c + 2], _inks[c + 3]) = (ink.X, ink.Y, ink.Z, alpha);
    }

    /// <summary>All the numbers at once: one by one, each would be a call into the game.</summary>
    private static void Send(float[] from, Il2CppObjectBase to) => Marshal.Copy(from, 0, IntPtr.Add(to.Pointer, 4 * IntPtr.Size), from.Length);

    /// <summary>The weather of Hyland Point where <see cref="TownSky"/> stands.</summary>
    internal static WeatherVolume? Weather()
    {
        var volume = NetworkSingleton<EnvironmentManager>.InstanceExists ? NetworkSingleton<EnvironmentManager>.Instance._targetWeatherVolume : null;
        return volume != null && volume.WeatherProfile != null ? volume : null;
    }
}
