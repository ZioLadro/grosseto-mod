using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Debugging;

/// <summary>Measures the frame rate from the same spot, with the town drawn and without it.</summary>
internal sealed class FrameMeter
{
    private const float Settle = 1.5f, Measure = 5f;
    private readonly MelonLogger.Instance _log;
    private readonly Action<bool> _show;
    private int _step = -1, _frames, _limit, _sync;
    private float _since, _with;
    /// <summary>Extra pictures drawn in every frame.</summary>
    private int _extra;
    private Camera? _camera;
    private RenderTexture? _picture;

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
        if (_camera != null)
            for (var i = 0; i < _extra; i++) _camera.Render();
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
        _show(true);
        // On battery the graphics driver stops at a fixed rate, and nothing in the game can change it:
        // draw the view several times per frame, and compare the time that takes.
        if (_extra == 0 && Mathf.Abs(_with - rate) < 1f && rate < 75f)
        {
            _log.Msg($"Frame rate: something outside the game holds it at {rate:0}. Measuring again under load");
            _extra = 24;
            AddCamera();
            Next(0);
            return;
        }
        _step = -1;
        Application.targetFrameRate = _limit;
        QualitySettings.vSyncCount = _sync;
        if (_extra > 0)
        {
            float with = 1000f / _with / (_extra + 1), without = 1000f / rate / (_extra + 1);
            _log.Msg($"Under load: {with:0.0} ms per picture with the town, {without:0.0} without it (rate {(without / with - 1f) * 100f:0}%)");
            _extra = 0;
            if (_camera != null) UnityEngine.Object.Destroy(_camera.gameObject);
            if (_picture != null) UnityEngine.Object.Destroy(_picture);
            _camera = null;
            _picture = null;
            return;
        }
        _log.Msg($"Frame rate: {_with:0} with the town, {rate:0} without it ({(_with / rate - 1f) * 100f:0}%)");
    }

    private void AddCamera()
    {
        var main = Camera.main;
        if (main == null) return;
        _picture = new RenderTexture(Screen.width, Screen.height, 24);
        _camera = new GameObject("GrossetoMeter").AddComponent<Camera>();
        _camera.CopyFrom(main);
        _camera.enabled = false;
        _camera.targetTexture = _picture;
        _camera.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
    }

    private void Next(int step)
    {
        _step = step;
        _frames = 0;
        _since = Time.unscaledTime;
    }
}
