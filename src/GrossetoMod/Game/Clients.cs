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
    internal override ClientLook Look => Appear;

    /// <summary>Also of <see cref="PartnerNpc"/>.</summary>
    internal static ClientLook Appear => new("dude", "Dude")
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

/// <summary>A baker awake all night, who talks about food.</summary>
public sealed class CiaccinoNpc : ClientNpc
{
    internal override ClientLook Look => new("ciaccino", "Ciaccino")
    {
        Height = 0.96f, Weight = 0.85f, EyesOpen = 0.35f,
        Skin = new Color32(234, 190, 164, 255), Hair = DarkBrown, HairPath = HairStyle.CloseBuzzCut,
        Face = new[] { (Face.SlightSmile, Color.black), (Eyes.TiredEyes, new Color(0.35f, 0.2f, 0.18f)), (FacialHair.Stubble, DarkBrown) },
        Clothes = new[] { ("tshirt", White), ("apron", new Color(0.86f, 0.82f, 0.74f)), ("jeans", Grey), ("sneakers", White), ("chefhat", White) },
        Hat = White,
    };
}

/// <summary>A courier in a hurry: one or two words at a time.</summary>
public sealed class LampoNpc : ClientNpc
{
    internal override ClientLook Look => new("lampo", "Lampo")
    {
        Height = 1.01f, Weight = 0.15f, EyesOpen = 0.65f,
        Skin = new Color32(172, 122, 92, 255), Hair = Black, HairPath = HairStyle.Spiky,
        Face = new[] { (Face.Agape, Color.black) },
        Clothes = new[] { ("vneckshirt", new Color(0.95f, 0.75f, 0.1f)), ("jorts", Black), ("sneakers", new Color(0.9f, 0.2f, 0.15f)), ("fingerlessgloves", Black), ("cap", new Color(0.95f, 0.75f, 0.1f)) },
        Hat = new Color(0.95f, 0.75f, 0.1f),
    };
}

/// <summary>A butcher who writes in capitals.</summary>
public sealed class BisteccaNpc : ClientNpc
{
    internal override ClientLook Look => new("bistecca", "Bistecca")
    {
        Height = 1.08f, Weight = 1f, Eyebrows = 1.5f,
        Skin = new Color32(232, 168, 146, 255), Hair = new Color(0.45f, 0.18f, 0.08f), HairPath = HairStyle.Balding,
        Face = new[] { (Face.OpenMouthSmile, Color.black), (FacialHair.Goatee, new Color(0.45f, 0.18f, 0.08f)) }, Moustache = true,
        Clothes = new[] { ("buttonupshirtrolled", White), ("apron", new Color(0.6f, 0.1f, 0.1f)), ("jeans", Denim), ("combatboots", Black), ("gloves", White) },
    };
}

/// <summary>Never lets go: a stream of short messages.</summary>
public sealed class ZanzaraNpc : ClientNpc
{
    internal override ClientLook Look => new("zanzara", "Zanzara")
    {
        Height = 0.92f, Weight = 0.05f, EyesOpen = 0.7f, Eyebrows = 0.6f,
        Skin = new Color32(240, 208, 184, 255), Hair = new Color(0.55f, 0.3f, 0.12f), HairPath = HairStyle.Mohawk,
        Face = new[] { (Face.Surprised, Color.black), (Eyes.Freckles, new Color(0.6f, 0.35f, 0.22f)) },
        Clothes = new[] { ("stainedsinglet", new Color(0.7f, 0.85f, 0.75f)), ("cargopants", new Color(0.4f, 0.42f, 0.3f)), ("sneakers", new Color(0.2f, 0.4f, 0.8f)), ("smallroundglasses", Black) },
        Glasses = Glasses.Clear,
    };
}

