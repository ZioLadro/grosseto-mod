using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.UI.Phone.ContactsApp;
using Il2CppScheduleOne.UI.Relations;
using MelonLoader;
using S1API.Entities;
using S1API.Lifecycle;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Dude, client and then dealer. While he is a client this module counts what he buys and lets him offer to work for
/// the player; once hired, his twin takes his place in the streets, in the messages and in the contacts, and is a dealer
/// of the game like the others. The game tells every PC that he is hired; the host moves the characters.
/// </summary>
internal sealed class DealerModule : IGameModule
{
    private const float TickSeconds = 0.5f;

    /// <summary>The time to read his answer before the twin takes his place.</summary>
    private const float HandoverSeconds = 3f;

    /// <summary>S1API gives a dealer back his customers a while after the load: who is still missing then was lost.</summary>
    private const float RestoreSeconds = 8f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly ClientsModule _clients;
    private readonly PhoneBook _phone;
    private PartnerNpc? _dealer;
    private DialogueController.DialogueChoice? _hire;
    private RelationCircle? _circle, _twinCircle;
    private bool _running, _restored, _freed, _dressFailed;
    private float _nextTick, _nextIdle, _readyAt, _hiredAt;

    public DealerModule(MelonLogger.Instance log, Localizer texts, ModConfig config, ClientsModule clients, PhoneBook phone)
    {
        (_log, _texts, _config, _clients, _phone) = (log, texts, config, clients, phone);
        PartnerNpc.Fee = config.Partner.Fee;
        PartnerNpc.Cut = config.PartnerCut;
        clients.Retired = id => id == Partnership.Who && PartnerNpc.Find()?.Hired == true;
        clients.UnitsSold += Count;
        GameLifecycle.OnSaveStart += Keep;
    }

    public ModuleId Id => ModuleId.Dealer;

    private static bool IsHost => GameApi.Role != SessionRole.Client;

    public void OnStart()
    {
        _running = true;
        PartnerPatches.Rules = _config.Partner;
        PartnerPatches.UnitsSold += Count;
        PartnerPatches.Card.Progress = Progress;
        _log.Msg($"Module Dealer: started. {PartnerSave.State.Sold} units sold to Dude{(PartnerSave.State.Hired ? ", hired" : PartnerSave.State.Offered ? ", he has offered" : "")}");
    }

    public void OnStop()
    {
        // The save may stay open: he takes his things with him, and the customers wait.
        if (GameApi.InGame) Keep();
        _running = false;
        PartnerPatches.Rules = null;
        PartnerPatches.UnitsSold -= Count;
        PartnerPatches.Card.Progress = null;
        if (_hire != null) _hire.Enabled = false;
        _log.Msg("Module Dealer: stopped");
    }

    /// <summary>The save has been closed.</summary>
    public void Forget()
    {
        _dealer = null;
        PartnerPatches.Load.Waiting = null;
        _hire = null;
        _circle = _twinCircle = null;
        _restored = _freed = _dressFailed = false;
        _readyAt = _hiredAt = 0f;
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        if (Meet() is not { } client) return;
        FreeCustomers();
        if (_dealer!.Hired)
        {
            if (_hire != null) _hire.Enabled = false;
            Work(client);
            return;
        }
        Hide();
        if (IsHost && PartnerSave.State.Hired && !_restored)
        {
            if (Time.unscaledTime < _readyAt + RestoreSeconds) return;
            _log.Msg("Dealer: the game forgot that he was hired");
            _dealer.Dealer.RecruitDealer();
            return;
        }
        if (IsHost && _config.Partner.WantsToOffer(PartnerSave.State, client.Relationship.Delta)
            && _clients.TellWhenFree(Partnership.Who, 0f, "dealer")) PartnerSave.State.Offered = true;
        if (_hire != null) _hire.Enabled = Offered && client.Relationship.IsUnlocked && !client.HasAppointment && !_clients.IsVisiting(Partnership.Who);
    }

