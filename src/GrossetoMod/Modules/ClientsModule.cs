using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;
using S1API.Entities;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The clients of the town. Samples, introductions and appointments in town are the game's own; this module lets them
/// ask only so much, and sends those who are friends to the player's door.
/// The host decides everything. Any player can answer the messages and deal at the door: the other
/// players' PCs show what the host says and ask it before goods and money change hands.
/// </summary>
internal sealed class ClientsModule : IGameModule, IVisitOutput
{
    /// <summary>A client present in the current save.</summary>
    private sealed record Guest(string Id, ClientNpc Npc, HomeVisitor Visitor)
    {
        public float ReadyAt { get; init; }
        public float ConsciousAt { get; set; }
    }

    private const float TickSeconds = 0.5f;

    /// <summary>Just after loading the game reports the clients at the origin and unconscious for a moment.</summary>
    private const float SettleSeconds = 3f;

    /// <summary>S1API needs a moment to create the clients.</summary>
    private const float MissingSeconds = 20f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly List<ClientProfile> _profiles;
    private readonly DoorSaleScreen _sale;
    private readonly System.Random _random = new();
    private readonly Queue<(string client, string label)> _replies = new();
    private readonly Dictionary<string, Guest> _guests = new();
    private readonly HashSet<string> _reportedMissing = new();
    private readonly HashSet<string> _notDressable = new();
    private readonly Session _session;
    private readonly PhoneBook _phone;
    private readonly Queue<(ulong sender, MessageType type, byte[] payload)> _mail = new();
    private readonly Dictionary<ulong, byte[]?> _watchers = new();
    private VisitDesk? _desk;
    private SaleDesk? _sales;
    private GuestDoors? _guestDoors;
    private AudioClip? _knock;
    private string _buyer = "";
    private int _token;
    private int _debugClient;
    private float _nextTick;
    private float _startedAt;
    private float _nextDressing;
    private bool _settled;
    /// <summary>Clients with an appointment asked for and not answered yet.</summary>
    private readonly HashSet<string> _asking = new();

