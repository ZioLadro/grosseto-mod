using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Lighting;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>The siren of the game's police cars, without a car: it comes closer to a point.</summary>
internal sealed class Siren
{
    private const float FromMetres = 90f;

    private readonly MelonLogger.Instance _log;
    private GameObject? _object;
    private AudioSourceController? _sound;
    private Vector3 _target;
    private float _started, _seconds;

    public Siren(MelonLogger.Instance log) => _log = log;

    public void Start(Vector3 target, float seconds)
    {
        Stop();
        try
        {
            var car = Resources.FindObjectsOfTypeAll<PoliceLight>().FirstOrDefault(l => l.Siren != null) ?? throw new InvalidOperationException("the game has no police car");
            (_target, _started, _seconds) = (target, Time.time, seconds);
            // The sound only, with the volume and the distances the game gave it.
            _object = Object.Instantiate(car.Siren.gameObject);
            _object.name = "GrossetoSiren";
            _object.SetActive(true);
            _sound = _object.GetComponent<AudioSourceController>();
            Update();
            _sound.Play();
        }
        catch (Exception e)
        {
            _log.Warning($"No siren: {e.Message}");
            Stop();
        }
    }

    public void Update()
    {
        if (_object == null) return;
        var progress = Mathf.Clamp01((Time.time - _started) / _seconds);
        _object.transform.position = _target + new Vector3(FromMetres * (1f - progress), 2f, 0f);
    }

    public void Stop()
    {
        if (_object != null) Object.Destroy(_object);
        (_object, _sound) = (null, null);
    }
}
