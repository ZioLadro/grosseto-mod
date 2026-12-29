using GrossetoMod.Core.Clients;
using GrossetoMod.UI;
using Il2CppScheduleOne.Avatar;
using Il2CppScheduleOne.Core.Avatar;
using Il2CppScheduleOne.Core.Weather;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.NPCs.Schedules;
using HarmonyLib;
using S1API.Entities;
using S1API.Economy;
using S1API.Entities.Customer;
using S1API.Map;
using S1API.Messaging;
using S1API.Products;
using UnityEngine;
using UnityEngine.AI;

namespace GrossetoMod.Game;

/// <summary>
/// A client who lives in the town. S1API finds the classes below this one by itself and creates one character per
/// save, on every PC. They are the game's own customers: samples, introductions and appointments are the game's.
/// This mod adds the visits to the player's home.
/// </summary>
public abstract class ClientNpc : NPC
{
    /// <summary>A reply button was pressed: client, label. Also works for buttons restored from a save.</summary>
    internal static event Action<string, string>? ReplyChosen;

    /// <summary>S1API also reads this from instances whose constructor never ran: no fields here or below.</summary>
    internal abstract ClientLook Look { get; }

    public override bool IsPhysical => true;
    public override bool IsCustomer => true;

    /// <summary>Whether a client may ask for an appointment now. Set while the clients module runs.</summary>
    internal static Func<string, bool>? MayAsk { get; set; }

    /// <summary>What the clients of the town think of hash, while the module runs.</summary>
    internal static HashTaste Taste { get; set; } = HashTaste.None;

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

    /// <summary>S1API creates the clients a few seconds after the save, and gives up on one that is hidden before that.</summary>
    internal bool IsReady => this.ToS1() is { } npc && npc != null && npc.IsSpawned;

    internal Customer? AsCustomer => this.ToS1() is { } npc && npc != null ? npc.GetComponent<Customer>() : null;

    /// <summary>An appointment in town asked for or agreed, with the player and not with a dealer.</summary>
    internal bool HasAppointment
    {
        get
        {
            if (AsCustomer is not { } customer) return false;
            var offer = customer.OfferedContractInfo;
            // The game forgets an accepted offer only on the PC of the player who accepts it: on the host it would stay open for ever.
            if (offer == null) Accepted.Remove(Look.ClientId);
            else if (customer.CurrentContract != null) Accepted[Look.ClientId] = offer.Pointer;
            else if (Accepted.TryGetValue(Look.ClientId, out var accepted) && accepted == offer.Pointer) offer = null;
            return customer.AssignedDealer == null && (offer != null || customer.CurrentContract != null);
        }
    }

    private static readonly Dictionary<string, IntPtr> Accepted = new();

    /// <summary>The visits take the client away from the day's round. Host only.</summary>
    internal void LeaveTown()
    {
        Schedule.Disable();
        var npc = this.ToS1();
        if (npc.isInBuilding && npc.CurrentBuilding != null) npc.ExitBuilding(npc.CurrentBuilding);
        npc.Movement.Stop();
    }

    /// <summary>Back in front of the house, and on with the day. Host only.</summary>
    internal void ReturnToTown()
    {
        var npc = this.ToS1();
        npc.Movement.Stop();
        npc.Movement.Warp(ClientBook.Doorstep(Look.ClientId));
        if (!npc.isVisible) npc.SetVisible(true, true);
        Schedule.Enable();
        Schedule.EnforceState();
    }

    /// <summary>Out of sight and still, for as long as the module is off. Host only.</summary>
    internal void Retire()
    {
        LeaveTown();
        var npc = this.ToS1();
        npc.Movement.Warp(ClientBook.Doorstep(Look.ClientId));
        npc.SetVisible(false, true);
    }

