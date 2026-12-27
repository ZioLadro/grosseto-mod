using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>Sells the flat and tells everybody who owns it. The host decides; the money is the shared bank account.</summary>
internal sealed class FlatDesk
{
    private const float AskEvery = 5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Session _session;
    private readonly FlatProperty _flat;
    private readonly FlatSale _sale = new();
    private readonly float _price;
    private FlatDoor? _door;
    private bool _running, _told;
    private float _nextAsk;

    public FlatDesk(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session)
    {
        _log = log;
        _texts = texts;
        _session = session;
        _price = config.FlatPrice;
        _flat = new FlatProperty(log, _price);
        _flat.Bought += OnBought;
        session.Received += Receive;
    }

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>The town must be there even before the first trip: visitors walk to the door.</summary>
    public bool NeedsTown => _flat.Owned;

    /// <summary>On the game's own map.</summary>
    public Il2CppScheduleOne.Map.POI? Marker => _flat.Marker;

    /// <summary>A failure leaves the game without the flat and everything else as it was.</summary>
    public void CreateProperty(string layout)
    {
        try
        {
            _flat.Forget();
            _flat.SetPrice(_price);
            _flat.Create(Flat.Read(layout));
            _flat.Offer(false);
        }
        catch (Exception e)
        {
            _log.Error($"The flat could not be prepared, its saved furniture stays in the save: {e}");
        }
    }

    public void Start()
    {
        if (!_flat.Exists) return;
        _running = true;
        FlatProperty.OutOfReach = false;
        _told = false;
        _nextAsk = 0f;
        _flat.Offer(true);
        _door = new FlatDoor(_flat.Plan!, UseDoor);
        _log.Msg($"Flat: owned {_flat.Owned}, {GameApi.OwnedPlaces().Count} places owned");
    }

    public void Update()
    {
        if (!_running) return;
        if (Guest && !_told && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskEvery;
            Ask(new FlatRequest());
        }
        _door!.SetText(_flat.Owned ? _texts.Get(_door.Open ? "flat.close" : "flat.open")
            : _texts.Get(_sale.Asking(Time.unscaledTime) ? "flat.confirm" : "flat.buy", Amount(_flat.Price)));
        _door.Update(GameApi.PlayerPosition);
    }

    public void Stop()
    {
        _running = false;
        FlatProperty.OutOfReach = true;
        _door?.Discard();
        _door = null;
        if (GameApi.InGame) _flat.Offer(false);
    }

    private void UseDoor()
    {
        if (_flat.Owned) _door!.Toggle();
        else if (_sale.Press(Time.unscaledTime)) Buy();
    }

    private void Buy()
    {
        if (Guest) Ask(new FlatRequest { Buy = true });
        else Tell(Sell(false));
    }

    /// <summary>Host only.</summary>
    private SaleAnswer Sell(bool paid)
    {
        var answer = FlatSale.Decide(_flat.Owned, paid ? float.MaxValue : GameApi.BankBalance, _flat.Price);
        if (answer == SaleAnswer.Sold)
        {
            if (!paid) GameApi.PayFromBank(FlatProperty.Name, _flat.Price);
            _flat.Own();
            _session.SendToAll(MessageType.FlatNews, News().Encode());
        }
        // Two players at two counters: the second gets the money back.
        else if (paid) GameApi.PayFromBank(FlatProperty.Name, -_flat.Price);
        _log.Msg($"Flat: {answer}, already paid {paid}, owned {_flat.Owned}");
        return answer;
    }

    /// <summary>From the estate agent, who has already been paid, or from a save.</summary>
    private void OnBought()
    {
        if (!GameApi.InGame)
        {
            _flat.Own();
            _log.Msg("Flat: owned, from the save");
        }
        else if (Guest) Ask(new FlatRequest { Buy = true, Paid = true });
        else if (!_flat.Owned) Tell(Sell(true));
    }

    private FlatNews News(SaleAnswer? answer = null) => new() { Owned = _flat.Owned, Price = _flat.Price, Answer = answer };

    private void Ask(FlatRequest request) => _session.Send(_session.HostId, MessageType.FlatAsk, request.Encode());

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (type == MessageType.FlatAsk && !Guest && FlatRequest.TryDecode(payload, out var request))
            _session.Send(sender, MessageType.FlatNews, News(request.Buy ? Sell(request.Paid) : null).Encode());
        else if (type == MessageType.FlatNews && Guest && sender == _session.HostId && FlatNews.TryDecode(payload, out var news))
        {
            _told = true;
            _flat.SetPrice(news.Price);
            if (news.Owned) _flat.Own();
            if (news.Answer is { } answer) Tell(answer);
        }
    }

    private void Tell(SaleAnswer answer) => GameApi.Notify(_texts.Get("flat." + answer, Amount(_flat.Price)));

    private static string Amount(float price) => price.ToString("0");
}
