namespace GrossetoMod.Core.Homes;

public enum SaleAnswer { Sold, AlreadyOwned, NoMoney, Given }

/// <summary>The rules for buying the flat, the same for the host and for the others.</summary>
public sealed class FlatSale
{
    /// <summary>How long the first press waits for the second. The game itself ignores presses too close together.</summary>
    public const float ConfirmSeconds = 8f;

    private float _askedAt = float.NegativeInfinity;

    /// <summary>A house is not bought by pressing a key by mistake: true at the second press.</summary>
    public bool Press(float now)
    {
        if (now - _askedAt <= ConfirmSeconds)
        {
            _askedAt = float.NegativeInfinity;
            return true;
        }
        _askedAt = now;
        return false;
    }

    public bool Asking(float now) => now - _askedAt <= ConfirmSeconds;

    public static SaleAnswer Decide(bool owned, float balance, float price) =>
        owned ? SaleAnswer.AlreadyOwned : balance < price ? SaleAnswer.NoMoney : SaleAnswer.Sold;
}
