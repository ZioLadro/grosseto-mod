using System.Text.Json;
using GrossetoMod.Core.Pills;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Tests;

public static class PoppyTests
{
    public static void EveryStepHasItsOwnId()
    {
        var ids = new[] { HeroinId.Seed, HeroinId.Pod, HeroinId.PoppyBase, HeroinId.Base, HeroinId.Liquid, HeroinId.Plain };
        Check.Equal(ids.Length, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // Written into save files.
        Check.Equal("grossetomod:poppyseed grossetomod:poppypod grossetomod:poppybase", $"{HeroinId.Seed} {HeroinId.Pod} {HeroinId.PoppyBase}");
        Check.True(ids.All(id => HeroinId.IsPod(id) == (id == HeroinId.Pod)) && !HeroinId.IsPod(null) && !HeroinId.IsPod("cocaleaf"), "pod");
        Check.True(ids.Take(5).All(id => !HeroinId.IsPlain(id) && !HeroinId.IsMix(id) && BaseGrade.Of(HeroinId.Base, id) != null == (id == HeroinId.Base)), "taken for something else");
    }

    public static void WhatGoesInDecidesWhatComesOut()
    {
        var pot = new Boiling();
        Check.Equal(PotContent.Coca, pot.Makes);
        pot.Load(PotContent.Poppy);
        Check.Equal(PotContent.Poppy, pot.Makes);
        // The game empties the pot, then starts it.
        pot.Load(null);
        pot.Start();
        Check.Equal(PotContent.Poppy, pot.Makes);
    }

    public static void WhatIsPutInMeanwhileIsForTheNextTime()
    {
        var pot = new Boiling();
        pot.Load(PotContent.Poppy);
        pot.Start();
        pot.Load(PotContent.Coca);
        Check.Equal(PotContent.Poppy, pot.Makes);
        Check.Equal(PotContent.Coca, pot.Loaded);
        pot.Finish();
        Check.Equal(PotContent.Coca, pot.Makes);
        Check.True(pot.AtWork == null, "still at work");
    }

    public static void ASavedPotGoesOnWithWhatItHad()
    {
        var pot = new Boiling();
        pot.Load(PotContent.Coca);
        pot.Start(PotContent.Poppy);
        Check.Equal(PotContent.Poppy, pot.Makes);
        pot.Finish();
        pot.Start(PotContent.Coca);
        Check.Equal(PotContent.Coca, pot.Makes);
    }

    public static void PodsComeBackOnlyWhereThereIsRoom()
    {
        var hung = new[] { new HungPods { Quantity = 12, Quality = 2, Time = 430 }, new HungPods { Quantity = 8, Quality = 9, Time = -1 }, new HungPods { Quantity = 3, Quality = 1 } };
        string Told(int free) => string.Join(" ", PoppyState.Fitting(hung, free).Select(p => $"{p.Quantity}/{p.Quality}/{p.Time}"));
        Check.Equal("12/2/430 8/4/0 3/1/0", Told(40));
        Check.Equal("12/2/430 3/4/0", Told(15));
        Check.Equal("", Told(0));
        Check.Equal("", Told(-5));
    }

    public static void TheStateSurvivesTheFile()
    {
        var state = new PoppyState { Racks = { ["a"] = new() { new HungPods { Quantity = 4, Quality = 3, Time = 12.5f } } }, Cauldrons = { "b" } };
        var read = JsonSerializer.Deserialize<PoppyState>(JsonSerializer.Serialize(state))!;
        Check.Equal("4 3 12,5 b".Replace(",", "."), FormattableString.Invariant($"{read.Racks["a"][0].Quantity} {read.Racks["a"][0].Quality} {read.Racks["a"][0].Time} {read.Cauldrons[0]}"));
    }

    public static void OnlyTheHerbalistHasTheSeeds()
    {
        Check.True(HerbGoods.Ids.Contains(HeroinId.Seed) && !FarmGoods.Ids.Contains(HeroinId.Seed) && MarketDesk.Offers.All(o => o.Id != HeroinId.Seed), "seeds");
    }

    public static void TheOldBaseIsGoneFromTheMarketAndFromItsTable()
    {
        Check.True(MarketDesk.Offers.All(o => BaseGrade.Of(HeroinId.Base, o.Id) == null), "still on sale");
        var state = new MarketState { Since = 3, Goods = { new MarketGood { Id = HeroinId.Base, Stock = 4 }, new MarketGood { Id = "grossetomod:pillbase", Stock = 7 } } };
        _ = new MarketDesk(state, new MarketRules(1.25, 3, 60), new Random(1), _ => true);
        Check.Equal("grossetomod:pillbase 7", string.Join(",", state.Goods.Select(g => $"{g.Id} {g.Stock}")));
    }
}
