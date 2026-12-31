using GrossetoMod.Core.Map;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The materials of the town, made with the pictures that Hyland Point uses.
/// The game's own materials are only read or copied, never changed: its map must stay as it is.
/// </summary>
internal sealed class TownSkin
{
    /// <summary>Picture, bumps and mean brightness (linear) of each material. The mean lets a colour come out as it was chosen.</summary>
    private static readonly Dictionary<Stuff, (string Picture, string? Bumps, float Mean)> Sources = new()
    {
        [Stuff.Plaster] = ("Plaster1_BW_Albedo", "Plaster1_NRM", 0.544f),
        [Stuff.Brick] = ("Brick albedo", "Brick normal", 0.451f),
        [Stuff.Stone] = ("concrete", null, 0.288f),
        [Stuff.Slabs] = ("Concrete_Sidewalk_B", "Concrete_Sidewalk_B_nm", 0.179f),
        [Stuff.Pavers] = ("tilepath", "tilepath_normal", 0.356f),
        [Stuff.Flags] = ("Granite Crazy Paving 1046 x 1046 mm texture", "Granite Crazy Paving 1046 x 1046 mm normal", 0.365f),
        [Stuff.Asphalt] = ("TCom_AsphaltCloseups0048_1_seamless_M", null, 0.164f),
        [Stuff.Gravel] = ("TCom_AsphaltCloseups0048_1_seamless_M", null, 0.164f),
        [Stuff.Wood] = ("wood", null, 0.803f),
        [Stuff.Marble] = ("marble", null, 0.756f),
        [Stuff.Grass] = ("Terrain grass", null, 0f),
        [Stuff.Crops] = ("Terrain grass", null, 0f),
        // Indoors the tints are those of the game, so there is no brightness to make up for.
        [Stuff.Wall] = ("Plaster_Wall_Painted01_Color", "Plaster_Wall_Painted01_normal", 0f),
        [Stuff.Wallpaper] = ("floral-motif-wallpaper-128-mm-architextures", null, 0f),
        [Stuff.Boards] = ("Douglas Fir Staggered 1530 x 1500 mm texture", "Douglas Fir Staggered 1530 x 1500 mm normal", 0f),
        [Stuff.Squares] = ("Tile Albedo", "Tile Normal", 0f),
        [Stuff.Sheet] = ("Aluminum sheet albedo", "Aluminum sheet normal", 0f),
        [Stuff.Screed] = ("Concrete_Floor_02_Color", null, 0f),
        [Stuff.Panels] = ("Planks_A", "Planks_A_nm", 0f),
        [Stuff.PaleWood] = ("wood_lighter", null, 0f),
    };

    /// <summary>Mean colour (linear) of the picture of the grass: crops are the same picture, tinted.</summary>
    private static readonly Color LawnMean = new(0.0282f, 0.0476f, 0.0150f);

    private readonly MelonLogger.Instance _log;
    private readonly Func<Object, Object> _own;
    private readonly Shader _shader;
    private readonly byte[] _sheet;
    private readonly Dictionary<string, Texture> _pictures = new();
    private readonly Dictionary<uint, Material> _materials = new();
    private readonly Dictionary<uint, Material> _dresses = new();
    private readonly Dictionary<string, Material?> _prints = new();
    private readonly List<string> _missing = new();
    private Texture2D? _tiles, _ads;
    private float _tilesMean;

    /// <summary>Adverts with a lamp inside.</summary>
    public List<Material> Lit { get; } = new();

    /// <param name="own">Takes note of what has to be destroyed with the town.</param>
    public TownSkin(MelonLogger.Instance log, Shader shader, byte[] sheet, Func<Object, Object> own)
    {
        (_log, _shader, _sheet, _own) = (log, shader, sheet, own);
        var wanted = Sources.Values.SelectMany(s => new[] { s.Picture, s.Bumps }).Where(n => n != null).ToHashSet();
        foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            if (texture != null && texture.name is var name && wanted.Contains(name) && (!_pictures.TryGetValue(name, out var other) || other.width < texture.width)) _pictures[name] = texture;
    }

    /// <summary>Whether the game has the picture for this. Without it, the flat colour does.</summary>
    public bool Covers(uint color) => Paint.StuffOf(color) switch
    {
        Stuff.Flat => false,
        Stuff.Tiles => true,
        var stuff => Sources.TryGetValue(stuff, out var source) && Has(source.Picture),
    };

    private bool Has(string picture)
    {
        if (_pictures.ContainsKey(picture)) return true;
        if (!_missing.Contains(picture)) _missing.Add(picture);
        return false;
    }

