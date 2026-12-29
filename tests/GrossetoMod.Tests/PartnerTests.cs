using GrossetoMod.Core.Clients;

public static class PartnerTests
{
    private static readonly Partnership Rules = new(40, 5f, 2000, 45);

    public static void HeOffersOnceWhenBothConditionsAreMet()
    {
        var state = new PartnerState { Sold = 39 };
        Check.True(!Rules.WantsToOffer(state, 5f), "one unit is missing");
        state.Sold = 40;
        Check.True(!Rules.WantsToOffer(state, 4.9f), "not friends enough");
        Check.True(Rules.WantsToOffer(state, 4.9995f), "a rounding must not stop him");
        state.Offered = true;
        Check.True(!Rules.WantsToOffer(state, 5f), "offered twice");
    }

    public static void WhoIsHiredDoesNotOffer()
    {
        Check.True(!Rules.WantsToOffer(new PartnerState { Sold = 60, Hired = true }, 5f), "he already works for the player");
    }

    public static void HeIsLateButNeverTooLate()
    {
        // From 6 to 12 in the morning.
        var window = Partnership.Between(600, 1200);
        Check.Equal(360, window);
        Check.True(!Rules.Leaves(360, window), "on time");
        Check.True(!Rules.Leaves(316, window), "too early by a minute");
        Check.True(Rules.Leaves(315, window), "three quarters of an hour are enough");
        Check.True(!Rules.Leaves(900, window), "the day before");
        // A very lazy dealer still arrives.
        Check.True((Rules with { LateMinutes = 1000 }).Leaves(180, window), "the customer would give up");
        // An order taken when the time is almost over.
        Check.True(Rules.Leaves(60, window), "no time to lose");
    }

    public static void TimesOfTheDayCrossMidnight()
    {
        Check.Equal(360, Partnership.Between(1800, 0));
        Check.Equal(90, Partnership.Between(2330, 100));
        Check.Equal(0, Partnership.Between(600, 600));
    }

    public static void EverybodyServesTheirOwnTown()
    {
        Check.True(Partnership.CanServe(true, true) && Partnership.CanServe(false, false), "own town");
        Check.True(!Partnership.CanServe(true, false) && !Partnership.CanServe(false, true), "the other town");
    }
}