/// <summary>An absent-minded musician who leaves sentences unfinished.</summary>
public sealed class NebbiaNpc : ClientNpc
{
    internal override ClientLook Look => new("nebbia", "Nebbia")
    {
        Height = 1.05f, Weight = 0.2f, EyesOpen = 0.25f,
        Skin = new Color32(222, 188, 166, 255), Hair = new Color(0.5f, 0.5f, 0.55f), HairPath = HairStyle.LongCurly, LongHair = true,
        Face = new[] { (Face.NeutralPout, Color.black), (FacialHair.Stubble, Grey) },
        Clothes = new[] { ("openvest", new Color(0.3f, 0.25f, 0.42f)), ("tshirt", Grey), ("jeans", new Color(0.12f, 0.14f, 0.22f)), ("combatboots", DarkBrown), ("smallroundglasses", new Color(0.2f, 0.2f, 0.4f)) },
        Glasses = Glasses.Dark,
    };
}

/// <summary>A blunt barmaid with a sharp tongue.</summary>
public sealed class TramontanaNpc : ClientNpc
{
    internal override ClientLook Look => new("tramontana", "Tramontana")
    {
        Gender = 1f, Height = 0.99f, Weight = 0.3f, Eyebrows = 0.8f, EyesOpen = 0.45f,
        Skin = new Color32(226, 176, 146, 255), Hair = new Color(0.1f, 0.07f, 0.07f), HairPath = HairStyle.HighBun,
        Face = new[] { (Face.SmugPout, Color.black), (Eyes.EyeShadow, new Color(0.2f, 0.25f, 0.4f)) },
        Clothes = new[] { ("vneckshirt", Black), ("apron", new Color(0.15f, 0.35f, 0.3f)), ("jeans", Denim), ("sneakers", White), ("belt", DarkBrown) },
    };
}

/// <summary>A grumbling hunter: complains, then buys.</summary>
public sealed class CinghioNpc : ClientNpc
{
    internal override ClientLook Look => new("cinghio", "Cinghio")
    {
        Height = 1f, Weight = 0.8f, Eyebrows = 1.6f, EyesOpen = 0.35f,
        Skin = new Color32(204, 146, 112, 255), Hair = DarkBrown, HairPath = HairStyle.Receding,
        Face = new[] { (Face.FrownPout, Color.black), (Eyes.OldPersonWrinkles, new Color(0.35f, 0.2f, 0.14f)), (FacialHair.Goatee, DarkBrown) }, Moustache = true,
        Clothes = new[]
        {
            ("tacticalvest", new Color(0.32f, 0.33f, 0.18f)), ("flannelbuttonupshirt", new Color(0.5f, 0.2f, 0.12f)), ("cargopants", new Color(0.3f, 0.28f, 0.17f)),
            ("combatboots", DarkBrown), ("flatcap", new Color(0.32f, 0.33f, 0.18f)),
        },
        Hat = new Color(0.32f, 0.33f, 0.18f),
    };
}

/// <summary>A farmer who writes telegrams.</summary>
public sealed class TordoNpc : ClientNpc
{
    internal override ClientLook Look => new("tordo", "Tordo")
    {
        Height = 0.95f, Weight = 0.45f, EyesOpen = 0.4f,
        Skin = new Color32(190, 134, 100, 255), Hair = White, HairPath = HairStyle.Monk,
        Face = new[] { (Face.Neutral, Color.black), (Eyes.OldPersonWrinkles, new Color(0.32f, 0.2f, 0.13f)) },
        Clothes = new[] { ("overalls", new Color(0.28f, 0.38f, 0.3f)), ("buttonupshirtrolled", new Color(0.85f, 0.8f, 0.68f)), ("combatboots", new Color(0.16f, 0.2f, 0.14f)), ("buckethat", new Color(0.82f, 0.7f, 0.42f)) },
        Hat = new Color(0.82f, 0.7f, 0.42f), WideBrim = true,
    };
}

