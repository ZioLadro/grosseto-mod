using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;

public static class FlatTests
{
    public static void TheHostDecidesTheSale()
    {
        Check.Equal(SaleAnswer.Sold, FlatSale.Decide(false, 15000f, 15000f));
        Check.Equal(SaleAnswer.NoMoney, FlatSale.Decide(false, 14999f, 15000f));
        Check.Equal(SaleAnswer.AlreadyOwned, FlatSale.Decide(true, 99999f, 15000f));
    }

    public static void OnePressDoesNotBuy()
    {
        var sale = new FlatSale();
        Check.True(!sale.Press(0f), "bought at the first press");
        Check.True(sale.Asking(1f), "the question is gone at once");
        Check.True(sale.Press(2f), "the second press does not buy");
        Check.True(!sale.Press(3f), "the third press buys again");
        Check.True(!sale.Press(20f), "a late second press buys");
    }

    public static void MessagesSurviveTheTrip()
    {
        Check.True(FlatNews.TryDecode(new FlatNews { Code = "a", Owned = true, Price = 15000f, Answer = SaleAnswer.NoMoney }.Encode(), out var news), "news lost");
        Check.True(news.Code == "a" && news.Owned && news.Price == 15000f && news.Answer == SaleAnswer.NoMoney, "news changed");
        Check.True(FlatRequest.TryDecode(new FlatRequest { Code = "b", Hire = 2, Buy = true, Paid = true }.Encode(), out var request) && request.Code == "b" && request.Hire == 2 && request.Buy && request.Paid, "request changed");
    }

    public static void LaunderingMessagesSurviveTheTrip()
    {
        Check.True(FlatNews.TryDecode(new FlatNews { Code = "a", Capacity = 3000f, Refund = 20f, Washes = { new Wash(500f, 90) } }.Encode(), out var news), "news lost");
        Check.True(news.Capacity == 3000f && news.Refund == 20f && news.Washes.Single() == new Wash(500f, 90), "news changed");
        Check.True(FlatRequest.TryDecode(new FlatRequest { Code = "b", Launder = 700f }.Encode(), out var request) && request.Launder == 700f, "request changed");
    }

    public static void ABusinessLaundersNoMoreThanItCan()
    {
        Check.True(Laundry.Accepts(true, 3000f, 0f, 3000f) && Laundry.Accepts(true, 3000f, 2990f, 10f), "a good amount is refused");
        Check.True(!Laundry.Accepts(false, 3000f, 0f, 100f), "launders without an owner");
        foreach (var amount in new[] { 9f, 0f, -500f, 1001f, float.NaN, float.PositiveInfinity }) Check.True(!Laundry.Accepts(true, 3000f, 2000f, amount), $"accepted {amount}");
    }

    public static void AGuestAddsOnlyTheMissingAmounts()
    {
        Wash a = new(500f, 100), same = new(500f, 3), c = new(200f, 0);
        Check.Equal(0, Laundry.Missing(new[] { a, c }, new[] { a with { Minutes = 130 } }).Count);
        Check.True(Laundry.Missing(new[] { a }, new[] { a, same, c }).SequenceEqual(new[] { same, c }), "wrong amounts");
    }

    public static void BadMessagesAreRefused()
    {
        foreach (var text in new[] { "", "null", "[]", "{\"Price\":-1}", "{\"Price\":1,\"Answer\":77}", "{\"Washes\":null}", "{\"Washes\":[null]}", "{\"Washes\":[{\"Amount\":-1,\"Minutes\":0}]}", "{\"Refund\":-5}" })
            Check.True(!FlatNews.TryDecode(System.Text.Encoding.UTF8.GetBytes(text), out _), $"accepted: {text}");
        Check.True(!FlatRequest.TryDecode(new byte[] { 1, 2, 3 }, out _), "accepted rubbish");
    }
}
