using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Quests;
using MelonLoader;
using S1API.Entities;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The clients of the town. Samples, introductions, offers, bargaining and sales are the game's own; this module lets them
/// ask only so much, and has those who are friends come to the player's door, see <see cref="HomeDeals"/>.
/// The host decides who comes where. The rest is the game's, for every player.
/// </summary>
internal sealed class ClientsModule : IGameModule
{
    /// <summary>A client present in the current save.</summary>
    private sealed record Guest(string Id, ClientNpc Npc)
    {
        public float ReadyAt { get; init; }
        /// <summary>Since when away from the town without a reason.</summary>
        public float? AwaySince { get; set; }
    }

    private const float TickSeconds = 0.5f;

    /// <summary>Just after loading the game reports the clients at the origin and unconscious for a moment.</summary>
    private const float SettleSeconds = 3f;

    /// <summary>S1API needs a moment to create the clients.</summary>
    private const float MissingSeconds = 20f;

    /// <summary>After a visit in Hyland Point: no road leads back.</summary>
    private const float AwaySeconds = 40f;
    private const float AskSeconds = 5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly IReadOnlyList<ClientProfile> _profiles = ClientBook.Profiles;
    private readonly System.Random _random = new();
    private readonly Dictionary<string, Guest> _guests = new();
    private readonly HashSet<string> _reportedMissing = new();
    private readonly HashSet<string> _notDressable = new();
    private readonly Session _session;
    private readonly PhoneBook _phone;
    private readonly Queue<(ulong sender, MessageType type, byte[] payload)> _mail = new();
    private readonly Dictionary<ulong, byte[]?> _watchers = new();
    /// <summary>Clients on their way to a door that is ready for them.</summary>
    private readonly HashSet<string> _expected = new();
    /// <summary>Clients whose knock has been heard.</summary>
    private readonly HashSet<string> _arrived = new();
    /// <summary>Clients with an appointment asked for and not answered yet.</summary>
    private readonly HashSet<string> _asking = new();
    private ClientDesk? _desk;
    private AudioClip? _knock;
    private int _debugClient;
    private float _nextTick, _nextAsk, _startedAt, _nextDressing;
    private bool _guest, _settled, _drafting;
    /// <summary>Debug: comes home whatever the rules say.</summary>
    private string? _forced;

