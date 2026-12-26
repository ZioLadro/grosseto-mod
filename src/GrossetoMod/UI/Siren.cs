using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>A siren that comes closer to a point.</summary>
internal sealed class Siren
{
    private const float FromMetres = 90f;

    private readonly MelonLogger.Instance _log;
    private GameObject? _object;
    private AudioSource? _source;
    private AudioClip? _clip;
    private Vector3 _target;
    private float _started, _seconds;

    public Siren(MelonLogger.Instance log) => _log = log;

    public void Start(Vector3 target, float seconds)
    {
        Stop();
        try
        {
            _target = target;
            _started = Time.time;
            _seconds = seconds;
            _clip = Sfx.SirenLoop();
            _object = new GameObject("GrossetoSiren");
            _source = _object.AddComponent<AudioSource>();
            _source.clip = _clip;
            _source.loop = true;
            _source.spatialBlend = 0.8f;
            _source.minDistance = 12f;
            _source.maxDistance = 200f;
            Update();
            _source.Play();
        }
        catch (Exception e)
        {
            _log.Warning($"No siren: {e.Message}");
            Stop();
        }
    }

    public void Update()
    {
        if (_object == null || _source == null) return;
        var progress = Mathf.Clamp01((Time.time - _started) / _seconds);
        _object.transform.position = _target + new Vector3(FromMetres * (1f - progress), 2f, 0f);
        _source.volume = GameApi.MasterVolume * (0.25f + 0.3f * progress);
        _source.pitch = Time.timeScale > 0f ? 1f : 0f;
    }

    public void Stop()
    {
        if (_object != null) Object.Destroy(_object);
        if (_clip != null) Object.Destroy(_clip);
        _object = null;
        _source = null;
        _clip = null;
    }
}
