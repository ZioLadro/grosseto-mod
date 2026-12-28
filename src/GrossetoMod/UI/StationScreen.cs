using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppScheduleOne.ItemFramework;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>Using the sieve or the press: first the slots, then the task done by hand, then the slots again with the result.</summary>
internal sealed class StationScreen
{
    private static readonly Vector3 SieveFrom = new(0f, 1.95f, 1f), SieveTo = new(0f, 0.95f, 0f), PressFrom = new(0f, 1.95f, 1.35f), PressTo = new(0f, 1.2f, 0f);
    private const float PatienceSeconds = 8f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private readonly Workbench _bench = new();
    private readonly WeedScraps _scraps;
    private readonly HashProducts _products;
    private readonly Action<string> _prepare;
    private readonly int _pressSeconds, _sieveSwings;
    private readonly List<ItemInstance> _owed = new();
    private StationSlots? _slots;
    private StationTask? _task;
    private Transform? _model;
    private string _kind = "", _instruction = "";
    private string? _awaited;
    private float _awaitedUntil, _nextPayment;
    private bool _closeRequested, _beginRequested;

    /// <param name="prepare">Makes sure that the hash of a weed exists, now or after the host's answer.</param>
    public StationScreen(MelonLogger.Instance log, Localizer texts, WeedScraps scraps, HashProducts products, int pressSeconds, int sieveSwings, Action<string> prepare)
    {
        _log = log;
        _texts = texts;
        _scraps = scraps;
        _products = products;
        _pressSeconds = pressSeconds;
        _sieveSwings = sieveSwings;
        _prepare = prepare;
        _control = new PlayerControl(() => _closeRequested = true);
    }

    public bool IsOpen => _slots != null;
    private bool IsSieve => _kind == StationItems.SieveId;

    public void Open(string kind, Transform model)
    {
        if (_slots != null || GameApi.PlayerIncapacitated || !_control.TryTake()) return;
        (_kind, _model, _closeRequested, _beginRequested, _awaited) = (kind, model, false, false, null);
        try
        {
            void Begin() => _beginRequested = true;
            _slots = IsSieve
                ? new StationSlots(_texts.Get("sieve.name"), _texts.Get("sieve.scraps"), null, _texts.Get("station.output"), _texts.Get("sieve.begin"), Begin)
                : new StationSlots(_texts.Get("press.name"), _texts.Get("press.weed"), _texts.Get("press.scraps"), _texts.Get("station.output"), _texts.Get("press.begin"), Begin);
            if (IsSieve) GameApi.AcceptOnly(_slots.First, WeedScraps.Id);
            else
            {
                GameApi.AcceptLooseWeed(_slots.First);
                GameApi.AcceptOnly(_slots.Second, WeedScraps.SiftedId);
            }
            ShowSlots();
        }
        catch (Exception e)
        {
            _log.Error($"The station could not open: {e}");
            Close();
        }
    }

    public void Update()
    {
        PayBack();
        if (_slots == null) return;
        if (_model == null || GameApi.PlayerIncapacitated)
        {
            Close();
            return;
        }
        if (_task != null) UpdateTask();
        else UpdateSlots();
    }

    /// <summary>Whatever happens, nothing is lost: what does not fit in the pockets is given back later.</summary>
    public void Close()
    {
        EndTask();
        if (_slots != null)
        {
            _owed.AddRange(_slots.Empty());
            _slots.Destroy();
        }
        _slots = null;
        _model = null;
        _awaited = null;
        _bench.ReturnCamera();
        _control.Release();
    }

    public void Forget() => _owed.Clear();

    private void UpdateSlots()
    {
        if (_closeRequested)
        {
            _closeRequested = false;
            if (_slots!.PocketsHaveRoom()) Close();
            else GameApi.Notify(_texts.Get("station.pockets"));
            return;
        }
        var (hint, ready) = Check();
        if (_awaited != null)
        {
            if (!ready) _awaited = null;
            else if (_products.Known(_awaited) != null)
            {
                _awaited = null;
                BeginTask();
                return;
            }
            else if (Time.unscaledTime > _awaitedUntil)
            {
                _awaited = null;
                GameApi.Notify(_texts.Get("press.failed"));
            }
            hint = _texts.Get("press.wait");
        }
        _slots!.Say(hint, ready && _awaited == null);
        if (!_beginRequested) return;
        _beginRequested = false;
        if (!ready || _awaited != null) return;
        if (IsSieve)
        {
            BeginTask();
            return;
        }
        _awaited = _slots.First.ItemInstance.ID;
        _awaitedUntil = Time.unscaledTime + PatienceSeconds;
        _prepare(_awaited);
    }