    /// <summary>With the module on or off: S1API creates him either way.</summary>
    public void KeepHiddenWhileOff()
    {
        if (_running || Time.unscaledTime < _nextIdle) return;
        _nextIdle = Time.unscaledTime + TickSeconds;
        if (Meet() is not { } client) return;
        Hide();
        if (_dealer!.Hired && client.IsVisible)
        {
            if (IsHost) client.Retire();
            else client.ShowLocally(false);
        }
    }

    private bool Offered => IsHost ? PartnerSave.State.Offered : _clients.Told?.PartnerOffered == true;

    private int Sold => IsHost ? PartnerSave.State.Sold : _clients.Told?.PartnerSold ?? 0;

    private void Count(string client, int units)
    {
        if (!_running || client != Partnership.Who || PartnerSave.State.Hired) return;
        PartnerSave.State.Sold += units;
        _log.Msg($"Dealer: {units} units to Dude, {PartnerSave.State.Sold} in all");
    }

    private string? Progress()
    {
        if (ClientNpc.Find(Partnership.Who) is not { IsReady: true } client || !client.Relationship.IsUnlocked) return null;
        var rules = _config.Partner;
        return Offered ? _texts.Get("dealer.ready") : _texts.Get("dealer.progress", client.Relationship.Delta.ToString("0.0"), rules.Relation.ToString("0.#"), Math.Min(Sold, rules.Units), rules.Units);
    }

    /// <summary>The two of them, once both are in the save. Prepares the dealer the first time.</summary>
    private ClientNpc? Meet()
    {
        if (ClientNpc.Find(Partnership.Who) is not { IsReady: true } client || PartnerNpc.Find() is not { IsReady: true } dealer || !PartnerNpc.CanTalk(dealer.AsDealer)) return null;
        if (_dealer == null || _dealer != dealer)
        {
            _dealer = dealer;
            _readyAt = Time.unscaledTime;
            _hiredAt = 0f;
            _restored = false;
            dealer.Prepare(client);
            var late = dealer.LoadNow();
            var (moved, lost) = Townsfolk.CheckRound(dealer, PartnerNpc.Doorstep);
            _hire = Townsfolk.AddChoice(client, _texts.Get("dealer.hire", _config.Partner.Fee.ToString("N0")), Hire);
            _log.Msg($"Dealer: found, {(dealer.Hired ? "hired" : "not hired")}{(late ? ", loaded now" : "")}, round: {moved} places moved, {lost} without ground{(_hire == null ? ", nobody to talk to" : "")}");
        }
        if (dealer.MendTalk()) _log.Msg("Dealer: hired, but he could not talk about it: mended");
        if (!_dressFailed)
            try
            {
                dealer.EnsureDressed();
            }
            catch (Exception e)
            {
                _dressFailed = true;
                _log.Error($"The dealer could not be dressed: {e}");
            }
        return client;
    }

    private void Hide()
    {
        if (_dealer!.IsVisible)
        {
            if (IsHost) Townsfolk.Retire(_dealer, PartnerNpc.Doorstep);
            else _dealer.ToS1().SetVisible(false, false);
        }
        ShowCircle(false);
    }

    /// <summary>One Dude in the contacts, in the place of the client: his connections are drawn from there.</summary>
    private void ShowCircle(bool dealer)
    {
        if (!PlayerSingleton<ContactsApp>.InstanceExists) return;
        if (_circle == null || _twinCircle == null)
            foreach (var circle in PlayerSingleton<ContactsApp>.Instance.GetComponentsInChildren<RelationCircle>(true))
            {
                if (circle.AssignedNPC == null) continue;
                if (circle.AssignedNPC.ID == PartnerNpc.SaveId) _circle = circle;
                else if (circle.AssignedNPC.ID == ClientLook.Prefix + Partnership.Who) _twinCircle = circle;
            }
        if (_circle == null || _twinCircle == null) return;
        if (_circle.gameObject.activeSelf != dealer) _circle.gameObject.SetActive(dealer);
        if (_twinCircle.gameObject.activeSelf == dealer) _twinCircle.gameObject.SetActive(!dealer);
        if (dealer && _circle.Rect.anchoredPosition != _twinCircle.Rect.anchoredPosition) _circle.Rect.anchoredPosition = _twinCircle.Rect.anchoredPosition;
    }

