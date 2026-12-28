using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using Il2CppScheduleOne.ItemFramework;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>
/// The window of the automatic press. Weed and scraps are the player's until they go in the queue. The output slot
/// shows what is in the machine: what the player drags out of it is taken from there.
/// </summary>
internal sealed class AutoPressScreen
{
    private static readonly Vector3 From = new(0f, 2.05f, 1.75f), To = new(0f, 1.25f, -0.05f);
    private const float AskAgainSeconds = 5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly HashProducts _products;
    private readonly PlayerControl _control;
    private readonly Workbench _bench = new();
    private readonly Debts _debts = new();
    private readonly Func<string, AutoPress?> _stateOf;
    private readonly Func<AutoPress, int> _minutesLeft;
    private readonly Func<int> _maxQueue;
    private readonly Action<PressRequest> _ask;
    private readonly Action<string> _prepare;
    private StationSlots? _slots;
    private Transform? _model;
    private string _id = "";
    private int _shown, _taken;
    private float _nextPrepare;
    private bool _closeRequested, _beginRequested;
    /// <summary>On their way to the host; they come back if it refuses.</summary>
    private readonly List<ItemInstance> _sent = new();

    public AutoPressScreen(MelonLogger.Instance log, Localizer texts, HashProducts products, Func<string, AutoPress?> stateOf, Func<AutoPress, int> minutesLeft,
        Func<int> maxQueue, Action<PressRequest> ask, Action<string> prepare)
    {
        _log = log;
        _texts = texts;
        _products = products;
        _stateOf = stateOf;
        _minutesLeft = minutesLeft;
        _maxQueue = maxQueue;
        _ask = ask;
        _prepare = prepare;
        _control = new PlayerControl(() => _closeRequested = true);
    }

    public bool Shows(string id) => _slots != null && _id == id;

    /// <summary>The host has agreed.</summary>
    /// <returns>False if the window could not open.</returns>
    public bool Open(string id, Transform model)
    {
        if (_slots != null || GameApi.PlayerIncapacitated || !_control.TryTake()) return false;
        (_id, _model, _shown, _taken, _nextPrepare, _closeRequested, _beginRequested) = (id, model, 0, _stateOf(id)?.Taken ?? 0, 0f, false, false);
        try
        {
            _slots = new StationSlots(_texts.Get("autopress.name"), _texts.Get("press.weed"), _texts.Get("press.scraps"), _texts.Get("station.output"),
                _texts.Get("autopress.begin"), () => _beginRequested = true, outputStays: true);
            GameApi.AcceptLooseWeed(_slots.First);
            GameApi.AcceptOnly(_slots.Second, WeedScraps.SiftedId);
            _bench.MoveCamera(model, From, To);
            _slots.Show();
            return true;
        }
        catch (Exception e)
        {
            _log.Error($"The automatic press could not open: {e}");
            Close();
            return false;
        }
    }

    public void Update()
    {
        _debts.Update();
        if (_slots == null) return;
        if (_model == null || GameApi.PlayerIncapacitated)
        {
            Close();
            return;
        }
        var state = _stateOf(_id);
        ShareOutput(state);
        if (_closeRequested)
        {
            _closeRequested = false;
            if (_slots.PocketsHaveRoom()) Close();
            else GameApi.Notify(_texts.Get("station.pockets"));
            return;
        }
        var (hint, cycles) = Check(state);
        _slots.Say(hint, cycles > 0 && _sent.Count == 0);
        if (!_beginRequested) return;
        _beginRequested = false;
        if (cycles > 0 && _sent.Count == 0) Load(cycles);
    }

    public void Close()
    {
        if (_slots != null)
        {
            // What was dragged out in this very moment.
            CountTaken();
            _debts.Add(_slots.Empty());
            _slots.Destroy();
            _ask(new PressRequest { Act = PressAct.Close, Press = _id });
        }
        _slots = null;
        _model = null;
        _bench.ReturnCamera();
        _control.Release();
    }

    public void Forget()
    {
        _debts.Forget();
        _sent.Clear();
    }

    /// <summary>The host's answer to the last load.</summary>
    public void Loaded(bool ok)
    {
        if (!ok)
        {
            _debts.Add(_sent.ToList());
            GameApi.Notify(_texts.Get("press.failed"));
        }
        _sent.Clear();
    }

    private void Load(int cycles)
    {
        var (weed, scraps) = (_slots!.First, _slots.Second);
        var request = new PressRequest { Act = PressAct.Load, Press = _id, Weed = weed.ItemInstance.ID, Quality = QualityOfLoad(), Count = cycles };
        _sent.Add(TakeOut(weed, cycles * HashFormula.WeedPerCycle));
        _sent.Add(TakeOut(scraps, cycles * HashFormula.ScrapsPerCycle));
        _ask(request);
    }

    private static ItemInstance TakeOut(ItemSlot slot, int count)
    {
        var part = slot.ItemInstance.GetCopy(count);
        StationSlots.Take(slot, count);
        return part;
    }

    private int QualityOfLoad()
    {
        static int[] Pieces(ItemSlot slot, int count) => Enumerable.Repeat(GameApi.QualityOf(slot.ItemInstance), count).ToArray();
        return HashFormula.Quality(Pieces(_slots!.First, HashFormula.WeedPerCycle), Pieces(_slots.Second, HashFormula.ScrapsPerCycle));
    }

    /// <returns>What to say, and how many cycles could start.</returns>
    private (string hint, int cycles) Check(AutoPress? state)
    {
        var (weed, scraps) = (_slots!.First, _slots.Second);
        var progress = state is { Queued: > 0 } ? _texts.Get("autopress.progress", state.Queued, _minutesLeft(state)) : null;
        if (weed.ItemInstance == null || scraps.ItemInstance == null) return (progress ?? _texts.Get("press.hint"), 0);
        var room = AutoPressDesk.RoomFor(state, weed.ItemInstance.ID, QualityOfLoad(), _maxQueue());
        if (room == PressRoom.OtherKind) return (_texts.Get("autopress.otherKind"), 0);
        if (room == PressRoom.QueueFull) return (_texts.Get("autopress.queueFull", _maxQueue()), 0);
        var cycles = Math.Min(Math.Min(weed.Quantity / HashFormula.WeedPerCycle, scraps.Quantity / HashFormula.ScrapsPerCycle), _maxQueue() - (state?.Queued ?? 0));
        return cycles < 1 ? (_texts.Get("press.need", HashFormula.WeedPerCycle, HashFormula.ScrapsPerCycle), 0) : (_texts.Get("autopress.ready", cycles), cycles);
    }

    private void ShareOutput(AutoPress? state)
    {
        CountTaken();
        if (state == null || state.Weed.Length == 0) return;
        var left = state.Made - _taken;
        if (left <= _shown) return;
        if (_products.Known(state.Weed) is not { } hash)
        {
            if (Time.unscaledTime < _nextPrepare) return;
            _nextPrepare = Time.unscaledTime + AskAgainSeconds;
            _prepare(state.Weed);
            return;
        }
        var item = HashProducts.Create(hash, 1, state.Quality);
        if (item == null) return;
        var more = Math.Min(left, item.StackLimit) - _shown;
        if (more <= 0) return;
        _slots!.Put(HashProducts.Create(hash, more, state.Quality)!);
        _shown += more;
    }

    private void CountTaken()
    {
        var gone = _shown - (_slots!.Output.ItemInstance == null ? 0 : _slots.Output.Quantity);
        if (gone <= 0) return;
        _shown -= gone;
        _taken += gone;
        _ask(new PressRequest { Act = PressAct.Take, Press = _id, Count = gone });
    }
}