    private (string hint, bool ready) Check()
    {
        var (first, second, output) = (_slots!.First, _slots.Second, _slots.Output);
        if (IsSieve)
        {
            if (first.ItemInstance == null) return (_texts.Get("sieve.hint"), false);
            return Room(output, Sifted(), SieveGame.MaxPerRun) ? (_texts.Get("station.ready"), true) : (_texts.Get("station.outputFull"), false);
        }
        if (first.ItemInstance == null || second.ItemInstance == null) return (_texts.Get("press.hint"), false);
        if (first.Quantity < HashFormula.WeedPerCycle || second.Quantity < HashFormula.ScrapsPerCycle)
            return (_texts.Get("press.need", HashFormula.WeedPerCycle, HashFormula.ScrapsPerCycle), false);
        var quality = PressQuality();
        var known = _products.Known(first.ItemInstance.ID);
        var example = known == null ? null : HashProducts.Create(known, 1, quality);
        return output.ItemInstance == null || example != null && Room(output, example, HashFormula.Pieces(quality, PressResult.Perfect))
            ? (_texts.Get("station.ready"), true)
            : (_texts.Get("station.outputFull"), false);
    }

    private static bool Room(ItemSlot output, ItemInstance? item, int quantity) =>
        item != null && (output.ItemInstance == null || output.ItemInstance.CanStackWith(item, false) && output.Quantity + quantity <= item.StackLimit);

    private ItemInstance? Sifted() => _scraps.Create(WeedScraps.SiftedId, 1, GameApi.QualityOf(_slots!.First.ItemInstance));

    private int PressQuality()
    {
        static int[] Pieces(ItemSlot slot, int count) => Enumerable.Repeat(GameApi.QualityOf(slot.ItemInstance), count).ToArray();
        return HashFormula.Quality(Pieces(_slots!.First, HashFormula.WeedPerCycle), Pieces(_slots.Second, HashFormula.ScrapsPerCycle));
    }

    private void ShowSlots()
    {
        _bench.MoveCamera(_model!, IsSieve ? SieveFrom : PressFrom, IsSieve ? SieveTo : PressTo);
        _slots!.Show();
    }

    private void BeginTask()
    {
        _slots!.Hide();
        _task = IsSieve ? new SieveTask(_model!, _texts, _sieveSwings) : new PressTask(_model!, _texts, _pressSeconds, PressQuality());
        var (from, to) = _task.View;
        _bench.MoveCamera(_model!, from, to);
        _bench.BeginTask(_instruction = _task.Instruction);
    }

    private void UpdateTask()
    {
        if (_closeRequested && !_task!.Finished)
        {
            // Nothing has been used yet.
            _closeRequested = false;
            EndTask();
            ShowSlots();
            return;
        }
        _task!.Update();
        if (_task.Instruction != _instruction) Workbench.Instruct(_instruction = _task.Instruction);
        if (!_task.Finished) return;
        Complete(_task);
        EndTask();
        ShowSlots();
    }

    private void Complete(StationTask task)
    {
        var slots = _slots!;
        if (task is PressTask press)
        {
            var quality = PressQuality();
            var hash = _products.Known(slots.First.ItemInstance.ID);
            var pieces = HashFormula.Pieces(quality, press.Result);
            var item = hash == null ? null : HashProducts.Create(hash, pieces, quality);
            if (item == null)
            {
                GameApi.Notify(_texts.Get("press.failed"));
                return;
            }
            Take(slots.First, HashFormula.WeedPerCycle);
            Take(slots.Second, HashFormula.ScrapsPerCycle);
            slots.Put(item);
            _log.Msg($"Pressed {pieces} x {hash!.Name}, quality {quality}, {press.Result}");
            return;
        }
        var count = Math.Min(SieveGame.MaxPerRun, slots.First.Quantity);
        var sifted = _scraps.Create(WeedScraps.SiftedId, count, GameApi.QualityOf(slots.First.ItemInstance));
        if (sifted == null) return;
        Take(slots.First, count);
        slots.Put(sifted);
        _log.Msg($"Sifted {count} scraps");
    }

    private static void Take(ItemSlot slot, int count)
    {
        if (slot.Quantity <= count) slot.ClearStoredInstance(true);
        else slot.ChangeQuantity(-count, true);
    }

    private void EndTask()
    {
        if (_task == null) return;
        _task.End();
        _task = null;
        _bench.EndTask();
    }

    private void PayBack()
    {
        if (_owed.Count == 0 || Time.unscaledTime < _nextPayment || GameApi.PlayerIncapacitated) return;
        _nextPayment = Time.unscaledTime + 2f;
        _owed.RemoveAll(GameApi.TryGiveAll);
    }
}
