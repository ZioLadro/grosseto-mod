using System.Text;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Tutorials;
using Book = GrossetoMod.Core.Tutorials.Tutorials;

namespace GrossetoMod.Tests;

public static class TutorialTests
{
    private const ModuleId All = ModuleId.Hash | ModuleId.Pills | ModuleId.Heroin;
    private const string Scraps = "grossetomod:weedscraps", HashMade = "grossetomod:hash/ogkush-0a1b2c3d", PillMade = "grossetomod:mdma/blue-star", HeroinMade = "grossetomod:heroin/plain";

    private static (TutorialDesk desk, TutorialState state) New()
    {
        var state = new TutorialState();
        return (new TutorialDesk(state), state);
    }

    public static void TheFirstIngredientStartsIt()
    {
        var (desk, state) = New();
        Check.True(!desk.Look(All, new[] { "ogkush", "cauldron", "laboven" }) && state.Steps.Count == 0, "started from nothing");
        Check.True(desk.Look(All, new[] { Scraps }), "not started");
        Check.Equal("hash=0", string.Join(",", desk.Shown(All).Select(s => $"{s.Key}={s.Value}")));
        Check.True(!desk.Look(All, new[] { Scraps }), "changes at every look");
    }

    public static void TheSupplierStartsIt()
    {
        var (desk, state) = New();
        desk.Look(All, new[] { Book.MarketFound, Book.HerbalistMet });
        Check.Equal(0, state.Steps["pills"]);
        Check.Equal(0, state.Steps["heroin"]);
        Check.True(!state.Steps.ContainsKey("hash"), "hash");
    }

    public static void ItNeverStartsForWhatIsAlreadyMade()
    {
        foreach (var (id, start, made) in new[] { ("hash", Scraps, HashMade), ("pills", Book.MarketFound, PillMade), ("heroin", Book.HerbalistMet, HeroinMade) })
        {
            var (desk, state) = New();
            desk.Look(All, new[] { start, made });
            Check.True(desk.IsOver(Book.Find(id)!), id);
            Check.True(!desk.Look(All, new[] { start }) && desk.IsOver(Book.Find(id)!), id + " again");
            Check.Equal(0, state.Seen.Count);
        }
    }

    public static void EachStepIsDoneInItsTurn()
    {
        var (desk, state) = New();
        void Now(int expected, params string[] facts)
        {
            desk.Look(All, facts);
            Check.Equal(expected, state.Steps["heroin"]);
        }
        Now(0, Book.HerbalistMet);
        Now(1, "grossetomod:poppyseed");
        Now(2, Book.PoppySown);
        Now(3, "grossetomod:poppypod");
        Now(4, "cauldron");
        Now(5, "gasoline");
        Now(6, "grossetomod:poppybase");
        Now(7, "laboven");
        Now(8, HeroinMade);
        Check.True(desk.IsOver(Book.Heroin) && state.Seen.Count == 0, "not over");
    }

    public static void WhatOneAlreadyHasCountsAtOnce()
    {
        var (desk, state) = New();
        desk.Look(All, new[] { Scraps, "grossetomod:sieve", "grossetomod:autopress" });
        Check.Equal(1, state.Steps["hash"]);
        // The press is already there, and may have been sold meanwhile.
        desk.Look(All, new[] { "grossetomod:siftedscraps" });
        Check.Equal(3, state.Steps["hash"]);
    }

    public static void AProductSkipsWhatComesBefore()
    {
        var (desk, state) = New();
        desk.Look(All, new[] { Book.HerbalistMet });
        desk.Look(All, new[] { "grossetomod:poppypod" });
        Check.Equal(3, state.Steps["heroin"]);
        // A machine does not: the rest is still to be learnt.
        desk.Look(All, new[] { "laboven" });
        Check.Equal(3, state.Steps["heroin"]);
        desk.Look(All, new[] { HeroinMade });
        Check.True(desk.IsOver(Book.Heroin), "over");
    }

    public static void WithItsModuleOffItWaits()
    {
        var (desk, state) = New();
        desk.Look(All, new[] { Scraps });
        Check.True(!desk.Look(ModuleId.Pills, new[] { "grossetomod:sieve", HashMade }), "went on");
        Check.Equal(0, desk.Shown(ModuleId.Pills).Count);
        Check.True(desk.Wanted(ModuleId.Pills).All(w => !w.Contains("hash") && w != Scraps), "looked for");
        Check.Equal(0, desk.Shown(ModuleId.Hash)["hash"]);
        Check.Equal(0, state.Steps["hash"]);
    }

