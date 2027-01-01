using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>Sells one of the places in the town and tells everybody who owns it. The host decides; the money is the shared bank account.</summary>
internal sealed class EstateDesk
{
    private const float AskEvery = 5f, ArriveSeconds = 3f, FarEvery = 0.25f, NearWithin = 90f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Session _session;
    private readonly EstateProperty _estate;
    private readonly FlatSale _sale = new();
    private readonly float _price, _capacity;
    private readonly Func<bool> _onSale;
    /// <summary>Theirs as soon as a player arrives in town for the first time.</summary>
    private readonly bool _gift;
    private float _arrivedAt, _nextFar;
    private readonly string _named;
    private EstateDoor? _door;
    private bool _running, _told, _offered;
    private float _nextAsk;

    private readonly IReadOnlyList<Room> _rooms;
    private readonly Func<bool> _works;
    private readonly Action<int, uint> _paint;
    private readonly RenovationScreen _catalogue;
    /// <summary>Out of 100. The host's.</summary>
    private readonly int _ownPercent;
    private int _percent;

    public EstateDesk(MelonLogger.Instance log, Localizer texts, IEstate plan, float price, float capacity, bool gift, Func<bool> onSale, Session session, int workPercent, Func<bool> works, Action<int, uint> paint)
    {
        _rooms = Rooms.Of(plan.Deed.Code).ToList();
        (_ownPercent, _works, _paint) = (_percent = workPercent, works, paint);
        _catalogue = new RenovationScreen(log, texts);
        _log = log;
        _texts = texts;
        _session = session;
        _price = price;
        _capacity = capacity;
        // What everybody gets for nothing is not for sale before that.
        _onSale = gift ? () => false : onSale;
        _gift = gift;
        _named = texts.Get("estate." + plan.Deed.Code);
        _estate = new EstateProperty(log, plan, _price);
        _estate.Bought += OnBought;
        _estate.Hired += OnHired;
        _estate.Pressed += OnPressed;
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
        _door = new EstateDoor(_estate.Plan, UseDoor, _texts.Get("room.catalogue"), OpenCatalogue);
        _percent = _ownPercent;
        ShowRooms();
        _log.Msg($"{_estate.Name}: owned {_estate.Owned}");
    }

    public void Update()
    {
        if (!_running) return;
        var player = GameApi.PlayerPosition;
        // Who is far away neither sees the door move nor reads what it says.
        if ((player - Place).sqrMagnitude > NearWithin * NearWithin && !_catalogue.IsOpen)
        {
            if (Time.unscaledTime < _nextFar) return;
            _nextFar = Time.unscaledTime + FarEvery;
        }
        if (Guest && !_told && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskEvery;
            Ask(new FlatRequest { Code = _estate.Code });
        }
        if (_gift && !Guest && !_estate.Owned && GameApi.AnyPlayer(TownWorld.IsInside))
        {
            // Not behind the black screen of the trip.
            if (_arrivedAt == 0f) _arrivedAt = Time.unscaledTime;
            if (Time.unscaledTime > _arrivedAt + ArriveSeconds) Give();
        }
        else _arrivedAt = 0f;
        if (_offered != _onSale()) _estate.Offer(_offered = !_offered);
        _door!.SetText(!_estate.Owned && !_offered ? _texts.Get("flat.closed") : _estate.Owned ? _texts.Get(_door.Open ? "flat.close" : "flat.open")
            : _texts.Get(_sale.Asking(Time.unscaledTime) ? "flat.confirm" : "flat.buy", Amount(_estate.Price), _named));
        for (var i = 0; i < _estate.Plan.Switches.Count; i++)
            // Whoever looks at a place for sale finds the lights on.
            foreach (var lamp in _estate.Plan.Switches[i].Lamps) _door.Light(lamp, !_estate.Owned || (_estate.Lights >> i & 1) == 1);
        _door.OfferSamples(_estate.Owned && _works());
        if (_catalogue.IsOpen && !_works()) _catalogue.Close();
        _catalogue.Update();
        _door.Update(player, _estate.SomebodyAtDoor(player), _estate.Owned);
    }

