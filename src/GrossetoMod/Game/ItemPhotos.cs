using S1API.Rendering;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Pictures of our models, taken with the game's own machine for icons. It works only once the game is on screen, later than the items
/// are needed: until then the picture is clear, and the same one is then filled in, wherever the game has put it.
/// </summary>
internal static class ItemPhotos
{
    private const int Size = 256, MostTries = 20;
    private const float Every = 0.5f;

    private static readonly Dictionary<string, Sprite> Sprites = new();
    private static readonly Dictionary<string, (Func<GameObject> Model, float Fill, int Tries)> Waiting = new();
    private static float _next;

    /// <param name="model">Makes the model to photograph. It is destroyed afterwards.</param>
    /// <param name="fill">How much of the picture it takes: thin models need more.</param>
    public static Sprite Of(string id, Func<GameObject> model, float fill = 0.72f)
    {
        if (Sprites.TryGetValue(id, out var known) && known != null) return known;
        var film = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        film.SetPixels32(new Color32[Size * Size]);
        film.Apply();
        var sprite = Sprite.Create(film, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        Waiting[id] = (model, fill, 0);
        return Sprites[id] = sprite;
    }

    public static Sprite? Known(string id) => Sprites.GetValueOrDefault(id);

    /// <summary>To be called while a game is open.</summary>
    public static void Update()
    {
        if (Waiting.Count == 0 || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Every;
        var (id, (make, fill, tries)) = Waiting.First();
        var model = make();
        try
        {
            var picture = IconFactory.GenerateIcon(model.transform, Size, true, true, fill);
            if (picture != null)
            {
                var film = Sprites[id].texture;
                film.SetPixels32(picture.GetPixels32());
                film.Apply();
                Object.Destroy(picture);
            }
            if (picture != null || tries + 1 >= MostTries) Waiting.Remove(id);
            else Waiting[id] = (make, fill, tries + 1);
            if (picture == null && tries + 1 >= MostTries) MelonLoader.MelonLogger.Warning($"[GrossetoMod] No picture of {id}");
        }
        finally
        {
            Object.Destroy(model);
        }
    }
}