    public ClientsModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, PhoneBook phone)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _session = session;
        _phone = phone;
        // Handled in OnUpdate, where an error stops this module and not the whole channel.
        _session.Received += (sender, type, payload) => { if (_desk != null || _guest) _mail.Enqueue((sender, type, payload)); };
        _debugClient = Math.Max(0, _profiles.ToList().FindIndex(p => p.Id == "fedem"));
    }

    /// <summary>On every PC and with the module on or off: the clients exist either way.</summary>
    public void Dress()
    {
        if (Time.unscaledTime < _nextDressing) return;
        _nextDressing = Time.unscaledTime + 1f;
        foreach (var profile in _profiles)
        {
            if (_notDressable.Contains(profile.Id)) continue;
            try
            {
                ClientNpc.Find(profile.Id)?.EnsureDressed();
            }
            catch (Exception e)
            {
                _notDressable.Add(profile.Id);
                _log.Error($"{profile.Id} could not be dressed: {e}");
            }
        }
    }

    /// <summary>S1API creates the clients even when this module is off: keep them still and out of sight.</summary>
    public void KeepHiddenWhileOff()
    {
        if (_desk != null || _guest || Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        foreach (var profile in _profiles)
        {
            var npc = ClientNpc.Find(profile.Id);
            if (npc is not { IsReady: true, IsVisible: true }) continue;
            if (GameApi.Role == SessionRole.Client) npc.ShowLocally(false);
            else npc.Retire();
        }
    }

    public ModuleId Id => ModuleId.Clients;

    /// <summary>Set by the police module: takes some requests to come home over. True: the client stays silent.</summary>
    public Func<Order, int, bool>? Divert { get; set; }

    /// <summary>Clients who are not clients any more.</summary>
    public Func<string, bool> Retired { get; set; } = _ => false;

    /// <summary>What the host says, on the other PCs.</summary>
    public PhoneState? Told { get; private set; }

    /// <summary>A client who has something else to do: no orders meanwhile. Host only.</summary>
    public string? Elsewhere { get; set; }

    /// <summary>Clients who do not feel like buying today.</summary>
    public Func<string, bool> KeptAway { get; set; } = _ => false;

    /// <summary>Clients who wait for the answer to something else: another message would take the buttons away.</summary>
    public Func<string, bool> IsAsked { get; set; } = _ => false;

    /// <summary>Friends with nothing open with the players: they can write about something else. Not those who have not said who they are yet. Host only.</summary>
    public IEnumerable<string> FreeToWrite() => _desk == null || !_settled ? Enumerable.Empty<string>()
        : _guests.Values.Where(g => g.Npc.Relationship.IsUnlocked && ClientsSave.State.Saved.Contains(g.Id) && !g.Npc.HasAppointment && g.Id != Elsewhere).Select(g => g.Id);

    /// <summary>Clients in the streets with nothing agreed with the players. Host only.</summary>
    public IEnumerable<ClientNpc> Idle() => _desk == null ? Enumerable.Empty<ClientNpc>() : _guests.Values.Select(g => g.Npc)
        .Where(n => n.IsReady && n.IsConscious && n.IsVisible && !n.ToS1().isInBuilding && !n.HasAppointment && !n.Dialogue.IsDialogueInProgress);

    /// <summary>A client knocks, at this position. On every PC.</summary>
    public event Action<Vector3>? SomeoneArrived;

    public void OnStart()
    {
        _startedAt = Time.unscaledTime;
        HomeDeals.Texts = _texts;
        if (GameApi.Role == SessionRole.Client)
        {
            _guest = true;
            foreach (var profile in _profiles)
                if (!Retired(profile.Id) && ClientNpc.Find(profile.Id) is { IsReady: true } npc && !npc.ToS1().isInBuilding) npc.ShowLocally(true);
            _log.Msg("Module Clients: started, the host decides who comes home");
            return;
        }
        _desk = new ClientDesk(ClientsSave.State, _config.ClientsMaxActive, _config.ClientsMessagesPerDay, _config.ClientsVisitsPerDay, _random.Next);
        HomeDeals.Arrange = Arrange;
        ClientNpc.MayAsk = MayAsk;
        ClientNpc.Taste = _config.HashTaste;
        ClientNpc.PillTaste = _config.PillTaste;
        foreach (var profile in _profiles)
            foreach (var drug in new[] { Il2CppScheduleOne.Product.EDrugType.MDMA, Il2CppScheduleOne.Product.EDrugType.Heroin })
                if (profile.Drugs.Contains(drug.ToString())) ClientNpc.Find(profile.Id)?.LearnToLike(drug, profile.Affinity(drug.ToString()));
        _log.Msg("Module Clients: started");
    }

    public void OnUpdate()
    {
        while (_mail.TryDequeue(out var mail)) Read(mail.sender, mail.type, mail.payload);
        if (_desk == null && !_guest || Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        foreach (var profile in _profiles) Meet(profile.Id);
        if (_guest && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskSeconds;
            _session.Send(_session.HostId, MessageType.AskPhone, Array.Empty<byte>());
        }
        if (_guests.Count == 0 || _guests.Values.Any(g => Time.unscaledTime < g.ReadyAt)) return;
        foreach (var guest in _guests.Values) Welcome(guest);
        if (_desk == null) return;
        if (!_settled) Settle();
        CountAppointments();
        TellRelations();
        TellWatchers();
    }

    private void Read(ulong sender, MessageType type, byte[] payload)
    {
        if (_desk != null)
        {
            if (type == MessageType.AskPhone) _watchers[sender] = null;
        }
        else if (sender == _session.HostId && type == MessageType.Phone && PhoneState.TryDecode(payload, out var state))
        {
            Told = state;
            _phone.Receive(state);
        }
    }

    /// <summary>The whole state to who has just asked, and to everybody else when it changes.</summary>
    private void TellWatchers()
    {
        if (_watchers.Count == 0) return;
        var data = new PhoneState
        {
            Saved = ClientsSave.State.Saved, Lines = StingSave.State.Lines.Select(l => l.Digits).ToList(),
            PartnerSold = PartnerSave.State.Sold, PartnerOffered = PartnerSave.State.Offered,
        }.Encode();
        foreach (var (player, last) in _watchers.ToList())
        {
            if (!_session.IsReady(player)) _watchers.Remove(player);
            else if (last == null || !last.AsSpan().SequenceEqual(data))
            {
                _session.Send(player, MessageType.Phone, data);
                _watchers[player] = data;
            }
        }
    }

    public void OnStop()
    {
        HomeDeals.Arrange = null;
        HomeDeals.Texts = null;
        ClientNpc.MayAsk = null;
        ClientNpc.Taste = HashTaste.None;
        ClientNpc.PillTaste = PillTaste.None;
        Told = null;
        _mail.Clear();
        _watchers.Clear();
        _guests.Clear();
        _reportedMissing.Clear();
        _asking.Clear();
        _arrived.Clear();
        _expected.Clear();
        _guest = _settled = false;
        _desk = null;
        _log.Msg("Module Clients: stopped");
    }

    public void DebugNextClient()
    {
        _debugClient = (_debugClient + 1) % _profiles.Count;
        GameApi.Notify(_texts.Get("clients.chosen", NameOf(_profiles[_debugClient].Id)));
    }

    /// <summary>First press: an offer to come home. Once accepted: the goods asked for.</summary>
    public void DebugRequest()
    {
        if (ClientNpc.Find(_profiles[_debugClient].Id) is not { IsReady: true } npc) return;
        if (npc.AsCustomer?.CurrentContract is { } contract && contract != null)
        {
            var wanted = contract.ProductList.entries[0];
            GameApi.Notify(_texts.Get(PackedGoods.TryGive(wanted.ProductID, wanted.Quantity, (int)wanted.Quality) ? "clients.goods" : "clients.cannot", npc.Look.Name));
            return;
        }
        if (_desk == null) return;
        GameApi.Notify(_texts.Get(DebugAsk(npc.Look.ClientId, true) ? "clients.forced" : "clients.cannot", npc.Look.Name));
    }

    /// <summary>An appointment, as the game would ask for it.</summary>
    public void DebugAppointment()
    {
        if (_desk == null || ClientNpc.Find(_profiles[_debugClient].Id) is not { IsReady: true } npc) return;
        GameApi.Notify(_texts.Get(DebugAsk(npc.Look.ClientId, false) ? "clients.forced" : "clients.cannot", npc.Look.Name));
    }

    /// <param name="home">Whether at the player's door for sure, or wherever the rules say.</param>
    public bool DebugAsk(string id, bool home)
    {
        if (ClientNpc.Find(id) is not { IsReady: true } npc || !npc.Relationship.IsUnlocked || npc.HasAppointment || home && FreePlaces().Count == 0) return false;
        _forced = home ? id : null;
        try
        {
            return npc.Customer.ForceDealOffer();
        }
        finally
        {
            _forced = null;
        }
    }

    public void DebugUnlock()
    {
        if (_desk == null || ClientNpc.Find(_profiles[_debugClient].Id) is not { IsReady: true } npc) return;
        npc.Relationship.Unlock();
        GameApi.Notify(_texts.Get("clients.unlocked", npc.Look.Name));
    }

    public void DebugRelation(float change)
    {
        if (_desk == null || ClientNpc.Find(_profiles[_debugClient].Id) is not { IsReady: true } npc) return;
        npc.Relationship.Add(change);
        GameApi.Notify(_texts.Get("clients.relation", npc.Look.Name, npc.Relationship.Delta.ToString("0.0")));
    }

    /// <summary>Debug: what the chosen client would ask for.</summary>
    public Order? DebugDraft()
    {
        var id = _profiles[_debugClient].Id;
        if (_desk == null || ClientNpc.Find(id)?.AsCustomer is not { } customer) return null;
        _drafting = true;
        try
        {
            return customer.TryGenerateContract(null) is { } offer ? OrderFrom(id, offer) : null;
        }
        finally
        {
            _drafting = false;
        }
    }

    /// <summary>For the game's own requests. A dealer's customers do not write to the player, so they do not count.</summary>
    private bool MayAsk(string id)
    {
        if (_desk == null || !_settled || id == Elsewhere || !_guests.TryGetValue(id, out var guest) || KeptAway(id) || IsAsked(id)) return false;
        if (guest.Npc.AsCustomer is not { } customer) return false;
        if (customer.AssignedDealer != null) return true;
        var friends = _guests.Values.Count(g => g.Npc.Relationship.IsUnlocked && g.Npc.AsCustomer?.AssignedDealer == null);
        return customer.TimeSinceLastDealOffered >= _desk.Rest(friends) && !_desk.Full(GameApi.Minute, Open());
    }

    /// <summary>Requests and appointments with the players, unknown numbers included.</summary>
    private int Open() => _guests.Values.Count(g => g.Npc.HasAppointment) + (StingSave.State.Contact == null ? 0 : 1);

    /// <summary>The game has made an offer for the player: this says where.</summary>
    private bool Arrange(string id, ContractInfo offer)
    {
        if (_desk == null || _drafting || !_guests.TryGetValue(id, out var guest)) return true;
        var minute = GameApi.Minute;
        var free = FreePlaces();
        if ((_forced == id ? free.FirstOrDefault() : _desk.Home(ClientBook.Of(id), minute, free)) is not { } place) return true;
        if (_forced != id && Divert?.Invoke(OrderFrom(id, offer), minute) == true)
        {
            // The game must believe that the client has written, or it would try again in a minute.
            guest.Npc.AsCustomer!.TimeSinceLastDealOffered = 0;
            _desk.Asked(minute);
            return false;
        }
        HomeDoors.Move(offer, place.Code);
        _log.Msg($"{id} would come to {place.Code}");
        return true;
    }

    /// <summary>As in the rest of the game people stay in their own part of the world: Hyland Point only as long as there is nothing in town.</summary>
    private List<Place> FreePlaces()
    {
        var places = Look().Places;
        if (places.Any(p => EstateProperty.IsOurs(p.Code))) places = places.Where(p => EstateProperty.IsOurs(p.Code)).ToList();
        var offered = _guests.Values.Select(g => HomeDoors.CodeOf(g.Npc.AsCustomer?.OfferedContractInfo?.DeliveryLocationGUID)).ToHashSet();
        return places.Where(p => !HomeDoors.Expected(p.Code) && !offered.Contains(p.Code)).ToList();
    }

    private static Order OrderFrom(string id, ContractInfo offer)
    {
        var wanted = offer.Products.entries[0];
        return new Order
        {
            ClientId = id, ProductId = wanted.ProductID, ProductName = ClientNpc.NameOfProduct(wanted.ProductID),
            Quantity = wanted.Quantity, MinQuality = (int)wanted.Quality, Price = (int)offer.Payment,
        };
    }

    /// <summary>An appointment agreed through an unknown number. Host only.</summary>
    public bool Book(Order order, Place place)
    {
        if (!_guests.TryGetValue(order.ClientId, out var guest) || guest.Npc.HasAppointment || guest.Npc.AsCustomer is not { } customer || HomeDoors.Expected(place.Code)) return false;
        var goods = new ProductList();
        goods.entries.Add(new ProductList.Entry(order.ProductId, (EQuality)order.MinQuality, order.Quantity));
        var offer = new ContractInfo(order.Price, goods, HomeDoors.IdOf(place.Code), new QuestWindowConfig { IsEnabled = true }, true, 1, 0, false);
        customer.OfferedContractInfo = offer;
        var time = order.ArrivalMinute % GameClock.Day;
        return customer.ContractAccepted(DealWindowInfo.GetWindow(time / 60 * 100 + time % 60), true, null) != null;
    }

    /// <summary>A message without an answer from a customer at least this friendly. Host only.</summary>
    /// <returns>False if this is not the moment: ask again.</returns>
    public bool TellWhenFree(string clientId, float relation, string textKey)
    {
        if (_desk == null || !_guests.TryGetValue(clientId, out var guest) || !guest.Npc.Relationship.IsUnlocked || guest.Npc.Relationship.Delta < relation
            || guest.Npc.HasAppointment || IsAsked(clientId)) return false;
        Write(guest, textKey);
        return true;
    }

    /// <summary>Clients write when they start or stop coming home, and when they say who they are. Not while they wait for an answer: these messages have no buttons.</summary>
    private void TellRelations()
    {
        foreach (var guest in _guests.Values)
        {
            if (!guest.Npc.Relationship.IsUnlocked || guest.Npc.HasAppointment || IsAsked(guest.Id)) continue;
            foreach (var news in _config.HomeVisits.Follow(ClientsSave.State, guest.Id, guest.Npc.Relationship.Delta))
            {
                if (news == RelationNews.Introduce) _phone.Refresh();
                Write(guest, news.ToString().ToLowerInvariant());
            }
        }
    }

    private void Write(Guest guest, string textKey)
    {
        guest.Npc.SendTextMessage(_texts.Get($"{guest.Id}.{textKey}"));
        _log.Msg($"{guest.Id}: {textKey}");
    }

    /// <summary>Once for each save, when all the clients are there.</summary>
    private void Settle()
    {
        _settled = true;
        var customers = _guests.Values.Where(g => g.Npc.Relationship.IsUnlocked).ToList();
        var version = HomeVisits.Migrate(ClientsSave.State, customers.Select(g => g.Id));
        if (version < 2)
        {
            foreach (var guest in customers)
            {
                var (now, carried) = (guest.Npc.Relationship.Delta, _config.HomeVisits.Carried(guest.Npc.Relationship.Delta));
                if (carried > now) guest.Npc.Relationship.Add(carried - now);
            }
            _log.Msg($"Save of the first version: {string.Join(", ", ClientsSave.State.HomeVisits)} keep coming home");
        }
        if (version < 3)
        {
            // Visits asked for with an older version of the mod: their buttons do nothing any more.
            foreach (var guest in customers.Where(g => g.Npc.AsCustomer?.OfferedContractInfo == null && !IsAsked(g.Id))) guest.Npc.ToS1().MSGConversation?.ClearResponses(true);
            _log.Msg("Visits agreed before version 0.44.0 are off: the clients will write again");
        }
        foreach (var guest in _guests.Values)
        {
            // Those nobody introduces: the game only takes samples from people it has heard of.
            if (ClientBook.Of(guest.Id).IntroducedBy.Length == 0 && guest.Npc.AsCustomer is { HasBeenRecommended: false } customer) customer.SetHasBeenRecommended();
            if (guest.Npc.HasAppointment) _asking.Add(guest.Id);
        }
    }

    private void CountAppointments()
    {
        foreach (var guest in _guests.Values)
        {
            if (!guest.Npc.HasAppointment) _asking.Remove(guest.Id);
            else if (_asking.Add(guest.Id)) _desk!.Asked(GameApi.Minute);
        }
    }

    private void Meet(string id)
    {
        if (Retired(id))
        {
            _guests.Remove(id);
            return;
        }
        if (_guests.TryGetValue(id, out var known) && known.Npc != null && known.Npc.gameObject != null) return;
        _guests.Remove(id);
        var npc = ClientNpc.Find(id);
        if (npc is not { IsReady: true })
        {
            if (Time.unscaledTime - _startedAt > MissingSeconds && _reportedMissing.Add(id)) _log.Warning($"{id} is missing from this save");
            return;
        }
        _guests[id] = new Guest(id, npc) { ReadyAt = Time.unscaledTime + SettleSeconds };
        if (_guest) return;
        var (moved, lost) = npc.CheckRound();
        // It may have been hidden while the module was off.
        if (!npc.IsVisible && !npc.ToS1().isInBuilding) npc.ReturnToTown();
        _log.Msg($"{id} found, relation {npc.Relationship.Delta:0.0}, {(npc.Relationship.IsUnlocked ? "customer" : "not a customer yet")}, at {npc.Position}, round: {moved} places moved, {lost} without ground");
    }

    /// <summary>The game walks the client here and back. Only the exact place at the door and the knock are missing.</summary>
    private void Welcome(Guest guest)
    {
        if (guest.Npc.AsCustomer is not { } customer) return;
        if (HomeDeals.PlaceOf(customer) is { } place)
        {
            guest.AwaySince = null;
            if (_expected.Add(guest.Id)) HomeDoors.Settle(place, guest.Npc);
            if (!customer.IsAtDealLocation() || !_arrived.Add(guest.Id)) return;
            _log.Msg($"{guest.Id}: at the door of {place}");
            Knock(guest.Npc.Position);
            return;
        }
        _arrived.Remove(guest.Id);
        _expected.Remove(guest.Id);
        if (_guest) return;
        if (TownWorld.IsInside(guest.Npc.Position) || !guest.Npc.IsConscious || guest.Npc.HasAppointment) guest.AwaySince = null;
        else if (Time.time - (guest.AwaySince ??= Time.time) > AwaySeconds)
        {
            guest.AwaySince = null;
            guest.Npc.ReturnToTown();
        }
    }

    internal static string NameOf(string id) => ClientNpc.Find(id)?.Look.Name ?? id;

    internal static Surroundings Look() => new(GameApi.Minute, GameApi.OwnedPlaces().Select(p => new Place(p.PropertyCode, p.PropertyName)).ToList());

    private void Knock(Vector3 position)
    {
        SomeoneArrived?.Invoke(position);
        try
        {
            if (_knock == null) _knock = Sfx.Knock();
            AudioSource.PlayClipAtPoint(_knock, position + Vector3.up * 1.2f, GameApi.MasterVolume);
        }
        catch (Exception e)
        {
            _log.Warning($"No knock sound: {e.Message}");
        }
    }
}
