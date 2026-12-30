namespace GrossetoMod.Core.Pets;

public interface IPetOutput
{
    void Notice(Pet pet, PetNotice notice);
    void Ate(Pet pet, string bowlId);
}

/// <param name="SphinxHours">Game hours from full to empty.</param>
/// <param name="RunAwayHours">At zero, before it runs away.</param>
public sealed record PetRules(int SphinxHours = 24, int SiameseHours = 36, int RunAwayHours = 24);

/// <summary>Hunger, bowls, running away and coming back. Counts game minutes only, so nothing happens while the game is closed.</summary>
public sealed class PetDesk
{
    public const double HungryBelow = 30;
    public const int BowlSize = 4;
    /// <summary>One can fills half a bowl.</summary>
    public const int PortionsPerCan = 2;
    public const int MaxName = 16;
    private const double PortionFood = 50;
    private const double EatsBelow = 50;
    private const double RefusesAbove = 80;

    private readonly PetsState _state;
    private readonly IPetOutput _output;
    private readonly PetRules _rules;
    private int? _minute;

    public PetDesk(PetsState state, IPetOutput output, PetRules? rules = null)
    {
        _state = state;
        _output = output;
        _rules = rules ?? new PetRules();
        foreach (var kind in Enum.GetValues<PetKind>())
            if (state.Pets.All(p => p.Kind != kind)) state.Pets.Add(new Pet { Kind = kind });
        // Whoever was lost for good is somewhere in the town again.
        foreach (var pet in state.Pets.Where(p => p.Phase == PetPhase.Gone)) (pet.Phase, pet.Spot) = (PetPhase.RunAway, "");
    }

    public Pet Get(PetKind kind) => _state.Pets.First(p => p.Kind == kind);

    private int HoursToEmpty(PetKind kind) => kind == PetKind.Sphinx ? _rules.SphinxHours : _rules.SiameseHours;

    /// <param name="bowlsIn">Ids of the bowls placed in a property.</param>
    public void Tick(int minute, Func<string, IReadOnlyList<string>> bowlsIn)
    {
        // The first call only sets the clock: time spent with the module off does not count.
        var elapsed = minute - (_minute ?? minute);
        _minute = minute;
        if (elapsed > 0) Advance(elapsed, bowlsIn);
    }

    /// <summary>Minute by minute, so that a night's sleep gives the same result as being awake.</summary>
    public void Advance(int minutes, Func<string, IReadOnlyList<string>> bowlsIn)
    {
        foreach (var pet in _state.Pets)
        {
            var bowls = pet.Phase == PetPhase.Home ? bowlsIn(pet.PlaceCode) : Array.Empty<string>();
            for (var i = 0; i < minutes; i++) Step(pet, bowls);
        }
    }

    public bool Adopt(PetKind kind, string placeCode, string name)
    {
        var pet = Get(kind);
        name = CleanName(name);
        if (pet.Phase != PetPhase.Stray || placeCode.Length == 0 || name.Length == 0) return false;
        pet.Name = name;
        pet.PlaceCode = placeCode;
        ComeHome(pet, 100, "");
        _output.Notice(pet, PetNotice.Adopted);
        return true;
    }

    public bool Settle(PetKind kind, string placeCode, string name)
    {
        var pet = Get(kind);
        name = CleanName(name);
        if (pet.Phase != PetPhase.Home || placeCode.Length == 0 || name.Length == 0) return false;
        pet.Name = name;
        pet.PlaceCode = placeCode;
        return true;
    }

    /// <param name="playerId">Empty: go home.</param>
    public bool Follow(PetKind kind, string playerId)
    {
        var pet = Get(kind);
        if (pet.Phase != PetPhase.Home) return false;
        pet.FollowId = playerId;
        return true;
    }

    /// <summary>By hand. False if it is not hungry: the food must not be used up.</summary>
    public bool Feed(PetKind kind)
    {
        var pet = Get(kind);
        if (pet.Phase != PetPhase.Home || pet.Food > RefusesAbove) return false;
        Eat(pet);
        return true;
    }

    /// <summary>A runaway is won back with food and follows whoever found it.</summary>
    public bool Lure(PetKind kind, string playerId)
    {
        var pet = Get(kind);
        if (pet.Phase != PetPhase.RunAway) return false;
        ComeHome(pet, PortionFood, playerId);
        _output.Notice(pet, PetNotice.Found);
        return true;
    }

    /// <summary>In one of the players' properties, not out for a walk: that is what brings luck.</summary>
    /// <param name="owned">Whether a property is theirs.</param>
    public bool SomebodyHome(Func<string, bool> owned) => _state.Pets.Any(p => p.Phase == PetPhase.Home && p.FollowId.Length == 0 && owned(p.PlaceCode));

    public int Portions(string bowlId) => _state.Bowls.TryGetValue(bowlId, out var portions) ? portions : 0;

    public bool Fill(string bowlId)
    {
        if (bowlId.Length == 0 || Portions(bowlId) + PortionsPerCan > BowlSize) return false;
        _state.Bowls[bowlId] = Portions(bowlId) + PortionsPerCan;
        return true;
    }

    public void ForgetBowl(string bowlId) => _state.Bowls.Remove(bowlId);

    /// <summary>Names travel over the network and into rich text.</summary>
    public static string CleanName(string? name)
    {
        var clean = new string((name ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim();
        return clean.Length > MaxName ? clean[..MaxName].Trim() : clean;
    }

    private void Step(Pet pet, IReadOnlyList<string> bowls)
    {
        // A runaway waits where it hides until somebody finds it.
        if (pet.Phase != PetPhase.Home) return;

        var before = pet.Food;
        pet.Food = Math.Max(0, before - 100.0 / (HoursToEmpty(pet.Kind) * 60));
        // Repeated subtraction leaves a crumb instead of zero.
        if (pet.Food < 1e-6) pet.Food = 0;
        // A cat that follows somebody goes home to eat only when it is really hungry.
        if (pet.Food < (pet.FollowId.Length == 0 ? EatsBelow : HungryBelow) && bowls.FirstOrDefault(b => Portions(b) > 0) is { } bowl)
        {
            _state.Bowls[bowl]--;
            pet.FollowId = "";
            Eat(pet);
            _output.Ate(pet, bowl);
            return;
        }
        if (before >= HungryBelow && pet.Food < HungryBelow) _output.Notice(pet, PetNotice.Hungry);
        if (before > 0 && pet.Food == 0) _output.Notice(pet, PetNotice.Weak);
        if (pet.Food > 0 || ++pet.EmptyMinutes < _rules.RunAwayHours * 60) return;
        pet.Phase = PetPhase.RunAway;
        pet.FollowId = "";
        pet.Spot = "";
        _output.Notice(pet, PetNotice.RanAway);
    }

    private static void Eat(Pet pet)
    {
        pet.Food = Math.Min(100, pet.Food + PortionFood);
        pet.EmptyMinutes = 0;
    }

    private static void ComeHome(Pet pet, double food, string followId)
    {
        pet.Phase = PetPhase.Home;
        pet.Food = food;
        pet.EmptyMinutes = 0;
        pet.Spot = "";
        pet.FollowId = followId;
    }
}
