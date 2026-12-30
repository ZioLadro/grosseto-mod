using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>Sells one of the places in the town and tells everybody who owns it. The host decides; the money is the shared bank account.</summary>
internal sealed class EstateDesk
{
    private const float AskEvery = 5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Session _session;
    private readonly EstateProperty _estate;
    private readonly FlatSale _sale = new();
    private readonly float _price, _capacity;
    private readonly Func<bool> _onSale;
    private readonly string _named;
    private EstateDoor? _door;
    private bool _running, _told, _offered;
    private float _nextAsk;

    public EstateDesk(MelonLogger.Instance log, Localizer texts, IEstate plan, float price, float capacity, Func<bool> onSale, Session session)
    {
        _log = log;
        _texts = texts;
        _session = session;
        _price = price;
        _capacity = capacity;
        _onSale = onSale;
        _named = texts.Get("estate." + plan.Deed.Code);
        _estate = new EstateProperty(log, plan, _price);
        _estate.Bought += OnBought;
        _estate.Hired += OnHired;
        _estate.Laundered += OnLaundered;
        session.Received += Receive;
    }

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>The town must be there even before the first trip: visitors walk to the door.</summary>
    public bool NeedsTown => _estate.Owned;

    /// <summary>Behind the door, in the town.</summary>
    public Vector3 Place => TownWorld.ToWorld(_estate.Plan.Inside);

    /// <summary>On the game's own map.</summary>
    public Il2CppScheduleOne.Map.POI? Marker => _estate.Marker;

    /// <summary>A failure leaves the game without it and everything else as it was.</summary>
    public void CreateProperty()
    {
        try
        {
            _estate.Forget();
            _estate.SetPrice(_price);
            _estate.Create();
            _estate.SetCapacity(_capacity);
            _estate.Offer(false);
        }
        catch (Exception e)
        {
            _log.Error($"{_estate.Name} could not be prepared, its saved furniture stays in the save: {e}");
        }
    }

    public void Start()
    {
        if (!_estate.Exists) return;
        _running = true;
        EstateProperty.OutOfReach = false;
        _told = false;
        _nextAsk = 0f;
        _estate.Offer(_offered = _onSale());
        if (!Guest && _estate.FitOut()) _log.Msg($"{_estate.Name}: the laundering station is in place");
        _door = new EstateDoor(_estate.Plan, UseDoor);
        _log.Msg($"{_estate.Name}: owned {_estate.Owned}");
    }

    public void Update()
    {
        if (!_running) return;
        if (Guest && !_told && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskEvery;
            Ask(new FlatRequest { Code = _estate.Code });
        }
        if (_offered != _onSale()) _estate.Offer(_offered = !_offered);
        _door!.SetText(!_estate.Owned && !_offered ? _texts.Get("flat.closed") : _estate.Owned ? _texts.Get(_door.Open ? "flat.close" : "flat.open")
            : _texts.Get(_sale.Asking(Time.unscaledTime) ? "flat.confirm" : "flat.buy", Amount(_estate.Price), _named));
        _door.Update(GameApi.PlayerPosition, _estate.StaffAtDoor());
    }

    public void Stop()
    {
        _running = false;
        EstateProperty.OutOfReach = true;
        _door?.Discard();
        _door = null;
        if (GameApi.InGame) _estate.Offer(false);
    }

    private void UseDoor()
    {
        if (_estate.Owned) _door!.Toggle();
        else if (_offered && _sale.Press(Time.unscaledTime)) Buy();
    }

    private void Buy()
    {
        if (Guest) Ask(new FlatRequest { Code = _estate.Code, Buy = true });
        else Tell(Sell(false));
    }