    public Material Of(uint color)
    {
        if (_materials.TryGetValue(color, out var known)) return known;
        var stuff = Paint.StuffOf(color);
        var material = New($"Grosseto{stuff}");
        var mean = 0f;
        if (stuff == Stuff.Tiles)
        {
            material.SetTexture("_BaseMap", Tiles());
            mean = _tilesMean;
        }
        else
        {
            var source = Sources[stuff];
            mean = source.Mean;
            material.SetTexture("_BaseMap", _pictures[source.Picture]);
            if (source.Bumps != null && _pictures.TryGetValue(source.Bumps, out var bumps))
            {
                material.SetTexture("_BumpMap", bumps);
                material.EnableKeyword("_NORMALMAP");
            }
        }
        if (stuff == Stuff.Crops)
        {
            var wanted = Tone(color).linear;
            material.SetColor("_BaseColor", new Color(wanted.r / LawnMean.r, wanted.g / LawnMean.g, wanted.b / LawnMean.b).gamma);
        }
        if (Paint.Indoors(stuff)) material.SetColor("_BaseColor", Tone(color));
        // Grass is already of its own colour, the same as in Hyland Point.
        if (mean > 0f)
        {
            var wanted = Tone(color).linear;
            material.SetColor("_BaseColor", new Color(wanted.r / mean, wanted.g / mean, wanted.b / mean).gamma);
        }
        return _materials[color] = material;
    }

    /// <summary>For the rooms that can be changed: their faces are measured in metres, so that any picture fits.</summary>
    public Material Dress(uint color)
    {
        if (_dresses.TryGetValue(color, out var known)) return known;
        Material material;
        if (Covers(color))
        {
            material = Own(new Material(Of(color)));
            var scale = Vector2.one / Cover.Metres(Paint.StuffOf(color));
            material.SetTextureScale("_BaseMap", scale);
            material.SetTextureScale("_BumpMap", scale);
        }
        else
        {
            material = New("GrossetoRoom");
            material.SetColor("_BaseColor", Tone(color));
        }
        return _dresses[color] = material;
    }

    /// <summary>A flat colour as it must appear in the game.</summary>
    public static Color Tone(uint color)
    {
        var rgb = Paint.Toned(color);
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }

    public Material New(string name)
    {
        var material = Own(new Material(_shader) { name = name });
        material.SetFloat("_Smoothness", 0f);
        material.SetFloat("_Metallic", 0f);
        return material;
    }

    /// <summary>The material of an advert or a stain. Null if the game does not have it.</summary>
    public Material? Print(string name, bool lit)
    {
        var ours = !name.StartsWith(Ads.GameMark);
        var key = (ours ? "sheet" : name) + (lit ? " lit" : "");
        if (_prints.TryGetValue(key, out var known)) return known;
        Material? material = null;
        if (ours)
        {
            material = New("GrossetoAds");
            material.SetTexture("_BaseMap", Sheet());
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
        else
        {
            _all ??= Resources.FindObjectsOfTypeAll<Material>().Where(m => m != null).GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());
            var wanted = name[Ads.GameMark.Length..];
            if (_all.TryGetValue(wanted, out var original)) material = Own(new Material(original) { name = "Grosseto " + wanted });
            else _missing.Add(wanted);
        }
        if (lit && material != null)
        {
            material.SetTexture("_EmissionMap", material.GetTexture("_BaseMap"));
            Lit.Add(material);
        }
        return _prints[key] = material;
    }

    private Dictionary<string, Material>? _all;

    public void Report()
    {
        _all = null;
        if (_missing.Count > 0) _log.Warning("Town: the game has no " + string.Join(", ", _missing) + ": plain colours instead");
    }

    private Texture2D Tiles()
    {
        if (_tiles != null) return _tiles;
        var shades = RoofTiles.Draw();
        _tiles = Own(new Texture2D(RoofTiles.Size, RoofTiles.Size, TextureFormat.RGBA32, true) { name = "GrossetoTiles", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 });
        _tiles.SetPixels32(new Il2CppStructArray<Color32>(shades.Select(s => { var b = (byte)(s * 255f); return new Color32(b, b, b, 255); }).ToArray()));
        _tiles.Apply(true);
        _tiles.Compress(true);
        _tilesMean = shades.Average(s => MathF.Pow(s, 2.2f));
        return _tiles;
    }

    private Texture2D Sheet()
    {
        if (_ads != null) return _ads;
        _ads = Own(new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "GrossetoAds", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 });
        if (!ImageConversion.LoadImage(_ads, new Il2CppStructArray<byte>(_sheet))) throw new InvalidOperationException("the sheet of adverts is broken");
        _ads.Compress(true);
        return _ads;
    }

    private T Own<T>(T item) where T : Object
    {
        _own(item);
        return item;
    }
}
