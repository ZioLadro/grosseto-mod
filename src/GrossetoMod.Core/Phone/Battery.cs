namespace GrossetoMod.Core.Phone;

/// <summary>Game minutes: how long a full battery lasts, how long a charge takes at home, and how long the powerbank takes to fill up again.</summary>
public sealed record BatteryRules(int Lasts = 480, int Charge = 120, int Refill = 120);

/// <summary>Written into the host's save: one charge for each player, from 0 to 1.</summary>
public sealed class BatteryState
{
    /// <summary>The player who owns the save. The others are under their Steam id.</summary>
    public const string Host = "host";

    public Dictionary<string, double> Charges { get; set; } = new();

    /// <summary>Who was never seen has a full battery.</summary>
    public double Of(string player) => Charges.TryGetValue(player, out var charge) && double.IsFinite(charge) ? Math.Clamp(charge, 0, 1) : 1;
}

/// <summary>The battery of one phone.</summary>
public sealed class Battery
{
    /// <summary>The player is told when it goes below these, from 0 to 1.</summary>
    public static readonly IReadOnlyList<double> Warnings = new[] { 0.2, 0.1, 0.0 };

    private readonly BatteryRules _rules;
    private int? _seen;

    public Battery(BatteryRules rules, double charge) => (_rules, Charge) = (rules, Math.Clamp(charge, 0, 1));

    /// <summary>0 to 1.</summary>
    public double Charge { get; private set; }
    public bool Dead => Charge <= 0;
    public bool Charging { get; private set; }

    /// <summary>As the phone writes it: 0 only when it is off.</summary>
    public int Percent => Dead ? 0 : Math.Max(1, (int)Math.Round(Charge * 100));

    /// <param name="now">Absolute game minutes. A clock that goes back counts nothing.</param>
    /// <param name="plugged">At home.</param>
    /// <returns>The game minutes that have passed, and the lowest warning that was crossed.</returns>
    public (int Passed, double? Warning) Advance(int now, bool plugged)
    {
        var passed = Math.Max(0, now - (_seen ?? now));
        _seen = now;
        Charging = plugged && Charge < 1;
        if (passed == 0) return (0, null);
        var before = Charge;
        Charge = Math.Clamp(before + (plugged ? passed / (double)_rules.Charge : -passed / (double)_rules.Lasts), 0, 1);
        // So many small steps never quite add up.
        if (Charge < 1e-6) Charge = 0;
        if (Charge > 1 - 1e-6) Charge = 1;
        double? crossed = null;
        foreach (var limit in Warnings)
            if (before > limit + 1e-9 && Charge <= limit + 1e-9) crossed = limit;
        return (passed, crossed);
    }

    /// <summary>From a powerbank: only what is missing.</summary>
    /// <param name="bank">What it holds, from 0 to 100.</param>
    /// <returns>What is left in it.</returns>
    public int Plug(int bank)
    {
        var given = Math.Min(Math.Max(0, bank), (int)Math.Ceiling((1 - Charge) * 100 - 1e-6));
        Charge = Math.Min(1, Charge + given / 100.0);
        return bank - given;
    }
}

public static class Powerbank
{
    /// <summary>Written into save files: never change it.</summary>
    public const string Id = "grossetomod:powerbank";
    public const int Full = 100;

    /// <summary>What a powerbank gains at home.</summary>
    /// <param name="rest">The part of a percent that did not fit last time.</param>
    public static int Gain(BatteryRules rules, int minutes, ref double rest)
    {
        rest += minutes * (double)Full / rules.Refill;
        var whole = (int)Math.Floor(rest + 1e-9);
        rest -= whole;
        return whole;
    }
}