    /// <summary>Host only.</summary>
    private SaleAnswer Sell(bool paid)
    {
        var answer = FlatSale.Decide(_estate.Owned, paid ? float.MaxValue : GameApi.BankBalance, _estate.Price);
        if (answer == SaleAnswer.Sold)
        {
            if (!paid) GameApi.PayFromBank(_estate.Name, _estate.Price);
            _estate.Own();
            _session.SendToAll(MessageType.FlatNews, News().Encode());
        }
        // Two players at two counters: the second gets the money back.
        else if (paid) GameApi.PayFromBank(_estate.Name, -_estate.Price);
        _log.Msg($"{_estate.Name}: {answer}, already paid {paid}, owned {_estate.Owned}");
        return answer;
    }

    /// <summary>From the estate agent, who has already been paid, or from a save.</summary>
    private void OnBought()
    {
        if (!GameApi.InGame)
        {
            _estate.Own();
            _log.Msg($"{_estate.Name}: owned, from the save");
        }
        else if (Guest) Ask(new FlatRequest { Code = _estate.Code, Buy = true, Paid = true });
        else if (!_estate.Owned) Tell(Sell(true));
    }

    private void OnHired(int kind)
    {
        if (Guest) Ask(new FlatRequest { Code = _estate.Code, Hire = kind });
        else Employ(kind);
    }

    private void Employ(int kind) => _log.Msg($"{_estate.Name}: employee of kind {kind}, arrived {_estate.Employ(kind)}");

    /// <summary>Every PC keeps its own list and sees the time pass; the money comes from the host's.</summary>
    private void OnLaundered(Wash wash)
    {
        if (!GameApi.InGame) _estate.Launder(wash);
        else if (Guest) Ask(new FlatRequest { Code = _estate.Code, Launder = wash.Amount });
        else if (!TryLaunder(wash.Amount)) GameApi.GiveCash((int)wash.Amount);
    }

    /// <summary>Host only.</summary>
    private bool TryLaunder(float amount)
    {
        var accepted = Laundry.Accepts(_estate.Owned, _estate.Capacity, _estate.Washes().Sum(w => w.Amount), amount);
        _log.Msg($"{_estate.Name}: launder ${amount}, accepted {accepted}");
        if (!accepted) return false;
        _estate.Launder(new Wash(amount, 0));
        _session.SendToAll(MessageType.FlatNews, News().Encode());
        return true;
    }

    private FlatNews News(SaleAnswer? answer = null) => new() { Code = _estate.Code, Owned = _estate.Owned, Price = _estate.Price, Capacity = _estate.Capacity, Washes = _estate.Washes(), Answer = answer };

    private void Ask(FlatRequest request) => _session.Send(_session.HostId, MessageType.FlatAsk, request.Encode());

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (type == MessageType.FlatAsk && !Guest && FlatRequest.TryDecode(payload, out var request) && request.Code == _estate.Code)
        {
            if (request.Hire is { } kind) Employ(kind);
            else if (request.Launder is { } amount)
            {
                if (TryLaunder(amount)) return;
                var back = News();
                back.Refund = Math.Max(0f, amount);
                _session.Send(sender, MessageType.FlatNews, back.Encode());
            }
            else _session.Send(sender, MessageType.FlatNews, News(request.Buy ? Sell(request.Paid) : null).Encode());
        }
        else if (type == MessageType.FlatNews && Guest && sender == _session.HostId && FlatNews.TryDecode(payload, out var news) && news.Code == _estate.Code)
        {
            _told = true;
            _estate.SetPrice(news.Price);
            if (news.Owned) _estate.Own();
            _estate.SetCapacity(news.Capacity);
            foreach (var wash in Laundry.Missing(_estate.Washes(), news.Washes)) _estate.Launder(wash);
            if (news.Refund > 0f) GameApi.GiveCash((int)news.Refund);
            if (news.Answer is { } answer) Tell(answer);
        }
    }

    private void Tell(SaleAnswer answer) => GameApi.Notify(_texts.Get("flat." + answer, Amount(_estate.Price), _named));

    private static string Amount(float price) => price.ToString("0");
}
