using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Pills;
using GrossetoMod.UI;
using Il2CppScheduleOne.Avatar;
using Il2CppScheduleOne.Core.Avatar;
using Il2CppScheduleOne.Core.Weather;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.NPCs.Relation;
using HarmonyLib;
using S1API.Entities;
using S1API.Economy;
using S1API.Entities.Customer;
using S1API.Map;
using S1API.Messaging;
using S1API.Products;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// A client who lives in the town. S1API finds the classes below this one by itself and creates one character per
/// save, on every PC. They are the game's own customers: samples, introductions and appointments are the game's.
/// Friends have some of their appointments at the player's door, see <see cref="HomeDeals"/>.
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

    /// <summary>The same for pills, for those who take them.</summary>
    internal static PillTaste PillTaste { get; set; } = PillTaste.None;

    /// <summary>The game saves the tastes of every customer: a new one of theirs would not be seen in the saves that already have them.</summary>
    internal void LearnToLike(Il2CppScheduleOne.Product.EDrugType drug, float least)
    {
        if (AsCustomer?.currentAffinityData?.ProductAffinities is not { } tastes) return;
        for (var i = 0; i < tastes.Count; i++)
            if (tastes[i].DrugType == drug && tastes[i].Affinity < 0f) tastes[i].Affinity = least;
    }

    internal static ClientNpc? Find(string clientId) => All.OfType<ClientNpc>()
        .FirstOrDefault(npc => npc.Look.ClientId == clientId && npc.gameObject != null);

    /// <summary>Null for a customer who is not of the town.</summary>
    internal static string? IdOf(Customer? customer)
    {
        var id = customer == null || customer.NPC == null ? null : customer.NPC.ID;
        return id != null && id.StartsWith(ClientLook.Prefix) ? id[ClientLook.Prefix.Length..] : null;
    }

    internal static string NameOfProduct(string id) => Il2CppScheduleOne.Registry.GetItem(id)?.Name ?? id;

    internal void EnsureDressed() => Look.Dress(this);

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
    internal void LeaveTown() => Townsfolk.LeaveTown(this);

    /// <summary>Back in front of the house, and on with the day. Host only.</summary>
    internal void ReturnToTown() => Townsfolk.ReturnToTown(this, ClientBook.Doorstep(Look.ClientId));

    /// <summary>Out of sight and still, for as long as the module is off. Host only.</summary>
    internal void Retire() => Townsfolk.Retire(this, ClientBook.Doorstep(Look.ClientId));

    internal (int moved, int lost) CheckRound() => Townsfolk.CheckRound(this, ClientBook.Doorstep(Look.ClientId));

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
            .WithIcon(Portrait.Of(look.SaveId))
            .WithSpawnPosition(ClientBook.Doorstep(look.ClientId))
            .WithRegion(ClientBook.Region)
            .WithAppearanceDefaults(look.Shape)
            .WithCustomerDefaults(customer => customer
                .WithSpending(profile.WeeklyBudgetMin, profile.BudgetOfAFriend)
                .WithOrdersPerWeek(profile.OrdersPerWeekMin, profile.OrdersOfAFriend)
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

    public void Shape(NPCPrefabBuilder.AvatarDefaultsBuilder body)
    {
        body.Gender = Gender;
        body.Height = Height;
        body.Weight = Weight;
        body.SkinColor = Skin;
        body.LeftEyeLidColor = Skin;
        body.RightEyeLidColor = Skin;
        body.LeftEye = body.RightEye = (EyesOpen, EyesOpen);
        body.HairPath = HairPath;
        body.HairColor = Hair;
        body.EyebrowThickness = Eyebrows;
        body.EyebrowRestingHeight = 0.2f;
        foreach (var (path, color) in Face) body.WithFaceLayer(path, color);
    }

    /// <summary>
    /// S1API 3.3.0 files shirts and trousers under the naked body, where game 0.4.8 does not draw them.
    /// Runs on every PC, since clothes are not sent over the network.
    /// </summary>
    public void Dress(NPC npc)
    {
        var avatar = npc.ToS1().Avatar;
        if (avatar == null || avatar.Appearance == null) return;
        if (avatar.Appearance.IsAvatarObjectApplied(Clothes[0].Id))
        {
            Portrait.Shoot(SaveId, npc.ToS1());
            return;
        }
        Redress(npc, Clothes);
    }

    public void Redress(NPC npc, (string Id, Color Color)[] wanted)
    {
        var clothes = new Il2CppSystem.Collections.Generic.List<SerializedAvatarObject>();
        foreach (var (id, color) in wanted)
        {
            var garment = AvatarObjectLibrary.GetAvatarObjectById(id);
            if (garment == null) throw new InvalidOperationException($"unknown garment '{id}'");
            clothes.Add(garment.SerializeWithPrimaryColor(color));
        }
        npc.ToS1().Avatar.Appearance.ApplyOutfit(clothes);
    }
}

/// <summary>
/// The game takes a free sample only to friends of a customer. Those nobody introduces are where one starts in Grosseto:
/// everybody has heard of them.
/// </summary>
[HarmonyPatch(typeof(NPCRelationData), nameof(NPCRelationData.IsMutuallyKnown))]
internal static class FirstClientsPatch
{
    [HarmonyPostfix]
    private static void Known(NPCRelationData __instance, ref bool __result)
    {
        if (__result || __instance.NPC is not { } npc || npc == null || npc.ID is not { } id || !id.StartsWith(ClientLook.Prefix)) return;
        var client = id[ClientLook.Prefix.Length..];
        __result = ClientBook.Profiles.Any(p => p.Id == client && p.IntroducedBy.Length == 0);
    }
}

