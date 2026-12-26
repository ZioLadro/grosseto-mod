using GrossetoMod.UI;
using S1API.Entities;
using S1API.Entities.Appearances.AccessoryFields;
using Il2CppScheduleOne.Avatar;
using Il2CppScheduleOne.Core.Avatar;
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

    /// <summary>
    /// S1API 3.3.0 files shirts and trousers under the naked body, where game 0.4.8 does not draw them.
    /// Runs on every PC, since clothes are not sent over the network. False while he is not spawned.
    /// </summary>
    internal static bool EnsureDressed()
    {
        var npc = Get<FedemNpc>();
        if (npc == null || npc.gameObject == null) return false;
        var avatar = npc.ToS1().Avatar;
        if (avatar == null || avatar.Appearance == null) return false;
        if (avatar.Appearance.IsAvatarObjectApplied("jeans")) return true;
        var clothes = new Il2CppSystem.Collections.Generic.List<SerializedAvatarObject>();
        // ApplyOutfit replaces everything worn: keep the shoes and glasses S1API did apply.
        var worn = avatar.Appearance._wornObjects;
        for (var i = 0; worn != null && i < worn.Count; i++)
            if (worn[i] != null && worn[i].Id != "maleunderwear") clothes.Add(worn[i].Serialize());
        clothes.Add(Garment("flannelbuttonupshirt", new Color(0.25f, 0.5f, 0.4f)));
        clothes.Add(Garment("jeans", new Color(0.18f, 0.24f, 0.36f)));
        avatar.Appearance.ApplyOutfit(clothes);
        return true;
    }

    private static SerializedAvatarObject Garment(string id, Color color) =>
        AvatarObjectLibrary.GetAvatarObjectById(id).SerializeWithPrimaryColor(color);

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