    public static void OnceAllIsLearntNothingIsLookedFor()
    {
        var (desk, _) = New();
        Check.True(desk.Wanted(All).Count > 0, "nothing at the start");
        desk.Look(All, new[] { HashMade, PillMade, HeroinMade });
        Check.Equal(0, desk.Wanted(All).Count);
        Check.Equal(3, desk.Shown(All).Count);
    }

    public static void OneSubstanceIsNotTakenForAnother()
    {
        foreach (var (made, own) in new[] { (HashMade, "hash"), (PillMade, "pills"), (HeroinMade, "heroin"), ("grossetomod:heroinbase", ""), ("cocaine", ""), ("grossetomod:pillbaselow", "") })
            Check.Equal(own, string.Join(",", Book.All.Where(t => t.Made.Any(p => Book.Shows(p, made))).Select(t => t.Id)));
        Check.True(Book.Shows(Book.Pills.Steps[0].Proof[0], "grossetomod:pillbaselow") && !Book.Shows("cauldron", "cauldron2"), "grades");
    }

    public static void EveryStepHasItsText()
    {
        var it = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", "it.json")));
        foreach (var tutorial in Book.All)
            foreach (var key in tutorial.Steps.Select(s => s.Key).Concat(new[] { "title", "about" }))
                Check.True(it.ContainsKey($"tutorial.{tutorial.Id}.{key}"), $"{tutorial.Id}.{key}");
        Check.True(Book.All.All(t => t.Steps[^1].Work && t.Steps.Select(s => s.Key).Distinct().Count() == t.Steps.Length), "steps");
    }

    public static void ADamagedSaveIsTakenAsItCan()
    {
        var state = new TutorialState { Steps = new() { ["hash"] = 99, ["pills"] = -4, ["gone"] = 1 }, Seen = null!, Hidden = null! };
        var desk = new TutorialDesk(state);
        desk.Look(All, new[] { Book.HerbalistMet });
        Check.Equal("hash=4,pills=0,heroin=0", string.Join(",", desk.Shown(All).Select(s => $"{s.Key}={s.Value}")));
    }

    public static void MessagesComeBackTheSame()
    {
        Check.True(TutorialNews.TryDecode(new TutorialNews { Steps = { ["hash"] = 2, ["heroin"] = 8 } }.Encode(), out var news), "news");
        Check.Equal("hash=2,heroin=8", string.Join(",", news.Steps.Select(s => $"{s.Key}={s.Value}")));
        Check.True(TutorialAsk.TryDecode(TutorialAsk.Of(new[] { Scraps, Scraps, new string('x', 300) }).Encode(), out var ask), "ask");
        Check.Equal(Scraps, string.Join(",", ask.Has));
        Check.True(TutorialAsk.TryDecode(TutorialAsk.Of(Enumerable.Range(0, 100).Select(i => "a" + i)).Encode(), out _), "too many");
    }

    public static void NonsenseFromOthersIsRefused()
    {
        foreach (var bad in new[] { "", "{", "null", "{\"Steps\":null}", "{\"Steps\":{\"hash\":9}}", "{\"Steps\":{\"hash\":-1}}", "{\"Steps\":{\"coca\":1}}" })
            Check.True(!TutorialNews.TryDecode(Encoding.UTF8.GetBytes(bad), out _), bad);
        foreach (var bad in new[] { "[]", "{\"Has\":null}", "{\"Has\":[null]}", $"{{\"Has\":[\"{new string('x', 201)}\"]}}" })
            Check.True(!TutorialAsk.TryDecode(Encoding.UTF8.GetBytes(bad), out _), bad);
    }

    public static void TheModuleHasItsOwnBit()
    {
        Check.Equal(8388608, (int)ModuleId.Tutorials);
        Check.True(Hello.TryDecode(new Hello("0.51.0", ModuleId.Tutorials | ModuleId.Map, false).Encode(), out var back) && back.Modules == (ModuleId.Tutorials | ModuleId.Map), "hello");
    }
}
