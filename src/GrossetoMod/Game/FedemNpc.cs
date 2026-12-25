using GrossetoMod.UI;
using S1API.Entities;
using S1API.Entities.Appearances.AccessoryFields;
using S1API.Entities.Appearances.BodyLayerFields;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using S1API.Messaging;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// S1API finds this class by itself and creates one Fedem per save, on every PC. He is not one of
/// the game's customers, so the game never arranges deals of its own with him.
/// </summary>
public sealed class FedemNpc : NPC
{
    /// <summary>Written into save files: never change it.</summary>
    public const string SaveId = "grossetomod_fedem";

    /// <summary>Where he stands, invisible, between visits.</summary>
    internal static readonly Vector3 Home = new(-53.57f, 1.065f, 67.8f);

    /// <summary>A reply button was pressed. Also works for buttons restored from a save.</summary>
    internal static event Action<string>? ReplyChosen;

    public override bool IsPhysical => true;

    internal static Response Reply(string label, string text) =>
        new() { Label = label, Text = text, OnTriggered = () => ReplyChosen?.Invoke(label) };

    protected override void ConfigurePrefab(NPCPrefabBuilder builder)
    {
        var skin = new Color32(224, 178, 148, 255);
        var hair = new Color(0.36f, 0.22f, 0.12f);
        builder.WithIdentity(SaveId, "Fedem", "")
            // Portraits of custom NPCs are not generated on game 0.4.8.
            .WithIcon(Portrait.Create(skin, hair, new Color(0.25f, 0.5f, 0.4f)))
            .WithSpawnPosition(Home)
            .WithAppearanceDefaults(look =>
            {
                look.Gender = 0f;
                look.Height = 1.02f;
                look.Weight = 0.45f;
                look.SkinColor = skin;
                look.LeftEyeLidColor = skin;
                look.RightEyeLidColor = skin;
                look.HairPath = HairStyle.SidePartBob;
                look.HairColor = hair;
                look.EyebrowThickness = 0.8f;
                look.EyebrowRestingHeight = 0.2f;
                look.WithFaceLayer<Face>(Face.Smile, Color.black);
                look.WithFaceLayer<FacialHair>(FacialHair.Stubble, hair);
                look.WithBodyLayer<Shirts>(Shirts.FlannelButtonUp, new Color(0.25f, 0.5f, 0.4f));
                look.WithBodyLayer<Pants>(Pants.Jeans, new Color(0.18f, 0.24f, 0.36f));
                look.WithAccessoryLayer<Feet>(Feet.Sneakers, new Color(0.9f, 0.88f, 0.82f));
                look.WithAccessoryLayer<Head>(Head.SmallRoundGlasses, new Color(0.15f, 0.12f, 0.1f));
            })
            .WithRelationshipDefaults(relation => relation.WithDelta(2.5f).SetUnlocked(true));
    }

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        ClearConversationCategories();
    }

    protected override void OnResponseLoaded(Response response)
    {
        var label = response.Label;
        response.OnTriggered = () => ReplyChosen?.Invoke(label);
    }
}
