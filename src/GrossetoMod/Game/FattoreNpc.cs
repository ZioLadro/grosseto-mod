using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using static GrossetoMod.Game.Palette;

namespace GrossetoMod.Game;

/// <summary>Seeds, soil and fertilizer.</summary>
public sealed class FattoreNpc : TownSupplier
{
    /// <summary>Written into save files: never change it.</summary>
    internal const string SaveId = ClientLook.Prefix + "fattore";

    internal override ClientLook Look => new("fattore", "Fattore")
    {
        Height = 1.03f, Weight = 0.7f, EyesOpen = 0.45f, Eyebrows = 1.4f,
        Skin = new Color32(200, 146, 112, 255), Hair = new Color(0.45f, 0.42f, 0.38f), HairPath = HairStyle.Receding,
        Face = new[] { (Face.SlightSmile, Color.black), (Eyes.OldPersonWrinkles, new Color(0.34f, 0.2f, 0.14f)), (FacialHair.Goatee, new Color(0.45f, 0.42f, 0.38f)) },
        Clothes = new[]
        {
            ("flannelbuttonupshirt", new Color(0.24f, 0.36f, 0.22f)), ("openvest", new Color(0.4f, 0.3f, 0.18f)), ("jeans", new Color(0.36f, 0.3f, 0.22f)),
            ("belt", DarkBrown), ("combatboots", DarkBrown), ("flatcap", new Color(0.38f, 0.33f, 0.25f)),
        },
    };
}
