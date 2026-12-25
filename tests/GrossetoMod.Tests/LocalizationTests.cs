using System.Text.RegularExpressions;
using GrossetoMod.Core.Localization;

public static class LocalizationTests
{
    private static string Read(string language) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json"));

    public static void BothLanguagesHaveTheSameKeysAndPlaceholders()
    {
        var it = Localizer.Parse(Read("it"));
        var en = Localizer.Parse(Read("en"));
        Check.Equal(string.Join(",", en.Keys.Order()), string.Join(",", it.Keys.Order()));
        foreach (var key in en.Keys)
            Check.Equal(Placeholders(en[key]), Placeholders(it[key]));
    }

    private static string Placeholders(string text) =>
        string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Distinct().Order());

    public static void MissingKeysFallBack()
    {
        var texts = new Localizer("{\"a\":\"uno {0}\"}", "{\"a\":\"one\",\"b\":\"two\"}");
        Check.Equal("uno 5", texts.Get("a", 5));
        Check.Equal("two", texts.Get("b"));
        Check.Equal("c", texts.Get("c"));
    }
}

public static class HandNameTests
{
    public static void EveryPayingHandHasAName()
    {
        var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", "it.json")));
        foreach (var rank in Enum.GetValues<GrossetoMod.Core.Poker.HandRank>())
            if (rank != GrossetoMod.Core.Poker.HandRank.Nothing)
                Check.True(texts.ContainsKey("hand." + rank), $"no name for {rank}");
    }
}
