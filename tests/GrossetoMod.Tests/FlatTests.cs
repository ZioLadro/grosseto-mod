using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Net;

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

    public static void BadMessagesAreRefused()
    {
        foreach (var text in new[] { "", "null", "[]", "{\"Price\":-1}", "{\"Price\":1,\"Answer\":77}" })
            Check.True(!FlatNews.TryDecode(System.Text.Encoding.UTF8.GetBytes(text), out _), $"accepted: {text}");
        Check.True(!FlatRequest.TryDecode(new byte[] { 1, 2, 3 }, out _), "accepted rubbish");
    }
}