    /// <summary>The player who asks him pays. The game tells everybody.</summary>
    private void Hire()
    {
        if (_dealer == null || _dealer.Hired) return;
        if (!GameApi.TryTakeCash(_config.Partner.Fee))
        {
            GameApi.Notify(_texts.Get("dealer.cash", _config.Partner.Fee.ToString("N0")));
            return;
        }
        _dealer.Dealer.RecruitDealer();
        ClientNpc.Find(Partnership.Who)?.Dialogue.ShowWorldText(_texts.Get("dude.hired"), 6f);
        _log.Msg("Dealer: hired");
    }

    private void Work(ClientNpc client)
    {
        ShowCircle(true);
        if (_hiredAt == 0f) _hiredAt = Time.unscaledTime;
        // Or his card in the phone would go on explaining how to meet him.
        if (!_dealer!.Relationship.IsUnlocked) _dealer.Relationship.Unlock(NPCRelationship.UnlockType.DirectApproach, false);
        if (!_dealer.AsDealer.HasBeenRecommended) _dealer.AsDealer.HasBeenRecommended = true;
        if (IsHost && !PartnerSave.State.Hired)
        {
            PartnerSave.State.Hired = PartnerSave.State.Offered = true;
            _restored = true;
            ClientsSave.State.HomeVisits.Remove(Partnership.Who);
            ClientsSave.State.VisitsSuspended.Remove(Partnership.Who);
            var gap = client.Relationship.Delta - _dealer!.Relationship.Delta;
            if (gap != 0f) _dealer.Relationship.Add(gap);
            _log.Msg("Dealer: he works for the player now");
        }
        Restore();
        // Not under the eyes of who is talking to him, if this is the moment he is hired.
        if (client.IsVisible && client.Dialogue.IsDialogueInProgress || Time.unscaledTime < _hiredAt + HandoverSeconds) return;
        MoveMessages(client);
        if (!IsHost)
        {
            if (client.IsVisible) client.ShowLocally(false);
            return;
        }
        if (!client.IsVisible && !client.ToS1().isInBuilding && (_dealer!.IsVisible || _dealer.ToS1().isInBuilding)) return;
        if (_dealer!.IsVisible || _dealer.ToS1().isInBuilding)
        {
            client.Retire();
            return;
        }
        var (at, turned) = client.ToS1().isInBuilding || !client.IsVisible ? (PartnerNpc.Doorstep, Quaternion.identity) : (client.ToS1().Movement.FootPosition, client.gameObject.transform.rotation);
        client.Retire();
        Townsfolk.ReturnToTown(_dealer, at);
        _dealer.gameObject.transform.rotation = turned;
        _log.Msg($"Dealer: takes the client's place at {at}");
    }

    /// <summary>The conversation goes on: the dealer's begins with everything that was in the client's. Every PC has its own copy.</summary>
    private void MoveMessages(ClientNpc client)
    {
        if (client.ToS1().MSGConversation is not { } old || _dealer!.ToS1().MSGConversation is not { } talk) return;
        if (old.MessageHistoryCount > 0 && talk.MessageHistoryCount == 0)
        {
            var data = old.GetSaveData();
            data.IsHidden = false;
            data.ActiveResponses = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<TextResponseData>(0);
            talk.Load(data);
            talk.MoveToTop();
            _log.Msg($"Dealer: {talk.MessageHistoryCount} messages of {old.MessageHistoryCount} carried over");
        }
        if (old.uiCreated && old.EntryVisible && talk.MessageHistoryCount > 0) old.SetEntryVisibility(false);
    }

