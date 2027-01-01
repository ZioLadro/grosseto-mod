using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Driver;

/// <param name="Rank">From which he writes, 0 to 10.</param>
/// <param name="Pay">Dollars for every day on which he is given something to do.</param>
/// <param name="NearMinutes">A trip that begins and ends in the same town.</param>
/// <param name="FarMinutes">From one town to the other.</param>
public sealed record DriverRules(int Rank = 3, int Pay = 200, int NearMinutes = 60, int FarMinutes = 180)
{
    /// <summary>An empty van stays this long after a delivery, like those of the shops.</summary>
    public const int EmptyMinutes = 3;
}

/// <summary>The numbers are saved.</summary>
public enum VanStage { Free = 0, Driving = 1, Waiting = 2 }

public enum VanArrival { OnTheWay, NoRoom, There }

/// <summary>Everything saved about the driver: only add members.</summary>
public sealed class DriverState
{
    public int Version { get; set; } = 1;
    /// <summary>He has written for the first time.</summary>
    public bool Known { get; set; }
    public VanStage Stage { get; set; }
    /// <summary>Where the van is, or goes: the code of a property, <see cref="DriverDesk.Port"/>, or empty for nowhere in particular.</summary>
    public string Place { get; set; } = "";
    /// <summary>Goods are to be put in the van there. False: they are to be taken out.</summary>
    public bool Loading { get; set; }
    /// <summary>Absolute game minute.</summary>
    public int Arrive { get; set; }
    /// <summary>The last day he was paid for.</summary>
    public int PaidDay { get; set; } = -1;
    /// <summary>What is in the van, one text of the game for each slot: the van itself is not in the save of the game.</summary>
    public List<string> Goods { get; set; } = new();
}

/// <summary>What the desk needs from the game.</summary>
public interface IDriverOutput
{
    void Say(string textKey, params object[] args);
    bool TryPay(int dollars);
    /// <summary>Slots of the van in use.</summary>
    int Loaded { get; }
    /// <summary>The trip is over: put the van in its place, if it is free and the van is not still on the road where somebody sees it.</summary>
    VanArrival Arrive(string place);
    /// <summary>Everything that fits goes from the van into the crate for the port.</summary>
    /// <returns>False while somebody has the crate open.</returns>
    bool Unload();
}

/// <summary>
/// A driver with a van, paid by the day: he comes to a loading dock, waits for the goods and takes them to another, or to
/// the crate for the port. Host only.
/// </summary>
public sealed class DriverDesk
{
    /// <summary>The crate outside the walls, among the codes of the properties.</summary>
    public const string Port = "port";

    private readonly DriverRules _rules;
    private readonly IDriverOutput _output;
    private int _emptySince = -1;
    private bool _toldFull;

    public DriverDesk(DriverState state, DriverRules rules, IDriverOutput output) => (State, _rules, _output) = (state, rules, output);

    public DriverState State { get; }

    public static bool InTown(string place) => place.Length == 0 || place == Port || place.StartsWith("grossetomod_", StringComparison.Ordinal);

    public int Minutes(string from, string to) => InTown(from) == InTown(to) ? _rules.NearMinutes : _rules.FarMinutes;

    /// <summary>He can be told to come and load: not while he drives.</summary>
    public bool CanCall => State.Known && State.Stage != VanStage.Driving;

    /// <summary>There is something to deliver.</summary>
    public bool CanSend => CanCall && _output.Loaded > 0;

    /// <summary>He stands somewhere with an empty van.</summary>
    public bool CanDismiss => State.Stage == VanStage.Waiting && _output.Loaded == 0;

    /// <param name="served">The players own a place in the town where the van can load.</param>
    public void Update(int now, int rank, bool served)
    {
        if (!State.Known)
        {
            if (rank < _rules.Rank || !served) return;
            State.Known = true;
            _output.Say("first", _rules.Pay);
            return;
        }
        if (State.Stage == VanStage.Driving && now >= State.Arrive) Arrive(now);
        else if (State.Stage == VanStage.Waiting) Wait(now);
    }

    /// <summary>As one says it: to the next five minutes.</summary>
    private static string About(int minute) => GameClock.Format((minute + 4) / 5 * 5);

    private void Arrive(int now)
    {
        switch (_output.Arrive(State.Place))
        {
            case VanArrival.NoRoom when !_toldFull:
                _toldFull = true;
                _output.Say("full", State.Place);
                break;
            case VanArrival.There when State.Place != Port:
                State.Stage = VanStage.Waiting;
                (_toldFull, _emptySince) = (false, now);
                _output.Say(State.Loading ? "here.load" : "here.unload", State.Place);
                break;
            case VanArrival.There when _output.Unload():
                State.Stage = VanStage.Free;
                _toldFull = false;
                _output.Say(_output.Loaded > 0 ? "port.rest" : "port.done");
                break;
        }
    }

    private void Wait(int now)
    {
        // Who has been called to load waits for as long as it takes.
        if (State.Loading || _output.Loaded > 0) _emptySince = now;
        else if (_emptySince < 0 || now < _emptySince) _emptySince = now;
        else if (now >= _emptySince + DriverRules.EmptyMinutes) State.Stage = VanStage.Free;
    }

    /// <summary>Come here and load, or take what you have there.</summary>
    /// <returns>Whether he goes.</returns>
    public bool Order(bool load, string place, int now)
    {
        if (!(load ? CanCall && place != Port : CanSend)) return false;
        // Already there: only what is done with the goods changes.
        if (State.Stage == VanStage.Waiting && State.Place == place)
        {
            if (State.Loading == load) return false;
            State.Loading = load;
            _emptySince = now;
            _output.Say(load ? "here.load" : "here.unload", place);
            return true;
        }
        var day = GameClock.DayOf(now);
        if (State.PaidDay != day)
        {
            if (!_output.TryPay(_rules.Pay))
            {
                _output.Say("poor", _rules.Pay);
                return false;
            }
            State.PaidDay = day;
        }
        var minutes = Minutes(State.Place, place);
        (State.Stage, State.Place, State.Loading, State.Arrive) = (VanStage.Driving, place, load, now + minutes);
        _toldFull = false;
        _output.Say(load ? "coming" : place == Port ? "going.port" : "going", place, About(State.Arrive));
        return true;
    }

    /// <summary>Not needed any more.</summary>
    public bool Dismiss()
    {
        if (!CanDismiss) return false;
        State.Stage = VanStage.Free;
        _output.Say("bye");
        return true;
    }

    public void Tell()
    {
        if (State.Stage == VanStage.Driving) _output.Say("where", State.Place, About(State.Arrive));
    }
}
