using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Looks;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;

public static class SurgeryTests
{
    private static readonly Features Mine = new("neutralface", "", 0.5f, 0.5f, 0.4f, 1f, 1f, 0f, 0f, 0.4f);
    private static readonly Part[] Parts = Enum.GetValues<Part>();

    public static void EveryPartHasAChoiceAtAFairPrice()
    {
        foreach (var part in Parts)
        {
            var list = Surgery.For(part);
            Check.True(list.Count is >= 4 and <= 8, $"{part}: {list.Count} choices");
            Check.True(list.Zip(list.Skip(1), (a, b) => a.Price <= b.Price).All(x => x), $"{part} is not in the order of the prices");
            foreach (var o in list) Check.True(Surgery.PriceOf(o, 100) is >= Surgery.Cheapest and <= Surgery.Dearest, $"{part} {o.Id}: {o.Price}");
        }
        Check.Equal(Surgery.All.Count, Surgery.All.Select(o => (o.Part, o.Id)).Distinct().Count());
        var dear = Surgery.All.MaxBy(o => o.Price)!;
        Check.Equal(1250, Surgery.PriceOf(dear, 50));
        Check.Equal(0, Surgery.PriceOf(dear, -5));
        Check.Equal(25000, Surgery.PriceOf(dear, 5000));
    }

    public static void AnOperationChangesOnlyItsPart()
    {
        foreach (var o in Surgery.All)
        {
            var after = Surgery.Apply(Mine, o);
            Check.True(Surgery.Has(after, o), $"{o.Part} {o.Id} has no effect");
            Check.True(Surgery.All.Count(x => x.Part == o.Part && Surgery.Has(after, x)) == 1, $"{o.Part} {o.Id} is the same as another one");
            foreach (var other in Parts.Where(p => p != o.Part))
                Check.True(Surgery.For(other).All(x => Surgery.Has(after, x) == Surgery.Has(Mine, x)), $"{o.Part} {o.Id} also changes {other}");
        }
    }

    public static void NumbersStayWithinTheLimitsOfTheGame()
    {
        foreach (var o in Surgery.All)
        {
            var f = Surgery.Apply(Mine, o);
            Check.True(f.Upper is >= 0f and <= 1f && f.Lower is >= 0f and <= 1f && f.Weight is >= 0f and <= 1f && f.MarkStrength is >= 0f and <= 1f, $"{o.Part} {o.Id}");
            Check.True(f.BrowScale is >= 0f and <= 1.7f && f.BrowThickness is >= 0.5f and <= 2.5f && f.BrowHeight is >= -1f and <= 1f && f.BrowAngle is >= -10f and <= 10f, $"{o.Part} {o.Id}");
            // Without a mouth the game would throw the whole player away.
            Check.True(f.Mouth != "", $"{o.Part} {o.Id} takes the mouth away");
        }
    }

    public static void AMarkThatIsPaidForIsSeen()
    {
        var faint = Mine with { MarkStrength = 0f };
        var freckles = Surgery.All.First(o => o.Id == "freckles");
        Check.True(Surgery.Apply(faint, freckles).MarkStrength >= 0.5f, "invisible freckles");
        Check.True(!Surgery.Has(faint with { Mark = "freckles" }, freckles), "invisible freckles cannot be done again");
        Check.Equal(0.9f, Surgery.Apply(Mine with { MarkStrength = 0.9f }, freckles).MarkStrength);
    }

    public static void AFaceOfOnesOwnIsNotInTheList()
    {
        var own = Mine with { Upper = 0.61f, BrowAngle = 3f };
        Check.True(!Surgery.For(Part.Eyelids).Any(o => Surgery.Has(own, o)) && !Surgery.For(Part.Brows).Any(o => Surgery.Has(own, o)), "somebody else's eyes");
        Check.True(Surgery.For(Part.Mouth).Any(o => Surgery.Has(own, o)), "the mouth is lost");
    }

    public static void EveryLineHasAName()
    {
        foreach (var language in new[] { "it", "en" })
        {
            var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json"));
            foreach (var key in Parts.Select(p => "surgery." + p).Concat(Surgery.All.Select(o => $"surgery.{o.Part}.{o.Id}")).Append("surgery.title"))
                Check.True(text.Contains($"\"{key}\""), $"{language}: {key} is missing");
        }
    }

    public static void TheSixteenthModuleStillFitsInTheGreeting()
    {
        Check.True(Hello.TryDecode(new Hello("0.42.0", ModuleId.Surgeon | ModuleId.Map, true).Encode(), out var read) && read!.Modules == (ModuleId.Surgeon | ModuleId.Map), "the surgeon got lost");
    }
}
