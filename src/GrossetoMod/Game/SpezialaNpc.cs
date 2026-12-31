using S1API.Entities;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using static GrossetoMod.Game.Palette;

namespace GrossetoMod.Game;

/// <summary>An old herbalist: the seeds of the poppy come only from her.</summary>
public sealed class SpezialaNpc : TownSupplier
{
    /// <summary>Written into save files: never change it.</summary>
    internal const string SaveId = ClientLook.Prefix + "speziala";

    internal override ClientLook Look => new("speziala", "Speziala")
    {
        Gender = 1f, Height = 0.93f, Weight = 0.5f, EyesOpen = 0.38f, Eyebrows = 0.6f,
        Skin = new Color32(226, 186, 160, 255), Hair = new Color(0.68f, 0.68f, 0.7f), HairPath = HairStyle.Bun,
        Face = new[] { (Face.SlightSmile, Color.black), (Eyes.OldPersonWrinkles, new Color(0.45f, 0.28f, 0.22f)) },
        Clothes = new[]
        {
            ("buttonupshirt", new Color(0.55f, 0.52f, 0.42f)), ("longskirt", new Color(0.2f, 0.24f, 0.2f)), ("flats", DarkBrown), ("smallroundglasses", DarkBrown),
        },
    };

    internal override void EnsureDressed()
    {
        base.EnsureDressed();
        if (this.ToS1().Avatar is { } avatar && avatar != null && avatar._attachmentAnchorProvider?.UpperSpine is { } spine && spine != null) Shawl.Wear(avatar.transform, spine);
    }
}