/// <summary>The game's own requests from our clients follow this mod's limits. Everybody else is left alone.</summary>
[HarmonyPatch(typeof(Customer))]
internal static class ClientRequestsPatch
{
    [HarmonyPatch(nameof(Customer.ShouldTryGenerateDeal)), HarmonyPrefix]
    private static bool ShouldTryGenerateDeal(Customer __instance, ref bool __result) => Allow(__instance, ref __result);

    /// <summary>Clients cannot walk to Hyland Point to ask in person.</summary>
    [HarmonyPatch(nameof(Customer.ShouldTryApproachPlayer)), HarmonyPrefix]
    private static bool ShouldTryApproachPlayer(Customer __instance, ref bool __result) =>
        Allow(__instance, ref __result) && GameApi.AnyPlayer(at => InReach(__instance, at));

    /// <summary>The same when there are players in both places.</summary>
    [HarmonyPatch(nameof(Customer.RequestProduct), typeof(Il2CppScheduleOne.PlayerScripts.Player)), HarmonyPrefix]
    private static bool RequestProduct(Customer __instance, Il2CppScheduleOne.PlayerScripts.Player target) =>
        target == null || InReach(__instance, target.PlayerBasePosition);

    /// <summary>Nobody goes from one place to the other on foot, whoever lives in Hyland Point included.</summary>
    private static bool InReach(Customer customer, Vector3 player) => TownWorld.IsInside(player) == (IdOf(customer) != null);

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
    private static void Orderable(Customer __instance, Il2CppSystem.Collections.Generic.List<Il2CppSystem.Tuple<Il2CppScheduleOne.Product.ProductDefinition, int>> __result)
    {
        if (_roll is not { } roll || __result == null || IdOf(__instance) is not { } id) return;
        // Few want heroin. The others buy something else, if there is anything else.
        if (!ClientBook.Of(id).Drugs.Contains("Heroin")) KeepIfAny(__result, p => !HeroinProducts.IsHeroin(p));
        var likes = ClientBook.Of(id).Pill;
        var pills = 0;
        for (var i = 0; i < __result.Count; i++)
            if (PillId.IsPill(__result[i].Item1.ID)) pills++;
        // Whoever does not take them buys something else, if there is anything else.
        var pill = likes == null ? pills > 0 && pills < __result.Count ? false : (bool?)null : ClientNpc.PillTaste.Choose(pills > 0, pills < __result.Count, ref roll);
        if (pill != null) Keep(__result, p => PillId.IsPill(p) == pill);
        if (pill == true || pills > 0 && __result.Count == pills)
        {
            // Of those on sale, the ones most like the favourite.
            var best = 0;
            for (var i = 0; i < __result.Count; i++) best = Math.Max(best, PillTaste.Match(likes, PillId.LookOf(__result[i].Item1.ID)));
            if (best > 0) Keep(__result, p => PillTaste.Match(likes, PillId.LookOf(p)) == best);
            return;
        }
        bool hash = false, others = false;
        for (var i = 0; i < __result.Count; i++)
            if (HashProducts.IsHash(__result[i].Item1.ID)) hash = true;
            else others = true;
        if (ClientNpc.Taste.Choose(hash, others, roll) is not { } wanted) return;
        Keep(__result, p => HashProducts.IsHash(p) == wanted);
    }

    private static void KeepIfAny(Il2CppSystem.Collections.Generic.List<Il2CppSystem.Tuple<Il2CppScheduleOne.Product.ProductDefinition, int>> products, Func<string, bool> wanted)
    {
        for (var i = 0; i < products.Count; i++)
            if (wanted(products[i].Item1.ID))
            {
                Keep(products, wanted);
                return;
            }
    }

    private static void Keep(Il2CppSystem.Collections.Generic.List<Il2CppSystem.Tuple<Il2CppScheduleOne.Product.ProductDefinition, int>> products, Func<string, bool> wanted)
    {
        for (var i = products.Count - 1; i >= 0; i--)
            if (!wanted(products[i].Item1.ID)) products.RemoveAt(i);
    }

    /// <summary>The one place where the bonus is added: what is agreed here is what the client pays, to the player or to a dealer.</summary>
    [HarmonyPatch(nameof(Customer.TryGenerateContract)), HarmonyPostfix]
    private static void Priced(Customer __instance, Dealer dealer, ref Il2CppScheduleOne.Quests.ContractInfo __result)
    {
        if (__result?.Products == null || __result.Products.entries.Count == 0 || IdOf(__instance) is not { } id) return;
        var product = __result.Products.entries[0].ProductID;
        __result.Payment = ClientNpc.Taste.Payment(__result.Payment, HashProducts.IsHash(product));
        __result.Payment = ClientNpc.PillTaste.Payment(__result.Payment, PillTaste.Match(ClientBook.Of(id).Pill, PillId.LookOf(product)));
        if (dealer == null && HomeDeals.Arrange?.Invoke(id, __result) == false) __result = null!;
    }

    private static bool Allow(Customer customer, ref bool result)
    {
        if (IdOf(customer) is not { } id || ClientNpc.MayAsk?.Invoke(id) == true) return true;
        result = false;
        return false;
    }

    private static string? IdOf(Customer customer) => ClientNpc.IdOf(customer);
}
