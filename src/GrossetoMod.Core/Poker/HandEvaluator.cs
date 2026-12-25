namespace GrossetoMod.Core.Poker;

public enum HandRank
{
    Nothing,
    JacksOrBetter,
    TwoPair,
    ThreeOfAKind,
    Straight,
    Flush,
    FullHouse,
    FourOfAKind,
    StraightFlush,
    RoyalFlush,
}

/// <summary>A card is a number 0-51: rank = card / 4 (0 is the two, 12 the ace), suit = card % 4.</summary>
public static class HandEvaluator
{
    private const int Jack = 9;
    private const int TenToAce = 0b1_1111_0000_0000;
    private const int AceToFive = 0b1_0000_0000_1111;

    public static HandRank Evaluate(ReadOnlySpan<int> hand)
    {
        if (hand.Length != 5) throw new ArgumentException("A hand has five cards", nameof(hand));

        Span<int> counts = stackalloc int[13];
        counts.Clear();
        var ranks = 0;
        var suits = 0;
        foreach (var card in hand)
        {
            counts[card / 4]++;
            ranks |= 1 << (card / 4);
            suits |= 1 << (card % 4);
        }

        int pairs = 0, highPairs = 0, threes = 0, fours = 0;
        for (var rank = 0; rank < 13; rank++)
        {
            switch (counts[rank])
            {
                case 2:
                    pairs++;
                    if (rank >= Jack) highPairs++;
                    break;
                case 3: threes++; break;
                case 4: fours++; break;
            }
        }

        if (fours == 1) return HandRank.FourOfAKind;
        if (threes == 1) return pairs == 1 ? HandRank.FullHouse : HandRank.ThreeOfAKind;
        if (pairs == 2) return HandRank.TwoPair;
        if (pairs == 1) return highPairs == 1 ? HandRank.JacksOrBetter : HandRank.Nothing;

        // Five different ranks from here on.
        var flush = (suits & (suits - 1)) == 0;
        var straight = ranks == AceToFive || ranks / (ranks & -ranks) == 0b11111;
        if (flush && ranks == TenToAce) return HandRank.RoyalFlush;
        if (flush && straight) return HandRank.StraightFlush;
        if (flush) return HandRank.Flush;
        return straight ? HandRank.Straight : HandRank.Nothing;
    }
}
