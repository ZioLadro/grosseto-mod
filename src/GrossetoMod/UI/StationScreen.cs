using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>Using one of our stations: first the slots, then the task done by hand, then the slots again with the result.</summary>
internal sealed class StationScreen
{
    private const float PatienceSeconds = 8f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private readonly Workbench _bench = new();
    private readonly Debts _debts = new();
    private StationJob? _job;
    private StationSlots? _slots;
    private StationTask? _task;
    private Transform? _model;
    private string _instruction = "";
    private string? _awaited;
    private float _awaitedUntil;
    private bool _closeRequested, _beginRequested;

    public StationScreen(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
        _control = new PlayerControl(() => _closeRequested = true);
    }

    public bool IsOpen => _slots != null;

    public void Open(StationJob job, Transform model)
    {
        if (_slots != null || GameApi.PlayerIncapacitated || !_control.TryTake()) return;
        (_job, _model, _closeRequested, _beginRequested, _awaited) = (job, model, false, false, null);
        try
        {
            _slots = job.Open(() => _beginRequested = true);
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
        _debts.Update();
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
            _debts.Add(_slots.Empty());
            _slots.Destroy();
        }
        _slots = null;
        _model = null;
        _awaited = null;
        _bench.ReturnCamera();
        _control.Release();
    }

    public void Forget() => _debts.Forget();

    private void UpdateSlots()
    {
        if (_closeRequested)
        {
            _closeRequested = false;
            if (_slots!.PocketsHaveRoom()) Close();
            else GameApi.Notify(_texts.Get("station.pockets"));
            return;
        }
        var (hint, ready) = _job!.Check(_slots!);
        if (_awaited != null)
        {
            if (!ready || _job.Needs(_slots!) != _awaited) _awaited = null;
            else if (_job.Exists(_slots!))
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
        _awaited = _job.Needs(_slots);
        if (_awaited == null)
        {
            BeginTask();
            return;
        }
        _awaitedUntil = Time.unscaledTime + PatienceSeconds;
        _job.Prepare(_slots);
    }

    private void ShowSlots()
    {
        _bench.MoveCamera(_model!, _job!.View.From, _job.View.To);
        _slots!.Show();
    }

    private void BeginTask()
    {
        _slots!.Hide();
        _task = _job!.Begin(_model!, _slots);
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
        _job!.Complete(_task, _slots!);
        EndTask();
        ShowSlots();
    }

    private void EndTask()
    {
        if (_task == null) return;
        _task.End();
        _task = null;
        _bench.EndTask();
    }
}
