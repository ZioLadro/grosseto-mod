using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Debugging;

/// <summary>Measures the frame rate from the same spot, with the town drawn and without it.</summary>
internal sealed class FrameMeter
{
    private const float Settle = 1f, Measure = 4f;
    private readonly MelonLogger.Instance _log;
    private readonly Action<bool> _show;
    private int _step = -1, _frames, _limit, _sync;
    private float _since, _with;

    public FrameMeter(MelonLogger.Instance log, Action<bool> show) => (_log, _show) = (log, show);

    public void Start()
    {
        if (_step >= 0) return;
        // Without limits, or both numbers would be the screen's refresh rate.
        (_limit, _sync) = (Application.targetFrameRate, QualitySettings.vSyncCount);
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        Next(0);
    }

    public void Update()
    {
        if (_step < 0) return;
        var passed = Time.unscaledTime - _since;
        if (passed < Settle) return;
        _frames++;
        if (passed < Settle + Measure) return;
        var rate = _frames / (passed - Settle);
        if (_step == 0)
        {
            _with = rate;
            _show(false);
            Next(1);
            return;
        }
        _step = -1;
        _show(true);
        Application.targetFrameRate = _limit;
        QualitySettings.vSyncCount = _sync;
        _log.Msg($"Frame rate: {_with:0} with the town, {rate:0} without it ({(_with / rate - 1f) * 100f:0}%)");
    }

    private void Next(int step)
    {
        _step = step;
        _frames = 0;
        _since = Time.unscaledTime;
    }
}
