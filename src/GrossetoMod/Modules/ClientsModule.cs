using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;
using S1API.Entities;
using S1API.Messaging;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Clients who write and then come to the player's door. For now Fedem only.
/// In co-op the host runs everything: the others see Fedem, but only the host can deal with him.
/// </summary>
internal sealed class ClientsModule : IGameModule, IVisitOutput
{
    private const string Fedem = "fedem";
    private const float TickSeconds = 0.5f;

    /// <summary>Just after loading the game reports him at the origin and unconscious for a moment.</summary>
    private const float SettleSeconds = 3f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly List<ClientProfile> _profiles;
    private readonly DoorSaleScreen _sale;
    private readonly System.Random _random = new();
    private readonly Queue<string> _replies = new();
    private VisitDesk? _desk;
    private HomeVisitor? _visitor;
    private AudioClip? _knock;
    private float _nextTick;
    private float _readyAt;
    private float _consciousAt;
    private bool _missingReported;
    private bool _dressingFailed;
    private float _nextDressing;

    public ClientsModule(MelonLogger.Instance log, Localizer texts, ModConfig config, string profilesJson)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _profiles = ClientProfile.Parse(profilesJson);
        _sale = new DoorSaleScreen(log, texts);
        // Handled in OnUpdate: the game is still busy with the conversation when a button is pressed.
        FedemNpc.ReplyChosen += label => { if (_desk != null) _replies.Enqueue(label); };
    }

    /// <summary>On every PC and with the module on or off: Fedem exists either way.</summary>
    public void Dress()
    {
        if (_dressingFailed || Time.unscaledTime < _nextDressing) return;
        _nextDressing = Time.unscaledTime + 1f;
        try
        {
            FedemNpc.EnsureDressed();
        }
        catch (Exception e)
        {
            _dressingFailed = true;
            _log.Error($"Fedem could not be dressed: {e}");
        }
    }

    /// <summary>S1API creates and shows Fedem even when this module is off: keep him out of sight.</summary>
    public void KeepHiddenWhileOff()
    {
        if (_desk != null || Time.unscaledTime < _nextTick || GameApi.Role == SessionRole.Client) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        var npc = NPC.Get<FedemNpc>();
        if (npc != null && npc.gameObject != null && npc.IsVisible) npc.ToS1().SetVisible(false, true);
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
        var visit = _desk.VisitOf(Fedem);
        _log.Msg($"Module Clients: started. Fedem: {(visit == null ? "no visit" : $"{visit.Stage}, {visit.Quantity} x {visit.ProductId}")}");
    }

    public void OnUpdate()
    {
        if (_desk == null) return;
        while (_replies.TryDequeue(out var label))
        {
            _log.Msg($"Reply to Fedem: {label}");
            _desk.Choose(Fedem, label, Look());
        }
        _sale.Update(_visitor is { AtDoor: true } && _desk.VisitOf(Fedem) is { Stage: VisitStage.Waiting });
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        if (!FindFedem(out var npc)) return;

        var now = Look();
        _desk.Tick(now, _ => npc.Relationship.Normalized);
        if (!_visitor!.Hurt) _consciousAt = Time.unscaledTime;
        else if (Time.unscaledTime - _consciousAt < SettleSeconds) return;
        else
        {
            if (_desk.VisitOf(Fedem) is { Stage: VisitStage.Waiting or VisitStage.Scheduled }) _desk.Cancel(Fedem);
            return;
        }
        if (!_visitor.Update(_desk.VisitOf(Fedem), now.Minute)) return;
        if (_desk.VisitOf(Fedem) is not { Stage: VisitStage.Scheduled }) return;
        Knock(npc.Position);
        _desk.Arrived(Fedem, now.Minute);
    }

    public void OnStop()
    {
        _sale.Close();
        // The module may be switched off while the save stays open.
        if (_desk != null && _visitor is { Usable: true } && GameApi.InGame) _visitor.Hide();
        _visitor = null;
        _desk = null;
        _replies.Clear();
        _missingReported = false;
        _log.Msg("Module Clients: stopped");
    }

    /// <summary>First press: a request. Once accepted: he leaves at once. While he waits: the goods he asked for.</summary>
    public void DebugRequest()
    {
        if (_desk == null) return;
        var now = Look();
        var waiting = _desk.VisitOf(Fedem) is { Stage: VisitStage.Waiting } visit ? visit : null;
        var result = waiting != null && ProductStock.TryGive(waiting.ProductId, waiting.Quantity, waiting.MinQuality) ? "clients.goods"
            : _desk.Hurry(Fedem, now.Minute) ? "clients.hurried" : _desk.Force(Fedem, now) ? "clients.forced" : "clients.cannot";
        _log.Msg($"Debug client key: {result}, {now.Products.Count} products, {now.Places.Count} properties");
        GameApi.Notify(_texts.Get(result));
    }

    void IVisitOutput.Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices)
    {
        var npc = NPC.Get<FedemNpc>();
        if (npc == null) return;
        var replies = choices
            .Select(c => FedemNpc.Reply(c.Label, c.TextKey.Length > 0 ? _texts.Get(c.TextKey) : c.Text))
            .ToArray();
        npc.SendTextMessage(_texts.Get($"{clientId}.{textKey}", args), replies.Length > 0 ? replies : null);
        _log.Msg($"{clientId}: {textKey} [{string.Join(", ", args)}]");
    }

    void IVisitOutput.ClearChoices(string clientId) => NPC.Get<FedemNpc>()?.ToS1().MSGConversation?.ClearResponses(true);

    void IVisitOutput.AddRelation(string clientId, double change) => NPC.Get<FedemNpc>()?.Relationship.Add((float)change);

    private bool FindFedem(out NPC npc)
    {
        npc = NPC.Get<FedemNpc>()!;
        if (npc == null || npc.gameObject == null)
        {
            if (!_missingReported) _log.Warning("Fedem is not in this save yet");
            _missingReported = true;
            return false;
        }
        if (_visitor is not { Usable: true })
        {
            _visitor = new HomeVisitor(npc, _texts.Get("sale.use", npc.FirstName), OpenSale, _log);
            _log.Msg($"Fedem found, relation {npc.Relationship.Delta:0.0}");
            _readyAt = _consciousAt = Time.unscaledTime + SettleSeconds;
        }
        return Time.unscaledTime >= _readyAt;
    }

    private void OpenSale()
    {
        if (_desk?.VisitOf(Fedem) is not { Stage: VisitStage.Waiting } visit) return;
        _sale.Open("Fedem", visit, quality => _desk?.Sold(Fedem, quality), () => _desk?.SentAway(Fedem));
    }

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
