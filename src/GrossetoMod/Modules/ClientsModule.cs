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
/// Clients who write and then come to the player's door.
/// In co-op the host runs everything: the others see the clients, but only the host can deal with them.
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
    private VisitDesk? _desk;
    private AudioClip? _knock;
    private string _buyer = "";
    private int _debugClient;
    private float _nextTick;
    private float _nextDressing;

    public ClientsModule(MelonLogger.Instance log, Localizer texts, ModConfig config, string profilesJson)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _profiles = ClientProfile.Parse(profilesJson);
        _debugClient = _profiles.FindIndex(p => p.Id == "fedem");
        _sale = new DoorSaleScreen(log, texts);
        // Handled in OnUpdate: the game is still busy with the conversation when a button is pressed.
        ClientNpc.ReplyChosen += (client, label) => { if (_desk != null) _replies.Enqueue((client, label)); };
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

    /// <summary>S1API creates and shows the clients even when this module is off: keep them out of sight.</summary>
    public void KeepHiddenWhileOff()
    {
        if (_desk != null || Time.unscaledTime < _nextTick || GameApi.Role == SessionRole.Client) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        foreach (var profile in _profiles)
        {
            var npc = ClientNpc.Find(profile.Id);
            if (npc != null && npc.IsVisible) npc.ToS1().SetVisible(false, true);
        }
    }

    public ModuleId Id => ModuleId.Clients;

    public void OnStart()
    {
        if (GameApi.Role == SessionRole.Client)
        {
            _log.Msg("Module Clients: the host handles the visits");
            return;
        }
        _desk = new VisitDesk(_profiles, ClientsSave.State, this, _config.ClientsMaxActive, _config.ClientsMessagesPerDay, _random.Next);
        var visits = ClientsSave.State.Visits.Select(v => $"{v.ClientId} {v.Stage}, {v.Quantity} x {v.ProductId}").ToList();
        _log.Msg($"Module Clients: started. Visits: {(visits.Count == 0 ? "none" : string.Join("; ", visits))}");
    }

    public void OnUpdate()
    {
        if (_desk == null) return;
        while (_replies.TryDequeue(out var reply))
        {
            _log.Msg($"Reply to {reply.client}: {reply.label}");
            _desk.Choose(reply.client, reply.label, Look());
        }
        _sale.Update(_guests.TryGetValue(_buyer, out var buyer) && buyer.Visitor.AtDoor
            && _desk.VisitOf(_buyer) is { Stage: VisitStage.Waiting });
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;

        foreach (var profile in _profiles) Meet(profile.Id);
        // The desk may cancel visits for lack of time: not before everybody has settled in.
        if (_guests.Count == 0 || _guests.Values.Any(g => Time.unscaledTime < g.ReadyAt)) return;
        var now = Look();
        _desk.Tick(now, id => _guests.TryGetValue(id, out var guest) ? guest.Npc.Relationship.Normalized : null);
        foreach (var guest in _guests.Values) Follow(guest, now.Minute);
    }

    public void OnStop()
    {
        _sale.Close();
        // The module may be switched off while the save stays open.
        if (_desk != null && GameApi.InGame)
            foreach (var guest in _guests.Values)
                if (guest.Visitor.Usable) guest.Visitor.Hide();
        _guests.Clear();
        _reportedMissing.Clear();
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
        if (_desk == null) return;
        var id = _profiles[_debugClient].Id;
        var now = Look();
        var waiting = _desk.VisitOf(id) is { Stage: VisitStage.Waiting } visit ? visit : null;
        var result = waiting != null && ProductStock.TryGive(waiting.ProductId, waiting.Quantity, waiting.MinQuality) ? "clients.goods"
            : _desk.Hurry(id, now.Minute) ? "clients.hurried" : _desk.Force(id, now) ? "clients.forced" : "clients.cannot";
        _log.Msg($"Debug client key: {id}, {result}, {now.Products.Count} products, {now.Places.Count} properties");
        GameApi.Notify(_texts.Get(result, NameOf(id)));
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
        if (_guests.TryGetValue(id, out var known) && known.Visitor.Usable) return;
        _guests.Remove(id);
        var npc = ClientNpc.Find(id);
        if (npc == null)
        {
            if (_reportedMissing.Add(id)) _log.Warning($"{id} is not in this save yet");
            return;
        }
        var visitor = new HomeVisitor(npc, _texts.Get("sale.use", npc.FirstName), () => OpenSale(id), () => SpotsTaken(id), _log);
        var ready = Time.unscaledTime + SettleSeconds;
        _guests[id] = new Guest(id, npc, visitor) { ReadyAt = ready, ConsciousAt = ready };
        _log.Msg($"{id} found, relation {npc.Relationship.Delta:0.0}");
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
        if (_sale.IsOpen || _desk?.VisitOf(id) is not { Stage: VisitStage.Waiting } visit) return;
        _buyer = id;
        _sale.Open(NameOf(id), visit, quality => _desk?.Sold(id, quality), () => _desk?.SentAway(id));
    }

    private static string NameOf(string id) => ClientNpc.Find(id)?.Look.Name ?? id;

    private static Surroundings Look() => new(GameApi.Minute, GameApi.ProductsOnSale(),
        GameApi.OwnedPlaces().Select(p => new Place(p.PropertyCode, p.PropertyName)).ToList());

    private void Knock(Vector3 position)
    {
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