    public void Stop()
    {
        _running = false;
        _catalogue.CloseNow();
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
    private void Give()
    {
        HandOver(SaleAnswer.Given);
        Tell(SaleAnswer.Given);
        _log.Msg($"{_estate.Name}: given to the players, owned {_estate.Owned}");
    }

    private void HandOver(SaleAnswer? news)
    {
        _estate.Own();
        for (var i = 0; i < _estate.Plan.Switches.Count; i++) _estate.SetLight(i, true);
        _session.SendToAll(MessageType.FlatNews, News(news).Encode());
    }

    /// <summary>Host only.</summary>
    private SaleAnswer Sell(bool paid)
    {
        var answer = FlatSale.Decide(_estate.Owned, paid ? float.MaxValue : GameApi.BankBalance, _estate.Price);
        if (answer == SaleAnswer.Sold)
        {
            if (!paid) GameApi.PayFromBank(_estate.Name, _estate.Price);
            HandOver(null);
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

    private void OnPressed(int index)
    {
        if (Guest) Ask(new FlatRequest { Code = _estate.Code, Switch = index });
        else Press(index);
    }

    /// <summary>Host only.</summary>
    private void Press(int index)
    {
        if (index < 0 || index >= _estate.Plan.Switches.Count) return;
        _estate.SetLight(index, (_estate.Lights >> index & 1) == 0);
        _session.SendToAll(MessageType.FlatNews, News().Encode());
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

    private void OpenCatalogue() => _catalogue.Open(_texts.Get("room.title"), _rooms, room => _estate.Plan.View(room.Key), (room, kind) => RoomLooks.Now(RoomsSave.Looks, room, kind),
        (room, finish) => Rooms.PriceOf(room, finish, _percent), Show, Order);

    /// <summary>On this PC only.</summary>
    private void Show(Room room, Finish finish)
    {
        foreach (var (mark, color) in Rooms.Paints(room, finish)) _paint(mark, color);
        if (finish.Kind != Covering.Lamps || _door == null) return;
        // One lamp for each room, or all of them in the only one.
        for (var i = 0; i < _door.LampCount; i++)
            if (_rooms.Count == 1 || _rooms[i % _rooms.Count] == room) _door.SetLamp(i, finish.White, finish.Power);
    }

    private void ShowRooms()
    {
        foreach (var room in _rooms)
        foreach (var kind in Enum.GetValues<Covering>()) Show(room, RoomLooks.Now(RoomsSave.Looks, room, kind));
        // Whoever is choosing goes on seeing what they are trying.
        _catalogue.Refresh();
    }

    private void Order(Room room, Finish finish)
    {
        if (Guest) Ask(new FlatRequest { Code = _estate.Code, Room = room.Key, Finish = finish.Id });
        else
        {
            var (answer, price) = Renovate(room.Key, finish.Id);
            TellWork(answer, price);
        }
    }

    /// <summary>Host only.</summary>
    private (WorkAnswer, int Price) Renovate(string? key, string? finish)
    {
        var room = _rooms.FirstOrDefault(r => r.Key == key);
        var answer = !_works() ? WorkAnswer.NoSuchThing : RoomLooks.Decide(RoomsSave.Looks, _estate.Owned, GameApi.BankBalance, _percent, room, finish, out var wanted) is var said && wanted == null ? WorkAnswer.NoSuchThing : said;
        var price = 0;
        if (room != null && Rooms.Catalogue.FirstOrDefault(f => f.Id == finish) is { } known) price = Rooms.PriceOf(room, known, _percent);
        if (answer == WorkAnswer.Done)
        {
            GameApi.PayFromBank(_estate.Name, price);
            RoomLooks.Set(RoomsSave.Looks, room!, Rooms.Catalogue.First(f => f.Id == finish));
            _session.SendToAll(MessageType.FlatNews, News().Encode());
            ShowRooms();
        }
        _log.Msg($"{_estate.Name}: {key} {finish}, {answer}, ${price}");
        return (answer, price);
    }

    private void TellWork(WorkAnswer answer, int price)
    {
        if (answer is WorkAnswer.Done or WorkAnswer.NoMoney) GameApi.Notify(_texts.Get("room." + answer, price));
        _catalogue.Refresh();
    }

    private FlatNews News(SaleAnswer? answer = null) => new() { Code = _estate.Code, Owned = _estate.Owned, Price = _estate.Price, Capacity = _estate.Capacity, Washes = _estate.Washes(), Answer = answer, Lights = _estate.Lights, WorkPercent = _percent, Looks = _rooms.SelectMany(r => RoomLooks.Of(RoomsSave.Looks, r)).ToDictionary(p => p.Key, p => p.Value) };

    private void Ask(FlatRequest request) => _session.Send(_session.HostId, MessageType.FlatAsk, request.Encode());

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (type == MessageType.FlatAsk && !Guest && FlatRequest.TryDecode(payload, out var request) && request.Code == _estate.Code)
        {
            if (request.Hire is { } kind) Employ(kind);
            else if (request.Switch is { } pressed) Press(pressed);
            else if (request.Room != null)
            {
                var (work, price) = Renovate(request.Room, request.Finish);
                var told = News();
                (told.Work, told.WorkPrice) = (work, price);
                _session.Send(sender, MessageType.FlatNews, told.Encode());
            }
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
            for (var i = 0; i < _estate.Plan.Switches.Count; i++) _estate.SetLight(i, (news.Lights >> i & 1) == 1);
            _percent = news.WorkPercent;
            foreach (var room in _rooms) RoomLooks.Copy(news.Looks, RoomsSave.Looks, room);
            ShowRooms();
            if (news.Work is { } work) TellWork(work, news.WorkPrice);
        }
    }

    private void Tell(SaleAnswer answer) => GameApi.Notify(_texts.Get("flat." + answer, Amount(_estate.Price), _named));

    private static string Amount(float price) => price.ToString("0");
}
