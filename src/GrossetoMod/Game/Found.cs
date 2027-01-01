using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The one thing of its kind in the game's world. Looking for it goes through every object there is, a tenth of a second and more:
/// once is enough, until the world closes.
/// </summary>
internal static class Found<T> where T : Object
{
    private const float AgainAfter = 30f;
    private static T? _it;
    private static float _next;

    /// <summary>Null if there is none, or not yet.</summary>
    public static T? It
    {
        get
        {
            if (_it != null) return _it;
            if (UnityEngine.Time.unscaledTime < _next) return null;
            _it = Object.FindObjectOfType<T>(true);
            _next = _it == null ? UnityEngine.Time.unscaledTime + AgainAfter : 0f;
            return _it;
        }
    }
}
