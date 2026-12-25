using System.Text.Json;

namespace GrossetoMod.Core.Localization;

/// <summary>Flat key/value texts. A missing key falls back to English, then to the key itself.</summary>
public sealed class Localizer
{
    private readonly Dictionary<string, string> _texts;
    private readonly Dictionary<string, string> _fallback;

    public Localizer(string json, string fallbackJson)
    {
        _texts = Parse(json);
        _fallback = Parse(fallbackJson);
    }

    public string Get(string key, params object[] args)
    {
        if (!_texts.TryGetValue(key, out var text) && !_fallback.TryGetValue(key, out text)) return key;
        return args.Length == 0 ? text : string.Format(text, args);
    }

    public static Dictionary<string, string> Parse(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
}