/// <summary>A fisherwoman from Marina: sea and weather in every sentence.</summary>
public sealed class SpigolaNpc : ClientNpc
{
    internal override ClientLook Look => new("spigola", "Spigola")
    {
        Gender = 1f, Height = 0.97f, Weight = 0.5f, Eyebrows = 0.9f,
        Skin = new Color32(196, 142, 108, 255), Hair = new Color(0.72f, 0.58f, 0.34f), HairPath = HairStyle.LowBun,
        Face = new[] { (Face.Smile, Color.black), (Eyes.Freckles, new Color(0.5f, 0.3f, 0.2f)) },
        Clothes = new[] { ("collarjacket", new Color(0.12f, 0.28f, 0.42f)), ("tshirt", White), ("cargopants", new Color(0.2f, 0.25f, 0.3f)), ("combatboots", new Color(0.8f, 0.65f, 0.15f)), ("beanie", new Color(0.6f, 0.12f, 0.12f)) },
        Hat = new Color(0.6f, 0.12f, 0.12f),
    };
}

/// <summary>An innkeeper who loves exclamation marks.</summary>
public sealed class BaccoNpc : ClientNpc
{
    internal override ClientLook Look => new("bacco", "Bacco")
    {
        Height = 0.98f, Weight = 1f, Eyebrows = 1.1f, EyesOpen = 0.55f,
        Skin = new Color32(236, 164, 140, 255), Hair = Grey, HairPath = HairStyle.Franklin,
        Face = new[] { (Face.OpenMouthSmile, Color.black), (FacialHair.Swirl, Grey) }, Moustache = true,
        Clothes = new[] { ("openvest", new Color(0.4f, 0.07f, 0.16f)), ("buttonupshirtrolled", new Color(0.93f, 0.88f, 0.78f)), ("jeans", new Color(0.24f, 0.18f, 0.14f)), ("belt", DarkBrown), ("dressshoes", DarkBrown) },
    };
}

/// <summary>A refined winemaker who tastes everything as if it were wine.</summary>
public sealed class MorellinoNpc : ClientNpc
{
    internal override ClientLook Look => new("morellino", "Morellino")
    {
        Height = 1.03f, Weight = 0.35f, Eyebrows = 0.8f,
        Skin = new Color32(216, 168, 138, 255), Hair = new Color(0.6f, 0.58f, 0.55f), HairPath = HairStyle.Tony,
        Face = new[] { (Face.SlightSmile, Color.black), (FacialHair.Goatee, new Color(0.6f, 0.58f, 0.55f)) }, Moustache = true,
        Clothes = new[]
        {
            ("blazer", new Color(0.42f, 0.34f, 0.24f)), ("buttonupshirt", new Color(0.75f, 0.82f, 0.9f)), ("jeans", new Color(0.36f, 0.3f, 0.24f)),
            ("dressshoes", DarkBrown), ("rectangularframeglasses", DarkBrown), ("porkpiehat", new Color(0.45f, 0.36f, 0.26f)),
        },
        Hat = new Color(0.45f, 0.36f, 0.26f), Glasses = Glasses.Clear,
    };
}

/// <summary>A noblewoman fallen on hard times, and too proud to show it.</summary>
public sealed class ContessaNpc : ClientNpc
{
    internal override ClientLook Look => new("contessa", "La Contessa")
    {
        Gender = 1f, Height = 1.02f, Weight = 0.15f, Eyebrows = 0.4f, EyesOpen = 0.4f,
        Skin = new Color32(244, 216, 200, 255), Hair = new Color(0.82f, 0.8f, 0.78f), HairPath = HairStyle.Bun,
        Face = new[] { (Face.NeutralPout, Color.black), (Eyes.OldPersonWrinkles, new Color(0.45f, 0.3f, 0.28f)), (Eyes.EyeShadow, new Color(0.4f, 0.2f, 0.45f)) },
        Clothes = new[] { ("blazer", new Color(0.24f, 0.1f, 0.3f)), ("buttonupshirt", White), ("longskirt", new Color(0.2f, 0.08f, 0.25f)), ("flats", Black), ("chain", new Color(0.9f, 0.75f, 0.35f)), ("gloves", White) },
    };
}
