using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using UnityEngine;
using static GrossetoMod.Game.Palette;

namespace GrossetoMod.Game;

internal static class Palette
{
    public static readonly Color Black = new(0.08f, 0.08f, 0.09f);
    public static readonly Color White = new(0.92f, 0.92f, 0.9f);
    public static readonly Color Denim = new(0.18f, 0.24f, 0.36f);
    public static readonly Color DarkBrown = new(0.2f, 0.13f, 0.08f);
    public static readonly Color Grey = new(0.45f, 0.45f, 0.46f);
}

/// <summary>Quick and competitive, always coming from a match.</summary>
public sealed class GgNpc : ClientNpc
{
    internal override ClientLook Look => new("gg", "GG")
    {
        Height = 0.97f, Weight = 0.2f, Eyebrows = 1.1f,
        Skin = new Color32(236, 198, 172, 255), Hair = new Color(0.12f, 0.35f, 0.75f), HairPath = HairStyle.Spiky,
        Face = new[] { (Face.SmugPout, Color.black), (Eyes.TiredEyes, new Color(0.35f, 0.2f, 0.25f)) },
        Clothes = new[] { ("tshirt", new Color(0.45f, 0.12f, 0.7f)), ("cargopants", Black), ("sneakers", new Color(0.2f, 0.85f, 0.4f)), ("fingerlessgloves", Black) },
    };
}

/// <summary>Relaxed and always late.</summary>
public sealed class DudeNpc : ClientNpc
{
    internal override ClientLook Look => new("dude", "Dude")
    {
        Height = 1.04f, Weight = 0.55f, EyesOpen = 0.3f,
        Skin = new Color32(214, 164, 128, 255), Hair = new Color(0.62f, 0.45f, 0.22f), HairPath = HairStyle.ShoulderLength, LongHair = true,
        Face = new[] { (Face.SlightSmile, Color.black), (FacialHair.Goatee, new Color(0.55f, 0.4f, 0.2f)) }, Moustache = true,
        Clothes = new[] { ("tshirt", new Color(0.95f, 0.55f, 0.2f)), ("jorts", new Color(0.35f, 0.47f, 0.62f)), ("sandals", DarkBrown) },
    };
}

/// <summary>A solitary herdsman of the Maremma.</summary>
public sealed class HorsemanNpc : ClientNpc
{
    internal override ClientLook Look => new("horseman", "Horseman")
    {
        Height = 1.05f, Weight = 0.35f, Eyebrows = 1.3f, EyesOpen = 0.4f,
        Skin = new Color32(186, 132, 98, 255), Hair = Grey, HairPath = HairStyle.Receding,
        Face = new[] { (Face.Neutral, Color.black), (Eyes.OldPersonWrinkles, new Color(0.3f, 0.18f, 0.12f)), (FacialHair.Stubble, Grey) },
        Clothes = new[]
        {
            ("buttonupshirtrolled", new Color(0.78f, 0.7f, 0.55f)), ("openvest", new Color(0.35f, 0.22f, 0.12f)), ("jeans", new Color(0.33f, 0.27f, 0.2f)),
            ("belt", DarkBrown), ("combatboots", DarkBrown), ("cowboyhat", new Color(0.25f, 0.17f, 0.1f)),
        },
        Hat = new Color(0.25f, 0.17f, 0.1f), WideBrim = true,
    };
}

/// <summary>Sly: haggles over everything.</summary>
public sealed class ZladroNpc : ClientNpc
{
    internal override ClientLook Look => new("zladro", "Zladro")
    {
        Height = 0.98f, Weight = 0.4f, EyesOpen = 0.38f, Eyebrows = 1.2f,
        Skin = new Color32(206, 154, 120, 255), Hair = Black, HairPath = HairStyle.CloseBuzzCut,
        Face = new[] { (Face.SmugPout, Color.black), (FacialHair.Stubble, Black) },
        Clothes = new[]
        {
            ("vneckshirt", new Color(0.55f, 0.08f, 0.1f)), ("bikerjacket", Black), ("jeans", Black),
            ("sneakers", White), ("chain", new Color(0.9f, 0.7f, 0.2f)), ("flatcap", Grey),
        },
        Hat = Grey,
    };
}

