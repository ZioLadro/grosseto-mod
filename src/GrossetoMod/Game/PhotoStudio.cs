using UnityEngine;
using UnityEngine.Rendering;
using Avatar = Il2CppScheduleOne.AvatarFramework.Avatar;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Portraits like those of the game: the character's own head and shoulders on a clear background. The game's portraits
/// were made with a tool that is not in the released version.
/// </summary>
internal static class PhotoStudio
{
    public const int Size = 512;

    /// <summary>Far below everything, where nobody goes.</summary>
    private static readonly Vector3 Place = new(0f, -900f, 0f);

    // Found by taking pictures of people of Hyland Point next to the ones they have.
    internal static float Side = 17f, Above = 1f, Field = 26f, Away = 0.95f, Up = 0.09f, Across = 0f, Ambient = 0.82f, Lamp = 0.8f, Gaze = 1f;

    /// <summary>Takes the picture at once, onto a texture of <see cref="Size"/>.</summary>
    public static void Take(Avatar model, Texture2D onto)
    {
        var holder = new GameObject("GrossetoMod_Studio");
        holder.SetActive(false);
        holder.transform.position = Place;
        var film = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
        var before = RenderTexture.active;
        var lights = new List<Light>();
        var (mode, sky, equator, ground, fog, intensity) = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.fog, RenderSettings.ambientIntensity);
        try
        {
            var sitter = Pose(model, holder.transform);
            var head = Same(sitter.transform, model.transform, model._attachmentAnchorProvider.Head);
            holder.SetActive(true);
            // Upright, whatever they were doing.
            foreach (var animator in sitter.GetComponentsInChildren<Animator>())
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = true;
                animator.Rebind();
                animator.Update(0f);
            }
            foreach (var light in Object.FindObjectsOfType<Light>())
                if (light.enabled && light.type == LightType.Directional)
                {
                    light.enabled = false;
                    lights.Add(light);
                }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white * Ambient;
            RenderSettings.fog = false;

            var aim = head.position + Vector3.up * Up;
            var from = Quaternion.AngleAxis(Side, Vector3.up) * sitter.transform.forward;
            from = Quaternion.AngleAxis(-Above, Vector3.Cross(Vector3.up, from)) * from;
            var stand = new GameObject("Camera");
            stand.transform.SetParent(holder.transform, false);
            stand.transform.position = aim + from * Away;
            stand.transform.LookAt(aim);
            stand.transform.position += stand.transform.right * Across;
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(holder.transform, false);
            lamp.transform.rotation = Quaternion.LookRotation(-(from + Vector3.up * 0.7f + stand.transform.right * -0.35f));
            lamp.type = LightType.Directional;
            lamp.intensity = Lamp;
            lamp.shadows = LightShadows.None;

            // Wherever they were looking.
            foreach (var eye in new[] { model.Eyes._leftEye, model.Eyes._rightEye })
                Same(sitter.transform, model.transform, eye._pupilContainer).rotation = Quaternion.LookRotation(Vector3.Slerp(sitter.transform.forward, from, Gaze), Vector3.up);

            var camera = stand.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = Field;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 8f;
            camera.allowHDR = false;
            camera.targetTexture = film;
            camera.Render();
            camera.targetTexture = null;

            RenderTexture.active = film;
            onto.ReadPixels(new Rect(0f, 0f, Size, Size), 0, 0);
            onto.Apply(true);
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(film);
            foreach (var light in lights) light.enabled = true;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.ambientIntensity = intensity;
            RenderSettings.fog = fog;
            Object.DestroyImmediate(holder);
        }
    }

    /// <summary>Clothes get their colours some frames after they are shown for the first time.</summary>
    public static System.Collections.IEnumerator TakeSoon(Il2CppScheduleOne.NPCs.NPC sitter, Texture2D onto, Action<Exception> failed)
    {
        var model = sitter.Avatar;
        // Indoors the whole model is off, from afar only the body.
        var (whole, body) = (model.gameObject, model.BodyContainer.gameObject);
        var (wholeOff, bodyOff) = (!whole.activeSelf, !body.activeSelf);
        var until = Time.unscaledTime + 3f;
        for (var frame = 0; frame < 8 || Blinking(model) && Time.unscaledTime < until; frame++)
        {
            whole.SetActive(true);
            body.SetActive(true);
            yield return null;
            // The game may have been closed meanwhile.
            if (sitter == null || body == null) yield break;
        }
        try
        {
            Take(model, onto);
        }
        catch (Exception e)
        {
            failed(e);
        }
        if (bodyOff && (model.IsCulled || !sitter.isVisible)) body.SetActive(false);
        if (wholeOff && !sitter.isVisible) whole.SetActive(false);
    }

    private static bool Blinking(Avatar model) => model.Eyes is { } eyes && (eyes._leftEye._isBlinking || eyes._rightEye._isBlinking);

    /// <summary>A copy that only stands there: nothing of the character's own runs on it.</summary>
    private static GameObject Pose(Avatar model, Transform holder)
    {
        var copy = Object.Instantiate(model.gameObject, holder);
        copy.transform.localPosition = Vector3.zero;
        copy.transform.localRotation = Quaternion.identity;
        // Some need others: the last ones first, and again for what was held back.
        for (var pass = 0; pass < 4; pass++)
        {
            var scripts = copy.GetComponentsInChildren<MonoBehaviour>(true);
            for (var i = scripts.Length - 1; i >= 0; i--)
                if (scripts[i] != null) Object.DestroyImmediate(scripts[i]);
        }
        foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) if (renderer.TryCast<MeshRenderer>() == null && renderer.TryCast<SkinnedMeshRenderer>() == null) renderer.enabled = false;
        // Small in the picture is far away for the game, which would show the rough shapes.
        foreach (var details in copy.GetComponentsInChildren<LODGroup>(true)) details.ForceLOD(0);
        // From afar, or indoors, the body is off and a flat picture may stand in for it.
        if (model._impostor != null) Same(copy.transform, model.transform, model._impostor.transform).gameObject.SetActive(false);
        for (var part = Same(copy.transform, model.transform, model._attachmentAnchorProvider.Head); part != copy.transform; part = part.parent) part.gameObject.SetActive(true);
        foreach (var mesh in model.Appearance._bodyMeshes)
            for (var part = Same(copy.transform, model.transform, mesh.transform); part != copy.transform; part = part.parent) part.gameObject.SetActive(true);
        copy.SetActive(true);
        return copy;
    }

    /// <summary>The same place in the copy: many names are there twice.</summary>
    private static Transform Same(Transform copy, Transform original, Transform part) =>
        part == original ? copy : Same(copy, original, part.parent).GetChild(part.GetSiblingIndex());
}
