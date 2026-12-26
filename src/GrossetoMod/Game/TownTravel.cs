using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The bus between Hyland Point and Grosseto: a prompt at each stop and a fade.</summary>
internal sealed class TownTravel
{
    /// <summary>The advert of the bus shelter by the parking garage.</summary>
    public static readonly Vector3 HylandStop = new(-12.2f, 0f, 97.2f);
    /// <summary>The pavement in front of the shelter.</summary>
    public static readonly Vector3 HylandArrival = new(-13.9f, 0.2f, 95.5f);
    private const float FadeSeconds = 0.6f;

    private readonly List<GameObject> _stops = new();
    private Vector3 _target;
    private float _degrees;
    private Action? _onDark;
    private float _darkAt;
    private bool _arrived;

    public bool Travelling => _onDark != null || _darkAt > 0f;

    public void AddStop(Vector3 at, Vector3 size, string text, Action onUsed)
    {
        var stop = new GameObject("GrossetoBusStop");
        stop.transform.position = at;
        _stops.Add(stop);
        var label = new GameObject("Label");
        label.transform.SetParent(stop.transform, false);
        label.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        ReachBox.Add(stop.transform, new Vector3(0f, 1.4f, 0f), size, text, 3.5f, label.transform, onUsed);
    }

    /// <param name="onDark">Heavy work, done while nothing can be seen.</param>
    public void Go(Vector3 target, float degrees, Action onDark)
    {
        if (Travelling) return;
        (_target, _degrees, _onDark) = (target, degrees, onDark);
        _darkAt = Time.unscaledTime + FadeSeconds + 0.1f;
        Singleton<BlackOverlay>.Instance.Open(FadeSeconds);
    }

    public void Update()
    {
        if (!Travelling || Time.unscaledTime < _darkAt) return;
        if (_arrived)
        {
            Finish();
            GameApi.LevelCamera();
            return;
        }
        var work = _onDark;
        _onDark = null;
        try
        {
            work?.Invoke();
            GameApi.TeleportPlayer(_target, _degrees);
            _arrived = true;
        }
        catch
        {
            // Whatever happens, never leave the player in the dark.
            Finish();
            throw;
        }
    }

    private void Finish()
    {
        _onDark = null;
        _darkAt = 0f;
        _arrived = false;
        Singleton<BlackOverlay>.Instance.Close(FadeSeconds);
    }

    public void Discard()
    {
        if (Travelling && Singleton<BlackOverlay>.InstanceExists) Singleton<BlackOverlay>.Instance.Close(0f);
        _onDark = null;
        _darkAt = 0f;
        _arrived = false;
        foreach (var stop in _stops)
            if (stop != null) Object.Destroy(stop);
        _stops.Clear();
    }
}