    /// <summary>S1API only corrects the height of the places to walk to: some would end up inside a wall.</summary>
    /// <returns>How many were moved, and how many have no ground nearby.</returns>
    internal (int moved, int lost) CheckRound()
    {
        int moved = 0, lost = 0;
        var agent = this.ToS1().GetComponentInChildren<NavMeshAgent>(true);
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        var home = ClientBook.Doorstep(Look.ClientId);
        foreach (var walk in this.ToS1().GetComponentsInChildren<NPCSignal_WalkToLocation>(true))
        {
            if (walk.Destination == null) continue;
            if (FindReachable(home, walk.Destination.position, filter) is not { } spot) lost++;
            else if (Vector3.Distance(spot, walk.Destination.position) > 0.1f)
            {
                walk.Destination.position = spot;
                moved++;
            }
        }
        return (moved, lost);
    }

    /// <summary>The nearest ground is not enough: it can be a patch on top of a kerb or a step that no road leads to.</summary>
    private static Vector3? FindReachable(Vector3 from, Vector3 wanted, NavMeshQueryFilter filter)
    {
        const int directions = 8;
        const float widest = 5f;
        for (var away = 0f; away <= widest; away += 1f)
            for (var i = 0; i < (away == 0f ? 1 : directions); i++)
            {
                var angle = i * 2f * MathF.PI / directions;
                var near = wanted + new Vector3(MathF.Cos(angle) * away, 0f, MathF.Sin(angle) * away);
                if (!NavMesh.SamplePosition(near, out var hit, 1f, filter)) continue;
                var path = new NavMeshPath();
                if (NavMesh.CalculatePath(from, hit.position, filter, path) && path.status == NavMeshPathStatus.PathComplete) return hit.position;
            }
        return null;
    }

