using GrossetoMod.UI;
using Il2CppScheduleOne.Avatar;
using Il2CppScheduleOne.Core.Avatar;
using S1API.Entities;
using S1API.Messaging;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// A visiting client. S1API finds the classes below this one by itself and creates one character per
/// save, on every PC. They are not the game's customers, so the game never arranges deals of its own with them.
/// </summary>
public abstract class ClientNpc : NPC
{
    /// <summary>Where the clients stand, invisible, between visits.</summary>
    internal static readonly Vector3 Home = new(-53.57f, 1.065f, 67.8f);

    /// <summary>A reply button was pressed: client, label. Also works for buttons restored from a save.</summary>
    internal static event Action<string, string>? ReplyChosen;

    /// <summary>S1API also reads this from instances whose constructor never ran: no fields here or below.</summary>
    internal abstract ClientLook Look { get; }

    public override bool IsPhysical => true;

    internal static ClientNpc? Find(string clientId) => All.OfType<ClientNpc>()
        .FirstOrDefault(npc => npc.Look.ClientId == clientId && npc.gameObject != null);

    /// <summary>
    /// S1API 3.3.0 files shirts and trousers under the naked body, where game 0.4.8 does not draw them.
    /// Runs on every PC, since clothes are not sent over the network.
    /// </summary>
    internal void EnsureDressed()
    {
        var look = Look;
        var avatar = this.ToS1().Avatar;
        if (avatar == null || avatar.Appearance == null || avatar.Appearance.IsAvatarObjectApplied(look.Clothes[0].Id)) return;
        var clothes = new Il2CppSystem.Collections.Generic.List<SerializedAvatarObject>();
        foreach (var (id, color) in look.Clothes)
        {
            var garment = AvatarObjectLibrary.GetAvatarObjectById(id);
            if (garment == null) throw new InvalidOperationException($"unknown garment '{id}'");
            clothes.Add(garment.SerializeWithPrimaryColor(color));
        }
        avatar.Appearance.ApplyOutfit(clothes);
    }

    /// <summary>On this PC only.</summary>
    /// <summary>S1API creates the clients a few seconds after the save, and gives up on one that is hidden before that.</summary>
    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    internal void ShowLocally(bool visible)
    {
        if (IsVisible != visible) this.ToS1().SetVisible(visible, false);
    }

    internal Response Reply(string label, string text)
    {
        var client = Look.ClientId;
        return new Response { Label = label, Text = text, OnTriggered = () => ReplyChosen?.Invoke(client, label) };
    }

    protected override void ConfigurePrefab(NPCPrefabBuilder builder)
    {
        var look = Look;
        builder.WithIdentity(look.SaveId, look.Name, "")
            // Portraits of custom NPCs are not generated on game 0.4.8.
            .WithIcon(Portrait.Create(look))
            .WithSpawnPosition(Home)
            .WithAppearanceDefaults(body =>
            {
                body.Gender = 0f;
                body.Height = look.Height;
                body.Weight = look.Weight;
                body.SkinColor = look.Skin;
                body.LeftEyeLidColor = look.Skin;
                body.RightEyeLidColor = look.Skin;
                body.LeftEye = body.RightEye = (look.EyesOpen, look.EyesOpen);
                body.HairPath = look.HairPath;
                body.HairColor = look.Hair;
                body.EyebrowThickness = look.Eyebrows;
                body.EyebrowRestingHeight = 0.2f;
                foreach (var (path, color) in look.Face) body.WithFaceLayer(path, color);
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
        var client = Look.ClientId;
        var label = response.Label;
        response.OnTriggered = () => ReplyChosen?.Invoke(client, label);
    }
}

/// <summary>How a client looks, on the street and in the phone's portrait.</summary>
internal sealed record ClientLook(string ClientId, string Name)
{
    /// <summary>Written into save files: never change it, nor the client ids.</summary>
    public string SaveId => "grossetomod_" + ClientId;

    public float Height { get; init; } = 1f;
    public float Weight { get; init; } = 0.4f;
    public float EyesOpen { get; init; } = 0.5f;
    public float Eyebrows { get; init; } = 0.9f;
    public Color32 Skin { get; init; }
    public Color Hair { get; init; }
    public string HairPath { get; init; } = "";
    public (string Path, Color Color)[] Face { get; init; } = Array.Empty<(string, Color)>();

    /// <summary>Game ids. The first one tells whether the client is already dressed.</summary>
    public (string Id, Color Color)[] Clothes { get; init; } = Array.Empty<(string, Color)>();

    /// <summary>Portrait only.</summary>
    public Color? Hat { get; init; }
    public bool WideBrim { get; init; }
    public Glasses Glasses { get; init; }
    public bool LongHair { get; init; }
    public bool Moustache { get; init; }
}

internal enum Glasses { None, Clear, Dark }
