using System.Text.Json.Serialization;

namespace GrossetoMod.Core.Hash;

/// <summary>What is in one automatic press. One kind of weed and one quality at a time.</summary>
public sealed class AutoPress
{
    public string Weed { get; set; } = "";
    public int Quality { get; set; }
    /// <summary>Cycles not finished yet, the running one included.</summary>
    public int Queued { get; set; }
    /// <summary>The game minute in which the running cycle began.</summary>
    public int Since { get; set; }
    /// <summary>Pieces made and taken since the press was placed: they only grow, so a late message does no harm.</summary>
    public int Made { get; set; }
    public int Taken { get; set; }

    [JsonIgnore] public int Ready => Made - Taken;
    [JsonIgnore] public bool Empty => Queued == 0 && Ready == 0;
}

/// <summary>What the player can put in the press now.</summary>
public enum PressRoom { Fine, OtherKind, QueueFull }

/// <summary>
/// The automatic presses, on the host's PC. Only one player at a time can use one, as with the game's own stations.
/// Time comes from the game clock: sleeping makes them work too.
/// </summary>
public sealed class AutoPressDesk
{
    private readonly Dictionary<string, AutoPress> _presses;
    private readonly Dictionary<string, string> _users = new();

    public AutoPressDesk(Dictionary<string, AutoPress> presses, int cycleMinutes, int maxQueue)
    {
        _presses = presses;
        CycleMinutes = cycleMinutes;
        MaxQueue = maxQueue;
    }

    public int CycleMinutes { get; }
    public int MaxQueue { get; }
    public IReadOnlyDictionary<string, AutoPress> Presses => _presses;
    public IReadOnlyDictionary<string, string> Users => _users;

    public static PressRoom RoomFor(AutoPress? press, string weed, int quality, int maxQueue)
    {
        if (press == null || press.Empty) return PressRoom.Fine;
        if (press.Weed != weed || press.Quality != quality) return PressRoom.OtherKind;
        return press.Queued >= maxQueue ? PressRoom.QueueFull : PressRoom.Fine;
    }

    /// <returns>True if something changed.</returns>
    public bool Tick(int minute)
    {
        var changed = false;
        foreach (var press in _presses.Values)
        {
            if (press.Queued <= 0) continue;
            // The clock went back: the running cycle starts again.
            if (minute < press.Since)
            {
                press.Since = minute;
                changed = true;
            }
            var done = Math.Min(press.Queued, (minute - press.Since) / CycleMinutes);
            if (done == 0) continue;
            press.Queued -= done;
            press.Since += done * CycleMinutes;
            press.Made += done * HashFormula.Pieces(press.Quality, PressResult.Normal);
            changed = true;
        }
        return changed;
    }

    public bool Open(string id, string player)
    {
        if (_users.TryGetValue(id, out var user) && user != player) return false;
        _users[id] = player;
        return true;
    }

    public void Close(string id, string player)
    {
        if (_users.TryGetValue(id, out var user) && user == player) _users.Remove(id);
    }

    /// <summary>For players who left without closing.</summary>
    /// <returns>True if somebody was gone.</returns>
    public bool FreeAbsent(Func<string, bool> present)
    {
        var absent = _users.Where(u => !present(u.Value)).Select(u => u.Key).ToList();
        foreach (var id in absent) _users.Remove(id);
        return absent.Count > 0;
    }

    public bool Load(string id, string player, string weed, int quality, int cycles, int minute)
    {
        if (!Uses(id, player) || cycles < 1 || weed.Length == 0 || quality is < 0 or > 4) return false;
        _presses.TryGetValue(id, out var press);
        if (RoomFor(press, weed, quality, MaxQueue) != PressRoom.Fine || (press?.Queued ?? 0) + cycles > MaxQueue) return false;
        if (press == null) _presses[id] = press = new AutoPress();
        if (press.Queued == 0) press.Since = minute;
        (press.Weed, press.Quality) = (weed, quality);
        press.Queued += cycles;
        return true;
    }

    public bool Take(string id, string player, int pieces)
    {
        if (!Uses(id, player) || pieces < 1 || !_presses.TryGetValue(id, out var press) || press.Ready < pieces) return false;
        press.Taken += pieces;
        return true;
    }

    /// <summary>The press is not there any more.</summary>
    public bool Forget(string id)
    {
        _users.Remove(id);
        return _presses.Remove(id);
    }

    private bool Uses(string id, string player) => _users.TryGetValue(id, out var user) && user == player;
}