    /// <summary>On this PC only.</summary>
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
        var profile = ClientBook.Of(look.ClientId);
        builder.WithIdentity(look.SaveId, look.Name, "")
            // Portraits of custom NPCs are not generated on game 0.4.8.
            .WithIcon(Portrait.Create(look))
            .WithSpawnPosition(ClientBook.Doorstep(look.ClientId))
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(body =>
            {
                body.Gender = look.Gender;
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
            .WithCustomerDefaults(customer => customer
                .WithSpending(profile.WeeklyBudgetMin, profile.WeeklyBudgetMax)
                .WithOrdersPerWeek(profile.OrdersPerWeekMin, profile.OrdersPerWeekMax)
                .WithOrderTime(profile.OrderTime)
                .WithStandards((CustomerStandard)profile.MinQuality)
                .AllowDirectApproach(true)
                .WithCallPoliceChance(0f)
                .WithAffinities(Enum.GetValues<DrugType>().Select(drug => (drug, profile.Affinity(drug.ToString()))))
                .WithPreferredPropertiesById(profile.Effects))
            .WithRelationshipDefaults(relation =>
            {
                // The game writes both directions of a connection.
                relation.WithDelta(2f).SetUnlocked(false).SetUnlockType(NPCRelationship.UnlockType.DirectApproach)
                    .WithConnectionsById(ClientBook.Profiles.Where(p => p.IntroducedBy == look.ClientId || p.Id == profile.IntroducedBy).Select(p => ClientLook.Prefix + p.Id));
            })
            .WithSchedule(day =>
            {
                foreach (var stop in profile.Stops) day.WalkTo(ClientBook.Spot(look.ClientId, stop.At), stop.From, warpIfSkipped: true, name: "Grosseto " + stop.From);
                day.StayInBuilding(Building.GetByName(ClientBook.HouseOf(look.ClientId)), profile.BackHome, profile.MinutesAtHome, name: "Grosseto home");
            });
    }

    protected override void OnCreated()
    {
        base.OnCreated();
        Appearance.Build();
        Schedule.Enable();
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
    public string SaveId => Prefix + ClientId;
    public const string Prefix = "grossetomod_";

    /// <summary>0 for a man, 1 for a woman, as the game shapes the body.</summary>
    public float Gender { get; init; }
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

/// <summary>The game's own requests from our clients follow this mod's limits. Everybody else is left alone.</summary>
[HarmonyPatch(typeof(Customer))]
internal static class ClientRequestsPatch
{
    [HarmonyPatch(nameof(Customer.ShouldTryGenerateDeal)), HarmonyPrefix]
    private static bool ShouldTryGenerateDeal(Customer __instance, ref bool __result) => Allow(__instance, ref __result);

    /// <summary>Clients cannot walk to Hyland Point to ask in person.</summary>
    [HarmonyPatch(nameof(Customer.ShouldTryApproachPlayer)), HarmonyPrefix]
    private static bool ShouldTryApproachPlayer(Customer __instance, ref bool __result) =>
        Allow(__instance, ref __result) && (IdOf(__instance) == null || GameApi.AnyPlayer(TownWorld.IsInside));

    /// <summary>The game pays more for a delivery in the rain, but no weather of its own reaches the town: without this the deal breaks off halfway.</summary>
    [HarmonyPatch(nameof(Customer.ProcessHandover)), HarmonyPrefix]
    private static void ProcessHandover(Customer __instance)
    {
        if (IdOf(__instance) == null) return;
        // A copy: the original belongs to the weather of Hyland Point.
        var here = new WeatherConditions();
        if (TownRain.Weather()?.WeatherProfile.Conditions is { } conditions) here.Set(conditions);
        __instance.NPC._currentWeatherConditionsForEntity = here;
    }

    /// <summary>From 0 to 1 while a client of the town makes up their mind, dealers' orders included.</summary>
    private static double? _roll;

    [HarmonyPatch(nameof(Customer.TryGenerateContract)), HarmonyPrefix]
    private static void BeforeOrder(Customer __instance) => _roll = IdOf(__instance) == null ? null : UnityEngine.Random.value;

    [HarmonyPatch(nameof(Customer.TryGenerateContract)), HarmonyFinalizer]
    private static void AfterOrder() => _roll = null;

    /// <summary>Hash or not is decided first, then the game chooses with its own rules among what is left. GetWeightedRandomProduct itself cannot be patched: its out parameters break the call for every customer.</summary>
    [HarmonyPatch(nameof(Customer.GetOrderableProductsWithQuantities)), HarmonyPostfix]
    private static void Orderable(Il2CppSystem.Collections.Generic.List<Il2CppSystem.Tuple<Il2CppScheduleOne.Product.ProductDefinition, int>> __result)
    {
        if (_roll is not { } roll || __result == null) return;
        bool hash = false, others = false;
        for (var i = 0; i < __result.Count; i++)
            if (HashProducts.IsHash(__result[i].Item1.ID)) hash = true;
            else others = true;
        if (ClientNpc.Taste.Choose(hash, others, roll) is not { } wanted) return;
        for (var i = __result.Count - 1; i >= 0; i--)
            if (HashProducts.IsHash(__result[i].Item1.ID) != wanted) __result.RemoveAt(i);
    }

    /// <summary>The one place where the bonus is added: what is agreed here is what the client pays, to the player or to a dealer.</summary>
    [HarmonyPatch(nameof(Customer.TryGenerateContract)), HarmonyPostfix]
    private static void Priced(Customer __instance, Il2CppScheduleOne.Quests.ContractInfo __result)
    {
        if (__result?.Products == null || __result.Products.entries.Count == 0 || IdOf(__instance) == null) return;
        __result.Payment = ClientNpc.Taste.Payment(__result.Payment, HashProducts.IsHash(__result.Products.entries[0].ProductID));
    }

    private static bool Allow(Customer customer, ref bool result)
    {
        if (IdOf(customer) is not { } id || ClientNpc.MayAsk?.Invoke(id) == true) return true;
        result = false;
        return false;
    }

    private static string? IdOf(Customer customer)
    {
        var id = customer == null || customer.NPC == null ? null : customer.NPC.ID;
        return id != null && id.StartsWith(ClientLook.Prefix) ? id[ClientLook.Prefix.Length..] : null;
    }
}