    public ClientsModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, PhoneBook phone)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _session = session;
        _phone = phone;
        // Handled in OnUpdate, where an error stops this module and not the whole channel.
        _session.Received += (sender, type, payload) => { if (_desk != null || _guestDoors != null) _mail.Enqueue((sender, type, payload)); };
        _profiles = ClientBook.Profiles.ToList();
        foreach (var profile in _profiles) profile.PatienceMinutes = Math.Max(1, (int)(profile.PatienceMinutes * config.ClientsWait));
        _debugClient = _profiles.FindIndex(p => p.Id == "fedem");
        _sale = new DoorSaleScreen(log, texts);
        // Handled in OnUpdate: the game is still busy with the conversation when a button is pressed.
        ClientNpc.ReplyChosen += (client, label) => { if (_desk != null && !label.StartsWith(MuralOrders.Prefix)) _replies.Enqueue((client, label)); };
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
        if (_desk != null || _guestDoors != null || Time.unscaledTime < _nextTick) return;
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

    /// <summary>Set by the police module: takes some requests over. See <see cref="VisitDesk.Divert"/>.</summary>
    public Func<Visit, int, bool>? Divert { get; set; }

    /// <summary>Clients who are not clients any more.</summary>
    public Func<string, bool> Retired { get; set; } = _ => false;

    /// <summary>Goods sold at the player's door: client, units. Host only.</summary>
    public event Action<string, int>? UnitsSold;

    /// <summary>Where a client is expected or being served. Host only.</summary>
    public string? PlaceOf(string client) => _desk?.VisitOf(client)?.PlaceCode;

    /// <summary>What the host says, on the other PCs.</summary>
    public DoorState? Told { get; private set; }

    public bool IsVisiting(string id) => (_desk?.VisitOf(id)) != null || Told?.At(id) != null;

    /// <summary>A client who has something else to do: no orders and no visits meanwhile. Host only.</summary>
    public string? Elsewhere { get; set; }

    /// <summary>Clients who do not feel like buying today.</summary>
    public Func<string, bool> KeptAway { get; set; } = _ => false;

    /// <summary>Clients who wait for the answer to something else: another message would take the buttons away.</summary>
    public Func<string, bool> IsAsked { get; set; } = _ => false;

    /// <summary>Friends with nothing open with the players: they can write about something else. Not those who have not said who they are yet. Host only.</summary>
    public IEnumerable<string> FreeToWrite() => _desk == null || !_settled ? Enumerable.Empty<string>()
        : _guests.Values.Where(g => g.Npc.Relationship.IsUnlocked && ClientsSave.State.Saved.Contains(g.Id) && !g.Npc.HasAppointment && g.Id != Elsewhere && _desk.VisitOf(g.Id) == null).Select(g => g.Id);

    /// <summary>Clients in the streets with nothing agreed with the players. Host only.</summary>
    public IEnumerable<ClientNpc> Idle() => _desk == null ? Enumerable.Empty<ClientNpc>() : _guests.Where(g => _desk.VisitOf(g.Key) == null).Select(g => g.Value.Npc)
        .Where(n => n.IsReady && n.IsConscious && n.IsVisible && !n.ToS1().isInBuilding && !n.HasAppointment && !n.Dialogue.IsDialogueInProgress);

    /// <summary>A client knocks, at this position.</summary>
    public event Action<Vector3>? SomeoneArrived;

    /// <summary>A visit agreed through the unknown number.</summary>
    public bool Book(Visit visit, Place place) => _desk?.Book(visit, place) ?? false;

    /// <summary>Debug: what the chosen client would ask for.</summary>
    public Visit? DebugDraft() => _desk?.DraftNow(_profiles[_debugClient].Id, Look());

    public void OnStart()
    {
        if (GameApi.Role == SessionRole.Client)
        {
            _guestDoors = new GuestDoors(_profiles.Select(p => p.Id).ToList(),
                () => _session.Send(_session.HostId, MessageType.AskDoors, Array.Empty<byte>()), NewPrompt, Knock);
            foreach (var profile in _profiles)
                if (!Retired(profile.Id) && ClientNpc.Find(profile.Id) is { IsReady: true } npc && !npc.ToS1().isInBuilding) npc.ShowLocally(true);
            _log.Msg("Module Clients: started, the host decides the visits");
            return;
        }
        _startedAt = Time.unscaledTime;
        _desk = new VisitDesk(_profiles, ClientsSave.State, this, _config.ClientsMaxActive, _config.ClientsMessagesPerDay, _config.ClientsVisitsPerDay, _random.Next)
        {
            Taste = _config.HashTaste,
            UnitsSold = (client, units) => UnitsSold?.Invoke(client, units),
            OpenAppointments = () => _guests.Values.Count(g => g.Npc.HasAppointment) + (StingSave.State.Contact == null ? 0 : 1),
        };
        _sales = new SaleDesk(_desk);
        _desk.Divert = (visit, minute) => Divert?.Invoke(visit, minute) ?? false;
        _desk.Busy = id => _sales.IsHeld(id, Time.unscaledTimeAsDouble);
        ClientNpc.MayAsk = MayAsk;
        ClientNpc.Taste = _config.HashTaste;
        var visits = ClientsSave.State.Visits.Select(v => $"{v.ClientId} {v.Stage}, {v.Quantity} x {v.ProductId}").ToList();
        _log.Msg($"Module Clients: started. Visits: {(visits.Count == 0 ? "none" : string.Join("; ", visits))}");
    }

    public void OnUpdate()
    {
        while (_mail.TryDequeue(out var mail)) Read(mail.sender, mail.type, mail.payload);
        if (_guestDoors != null)
        {
            _sale.Update(_guestDoors.At(_buyer) is { } still && still.Token == _token);
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + TickSeconds;
            _guestDoors.Update();
            return;
        }
        if (_desk == null) return;
        while (_replies.TryDequeue(out var reply))
        {
            _log.Msg($"Reply to {reply.client}: {reply.label}");
            _desk.Choose(reply.client, reply.label, Look());
        }
        _sale.Update(_guests.TryGetValue(_buyer, out var buyer) && buyer.Visitor.AtDoor
            && DoorOf(_buyer) is { } open && open.Token == _token);
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;

        foreach (var profile in _profiles) Meet(profile.Id);
        // The desk may cancel visits for lack of time: not before everybody has settled in.
        if (_guests.Count == 0 || _guests.Values.Any(g => Time.unscaledTime < g.ReadyAt)) return;
        if (!_settled) Settle();
        CountAppointments();
        TellRelations();
        var now = Look();
        _desk.Tick(now, Willing);
        foreach (var guest in _guests.Values) Follow(guest, now.Minute);
        TellWatchers();
    }

    private void Read(ulong sender, MessageType type, byte[] payload)
    {
        if (_desk != null)
        {
            if (type == MessageType.AskDoors) _watchers[sender] = null;
            else if (type == MessageType.Deal && DealMessage.TryDecode(payload, out var asked))
            {
                var answer = _sales!.Handle(sender, asked, Time.unscaledTimeAsDouble);
                _log.Msg($"Player {SteamChannel.NameOf(sender)}: {asked.Step} {asked.ClientId}{(answer == null ? "" : $", {answer}")}");
                if (answer != null)
                    _session.Send(sender, MessageType.Deal, new DealMessage { Step = answer.Value, ClientId = asked.ClientId, Token = asked.Token }.Encode());
            }
        }
        else if (_guestDoors != null && sender == _session.HostId)
        {
            if (type == MessageType.Doors && DoorState.TryDecode(payload, out var state))
            {
                Told = state;
                _guestDoors.Receive(state);
                _phone.Receive(state);
            }
            else if (type == MessageType.Deal && DealMessage.TryDecode(payload, out var answer)) Answered(answer);
        }
    }

    /// <summary>The whole state to who has just asked, and to everybody else when it changes.</summary>
    private void TellWatchers()
    {
        if (_watchers.Count == 0) return;
        var state = new DoorState { Saved = ClientsSave.State.Saved, Lines = StingSave.State.Lines.Select(l => l.Digits).ToList(), PartnerSold = PartnerSave.State.Sold, PartnerOffered = PartnerSave.State.Offered };
        foreach (var guest in _guests.Values)
            if (guest.Visitor.AtDoor && DoorOf(guest.Id) is { } door) state.Doors.Add(door);
        var data = state.Encode();
        foreach (var (player, last) in _watchers.ToList())
        {
            if (!_session.IsReady(player)) _watchers.Remove(player);
            else if (last == null || !last.AsSpan().SequenceEqual(data))
            {
                _session.Send(player, MessageType.Doors, data);
                _watchers[player] = data;
            }
        }
    }

    public void OnStop()
    {
        _sale.Close();
        // The module may be switched off while the save stays open.
        if (_desk != null && GameApi.InGame)
            foreach (var guest in _guests.Values)
                if (guest.Visitor.Usable) guest.Visitor.SendHome();
        _guestDoors?.Stop();
        _guestDoors = null;
        Told = null;
        _sales = null;
        _mail.Clear();
        _watchers.Clear();
        _guests.Clear();
        _reportedMissing.Clear();
        _asking.Clear();
        _settled = false;
        ClientNpc.MayAsk = null;
        ClientNpc.Taste = HashTaste.None;
        _desk = null;
        _replies.Clear();
        _log.Msg("Module Clients: stopped");
    }

    public void DebugNextClient()
    {
        _debugClient = (_debugClient + 1) % _profiles.Count;
        GameApi.Notify(_texts.Get("clients.chosen", NameOf(_profiles[_debugClient].Id)));
    }

    /// <summary>First press: a request. Once accepted: the client leaves at once. While waiting: the goods asked for.</summary>
    public void DebugRequest()
    {
        var id = _profiles[_debugClient].Id;
        if (_guestDoors != null)
        {
            var given = _guestDoors.At(id) is { } door && ProductStock.TryGive(door.ProductId, door.Quantity, door.MinQuality);
            GameApi.Notify(_texts.Get(given ? "clients.goods" : "clients.cannot", NameOf(id)));
        }
        if (_desk == null) return;
        var now = Look();
        var waiting = _desk.VisitOf(id) is { Stage: VisitStage.Waiting } visit ? visit : null;
        var result = waiting != null && ProductStock.TryGive(waiting.ProductId, waiting.Quantity, waiting.MinQuality) ? "clients.goods"
            : _desk.Hurry(id, now.Minute) ? "clients.hurried" : _desk.Force(id, now) ? "clients.forced" : "clients.cannot";
        _log.Msg($"Debug client key: {id}, {result}, {now.Products.Count} products, {now.Places.Count} properties");
        GameApi.Notify(_texts.Get(result, NameOf(id)));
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

    /// <summary>An appointment in town, as the game would ask for it.</summary>
    public void DebugAppointment()
    {
        if (_desk == null || ClientNpc.Find(_profiles[_debugClient].Id) is not { IsReady: true } npc) return;
        var asked = npc.Relationship.IsUnlocked && !npc.HasAppointment && _desk.VisitOf(npc.Look.ClientId) == null && npc.Customer.ForceDealOffer();
        GameApi.Notify(_texts.Get(asked ? "clients.forced" : "clients.cannot", npc.Look.Name));
    }

    /// <summary>For the game's own requests. A dealer's customers do not write to the player, so they do not count.</summary>
    private bool MayAsk(string id)
    {
        if (_desk == null || !_settled || id == Elsewhere || !_guests.TryGetValue(id, out var guest) || _desk.VisitOf(id) != null || KeptAway(id) || IsAsked(id)) return false;
        return guest.Npc.AsCustomer is { } customer && (customer.AssignedDealer != null || !_desk.Full);
    }

    /// <summary>The relation of a client who would come to the player's door, from 0 to 1. Null for the others.</summary>
    private double? Willing(string id)
    {
        if (id == Elsewhere || !_guests.TryGetValue(id, out var guest) || !guest.Npc.Relationship.IsUnlocked || KeptAway(id) || IsAsked(id)) return null;
        return HomeVisits.Comes(ClientsSave.State, id) && !guest.Npc.HasAppointment && guest.Npc.AsCustomer?.AssignedDealer == null ? guest.Npc.Relationship.Normalized : null;
    }

    /// <summary>A message without an answer from a customer at least this friendly. Host only.</summary>
    /// <returns>False if this is not the moment: ask again.</returns>
    public bool TellWhenFree(string clientId, float relation, string textKey)
    {
        if (_desk == null || !_guests.TryGetValue(clientId, out var guest) || !guest.Npc.Relationship.IsUnlocked || guest.Npc.Relationship.Delta < relation
            || guest.Npc.HasAppointment || _desk.VisitOf(clientId) != null || IsAsked(clientId)) return false;
        ((IVisitOutput)this).Say(clientId, textKey, Array.Empty<object>(), Array.Empty<Choice>());
        return true;
    }

    /// <summary>Clients write when they start or stop coming home, and when they say who they are. Not while they wait for an answer: these messages have no buttons.</summary>
    private void TellRelations()
    {
        foreach (var guest in _guests.Values)
        {
            if (!guest.Npc.Relationship.IsUnlocked || guest.Npc.HasAppointment || _desk!.VisitOf(guest.Id) != null || IsAsked(guest.Id)) continue;
            foreach (var news in _config.HomeVisits.Follow(ClientsSave.State, guest.Id, guest.Npc.Relationship.Delta))
            {
                if (news == RelationNews.Introduce) _phone.Refresh();
                ((IVisitOutput)this).Say(guest.Id, news.ToString().ToLowerInvariant(), Array.Empty<object>(), Array.Empty<Choice>());
            }
        }
    }

    /// <summary>Once for each save, when all the clients are there.</summary>
    private void Settle()
    {
        _settled = true;
        var customers = _guests.Values.Where(g => g.Npc.Relationship.IsUnlocked).ToList();
        if (HomeVisits.Migrate(ClientsSave.State, customers.Select(g => g.Id)))
        {
            foreach (var guest in customers)
            {
                var (now, carried) = (guest.Npc.Relationship.Delta, _config.HomeVisits.Carried(guest.Npc.Relationship.Delta));
                if (carried > now) guest.Npc.Relationship.Add(carried - now);
            }
            _log.Msg($"Save of the first version: {string.Join(", ", ClientsSave.State.HomeVisits)} keep coming home");
        }
        foreach (var guest in _guests.Values)
        {
            // Those nobody introduces: the game only takes samples from people it has heard of.
            if (ClientBook.Of(guest.Id).IntroducedBy.Length == 0 && guest.Npc.AsCustomer is { HasBeenRecommended: false } customer) customer.SetHasBeenRecommended();
            if (guest.Npc.HasAppointment) _asking.Add(guest.Id);
        }
    }

    /// <summary>The game's requests use up the day's messages like ours.</summary>
    private void CountAppointments()
    {
        foreach (var guest in _guests.Values)
        {
            if (!guest.Npc.HasAppointment) _asking.Remove(guest.Id);
            else if (_asking.Add(guest.Id)) _desk!.AppointmentOffered();
        }
    }

    void IVisitOutput.Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices)
    {
        var npc = ClientNpc.Find(clientId);
        if (npc == null) return;
        var replies = choices
            .Select(c => npc.Reply(c.Label, c.TextKey.Length > 0 ? _texts.Get(c.TextKey) : c.Text))
            .ToArray();
        npc.SendTextMessage(_texts.Get($"{clientId}.{textKey}", args), replies.Length > 0 ? replies : null);
        _log.Msg($"{clientId}: {textKey} [{string.Join(", ", args)}]");
    }

    void IVisitOutput.ClearChoices(string clientId) => ClientNpc.Find(clientId)?.ToS1().MSGConversation?.ClearResponses(true);

    void IVisitOutput.AddRelation(string clientId, double change) => ClientNpc.Find(clientId)?.Relationship.Add((float)change);

    private void Meet(string id)
    {
        if (Retired(id))
        {
            _guests.Remove(id);
            return;
        }
        if (_guests.TryGetValue(id, out var known) && known.Visitor.Usable) return;
        _guests.Remove(id);
        var npc = ClientNpc.Find(id);
        if (npc is not { IsReady: true })
        {
            if (Time.unscaledTime - _startedAt > MissingSeconds && _reportedMissing.Add(id)) _log.Warning($"{id} is missing from this save");
            return;
        }
        var visitor = new HomeVisitor(npc, NewPrompt(npc), () => SpotsTaken(id), _log);
        var ready = Time.unscaledTime + SettleSeconds;
        _guests[id] = new Guest(id, npc, visitor) { ReadyAt = ready, ConsciousAt = ready };
        var (moved, lost) = npc.CheckRound();
        // It may have been hidden while the module was off.
        if (!npc.IsVisible && !npc.ToS1().isInBuilding) npc.ReturnToTown();
        _log.Msg($"{id} found, relation {npc.Relationship.Delta:0.0}, {(npc.Relationship.IsUnlocked ? "customer" : "not a customer yet")}, at {npc.Position}, round: {moved} places moved, {lost} without ground");
    }

    private void Follow(Guest guest, int minute)
    {
        var visit = _desk!.VisitOf(guest.Id);
        if (!guest.Visitor.Hurt) guest.ConsciousAt = Time.unscaledTime;
        else
        {
            if (Time.unscaledTime - guest.ConsciousAt >= SettleSeconds && visit is { Stage: VisitStage.Waiting or VisitStage.Scheduled })
                _desk.Cancel(guest.Id);
            return;
        }
        if (!guest.Visitor.Update(visit, minute) || visit is not { Stage: VisitStage.Scheduled }) return;
        Knock(guest.Npc.Position);
        _desk.Arrived(guest.Id, minute);
    }

    private List<Vector3> SpotsTaken(string exceptFor) =>
        _guests.Values.Where(g => g.Id != exceptFor && g.Visitor.Spot != null).Select(g => g.Visitor.Spot!.Value).ToList();

    private void OpenSale(string id)
    {
        if (_sale.IsOpen || DoorOf(id) is not { } door) return;
        _buyer = id;
        _token = door.Token;
        void Tell(DealStep step, int quality = 0) => Deal(new DealMessage { Step = step, ClientId = id, Token = door.Token, Quality = quality });
        _sale.Open(NameOf(id), door, () => Tell(DealStep.Ask), quality => Tell(DealStep.Done, quality),
            () => Tell(DealStep.GivenUp), () => Tell(DealStep.SendAway));
    }

    private DoorVisit? DoorOf(string id) => _guestDoors != null ? _guestDoors.At(id)
        : _desk?.VisitOf(id) is { Stage: VisitStage.Waiting } visit ? DoorVisit.From(visit) : null;

    /// <summary>To the host, which on the host's own PC is right here.</summary>
    private void Deal(DealMessage message)
    {
        if (_guestDoors != null) _session.Send(_session.HostId, MessageType.Deal, message.Encode());
        else if (_sales?.Handle(SaleDesk.Host, message, Time.unscaledTimeAsDouble) is { } step)
            Answered(new DealMessage { Step = step, ClientId = message.ClientId, Token = message.Token });
    }

    private void Answered(DealMessage answer)
    {
        var expected = answer.ClientId == _buyer && answer.Token == _token && _sale.Answer(answer.Step == DealStep.Granted);
        // The window was closed in the meantime: free the client for the others.
        if (!expected && answer.Step == DealStep.Granted)
            Deal(new DealMessage { Step = DealStep.GivenUp, ClientId = answer.ClientId, Token = answer.Token });
    }

    private DoorPrompt NewPrompt(ClientNpc npc)
    {
        var id = npc.Look.ClientId;
        return new DoorPrompt(npc, _texts.Get("sale.use", npc.Look.Name), () => OpenSale(id));
    }

    internal static string NameOf(string id) => ClientNpc.Find(id)?.Look.Name ?? id;

    internal static Surroundings Look() => new(GameApi.Minute, GameApi.ProductsOnSale(),
        GameApi.OwnedPlaces().Select(p => new Place(p.PropertyCode, p.PropertyName)).ToList());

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