/// <summary>Elegant and hard to please.</summary>
public sealed class GyallusNpc : ClientNpc
{
    internal override ClientLook Look => new("gyallus", "Gyallus")
    {
        Height = 1.06f, Weight = 0.25f, Eyebrows = 0.6f,
        Skin = new Color32(228, 186, 160, 255), Hair = new Color(0.16f, 0.12f, 0.1f), HairPath = HairStyle.LongSlicked,
        Face = new[] { (Face.Neutral, Color.black), (FacialHair.Swirl, new Color(0.16f, 0.12f, 0.1f)) }, Moustache = true,
        Clothes = new[]
        {
            ("blazer", new Color(0.32f, 0.06f, 0.14f)), ("buttonupshirt", White), ("jeans", Black),
            ("belt", Black), ("dressshoes", Black), ("polex", new Color(0.9f, 0.7f, 0.2f)),
        },
    };
}

/// <summary>Paranoid, speaks in code.</summary>
public sealed class B8Npc : ClientNpc
{
    internal override ClientLook Look => new("b8", "B8")
    {
        Height = 0.95f, Weight = 0.3f,
        Skin = new Color32(150, 104, 78, 255), Hair = Black, HairPath = HairStyle.BuzzCut,
        Face = new[] { (Face.Agitated, Color.black), (Eyes.TiredEyes, new Color(0.25f, 0.14f, 0.12f)) },
        Clothes = new[]
        {
            ("collarjacket", new Color(0.3f, 0.34f, 0.2f)), ("tshirt", Grey), ("cargopants", new Color(0.25f, 0.27f, 0.2f)),
            ("combatboots", Black), ("gloves", Black), ("buckethat", new Color(0.3f, 0.34f, 0.2f)), ("thelegendsunglasses", Black),
        },
        Hat = new Color(0.3f, 0.34f, 0.2f), WideBrim = true, Glasses = Glasses.Dark,
    };
}

/// <summary>Never stops talking, and knows everybody's business.</summary>
public sealed class BlackmouthNpc : ClientNpc
{
    internal override ClientLook Look => new("blackmouth", "Blackmouth")
    {
        Height = 0.99f, Weight = 0.9f, Eyebrows = 1.1f,
        Skin = new Color32(232, 180, 152, 255), Hair = new Color(0.3f, 0.2f, 0.14f), HairPath = HairStyle.Balding,
        Face = new[] { (Face.OpenMouthSmile, Color.black), (FacialHair.Goatee, Black) }, Moustache = true,
        Clothes = new[]
        {
            ("overalls", Denim), ("tshirt", new Color(0.92f, 0.8f, 0.25f)), ("sneakers", DarkBrown),
            ("rectangularframeglasses", Black), ("porkpiehat", new Color(0.55f, 0.42f, 0.28f)),
        },
        Hat = new Color(0.55f, 0.42f, 0.28f), Glasses = Glasses.Clear,
    };
}

/// <summary>Kind, loyal and on time.</summary>
public sealed class FedemNpc : ClientNpc
{
    internal override ClientLook Look => new("fedem", "Fedem")
    {
        Height = 1.02f, Weight = 0.45f, Eyebrows = 0.8f,
        Skin = new Color32(224, 178, 148, 255), Hair = new Color(0.36f, 0.22f, 0.12f), HairPath = HairStyle.SidePartBob,
        Face = new[] { (Face.Smile, Color.black), (FacialHair.Stubble, new Color(0.36f, 0.22f, 0.12f)) },
        Clothes = new[]
        {
            ("flannelbuttonupshirt", new Color(0.25f, 0.5f, 0.4f)), ("jeans", Denim),
            ("sneakers", new Color(0.9f, 0.88f, 0.82f)), ("smallroundglasses", new Color(0.15f, 0.12f, 0.1f)),
        },
        Glasses = Glasses.Clear,
    };
}