    /// <summary>Before this version the game let dealers of Hyland Point take customers they cannot walk to. Host only.</summary>
    private void FreeCustomers()
    {
        if (!IsHost || _freed || Time.unscaledTime < _readyAt + RestoreSeconds) return;
        _freed = true;
        foreach (var dealer in Dealer.AllPlayerDealers)
        {
            if (dealer == null || dealer.ID == PartnerNpc.SaveId) continue;
            var lost = new List<string>();
            foreach (var customer in dealer.AssignedCustomers)
                if (customer.NPC != null && customer.NPC.ID.StartsWith(ClientLook.Prefix)) lost.Add(customer.NPC.ID);
            foreach (var id in lost) dealer.SendRemoveCustomer(id);
            if (lost.Count > 0) _log.Msg($"Dealer: {string.Join(", ", lost)} no longer with {dealer.FirstName}, who cannot reach Grosseto");
        }
    }

    /// <summary>What S1API did not bring back after a load. Host only.</summary>
    private void Restore()
    {
        if (!IsHost || _restored || Time.unscaledTime < _readyAt + RestoreSeconds) return;
        _restored = true;
        var state = PartnerSave.State;
        var dealer = _dealer!.AsDealer;
        var done = new List<string>();
        // Not the total: the game itself brings back what did not fit in his pockets.
        if (state.Goods.Any(g => g.Length > 0) && _dealer.Goods().Count == 0)
        {
            _dealer.TakeBack(state.Goods);
            done.Add($"{dealer.GetTotalInventoryItemCount()} items");
        }
        if (state.Cash > 0f && dealer.Cash == 0f)
        {
            dealer.SetCash(state.Cash);
            done.Add($"${state.Cash:0}");
        }
        var known = new HashSet<string>();
        foreach (var customer in dealer.AssignedCustomers) known.Add(customer.NPC.ID);
        foreach (var id in state.Customers.Where(id => !known.Contains(id)))
        {
            dealer.AddCustomer_Server(id);
            done.Add(id);
        }
        _log.Msg($"Dealer: brought back {(done.Count == 0 ? "nothing" : string.Join(", ", done))}. {Describe()}");
    }

    /// <summary>Just before the game writes the save.</summary>
    private void Keep()
    {
        if (!IsHost || !_restored || _dealer is not { Hired: true }) return;
        var dealer = _dealer.AsDealer;
        var state = PartnerSave.State;
        state.Goods = _dealer.Goods();
        state.Cash = dealer.Cash;
        state.Customers.Clear();
        foreach (var customer in dealer.AssignedCustomers) state.Customers.Add(customer.NPC.ID);
    }

    public string Describe()
    {
        if (_dealer is not { IsReady: true }) return "no dealer in this save";
        var dealer = _dealer.AsDealer;
        var customers = new List<string>();
        foreach (var customer in dealer.AssignedCustomers) customers.Add(customer.NPC.ID);
        return $"hired {dealer.IsRecruited}, at {_dealer.Position}, visible {_dealer.IsVisible}, inside {dealer.isInBuilding}, ${dealer.Cash:0}, {dealer.GetTotalInventoryItemCount()} items, customers [{string.Join(", ", customers)}], {dealer.ActiveContracts.Count} deals, now {(dealer.currentContract == null ? "free" : "going to one")}";
    }

    /// <summary>Everything he asks for before he offers. Host only.</summary>
    public void DebugReady()
    {
        if (!_running || !IsHost || ClientNpc.Find(Partnership.Who) is not { IsReady: true } client) return;
        _log.Msg("Dealer: " + Describe());
        if (_dealer?.Hired == true) return;
        if (!client.Relationship.IsUnlocked) client.Relationship.Unlock();
        client.Relationship.Add(5f);
        PartnerSave.State.Sold = Math.Max(PartnerSave.State.Sold, _config.Partner.Units);
        GameApi.Notify(_texts.Get("dealer.debug"));
    }
}
