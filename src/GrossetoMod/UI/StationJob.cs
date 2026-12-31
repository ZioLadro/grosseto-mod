using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppScheduleOne.ItemFramework;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>What is particular to one kind of station: what goes in, what the hands do, what comes out.</summary>
internal abstract class StationJob
{
    protected readonly MelonLogger.Instance Log;
    protected readonly Localizer Texts;

    protected StationJob(MelonLogger.Instance log, Localizer texts) => (Log, Texts) = (log, texts);

    /// <summary>Where the camera is while the slots are open, in the space of the model.</summary>
    public abstract (Vector3 From, Vector3 To) View { get; }
    public abstract StationSlots Open(Action begin);
    public abstract (string Hint, bool Ready) Check(StationSlots slots);

    /// <summary>The product that must exist before the work begins, or null.</summary>
    public virtual string? Needs(StationSlots slots) => null;
    public virtual bool Exists(StationSlots slots) => true;
    /// <summary>Makes sure that it exists, now or after the host's answer.</summary>
    public virtual void Prepare(StationSlots slots) { }

    public abstract StationTask Begin(Transform model, StationSlots slots);
    /// <summary>Takes what was used and puts the result in its place.</summary>
    public abstract void Complete(StationTask task, StationSlots slots);

    protected static bool Room(ItemSlot output, ItemInstance? item, int quantity) =>
        item != null && (output.ItemInstance == null || output.ItemInstance.CanStackWith(item, false) && output.Quantity + quantity <= item.StackLimit);
}

internal sealed class SieveJob : StationJob
{
    private readonly WeedScraps _scraps;
    private readonly int _swings;

    public SieveJob(MelonLogger.Instance log, Localizer texts, WeedScraps scraps, int swings) : base(log, texts) => (_scraps, _swings) = (scraps, swings);

    public override (Vector3 From, Vector3 To) View => (new Vector3(0f, 1.95f, 1f), new Vector3(0f, 0.95f, 0f));

    public override StationSlots Open(Action begin)
    {
        var slots = new StationSlots(Texts.Get("sieve.name"), Texts.Get("sieve.scraps"), null, Texts.Get("station.output"), Texts.Get("sieve.begin"), begin);
        GameApi.AcceptOnly(slots.First, WeedScraps.Id);
        return slots;
    }

    public override (string Hint, bool Ready) Check(StationSlots slots) =>
        slots.First.ItemInstance == null ? (Texts.Get("sieve.hint"), false)
        : Room(slots.Output, Sifted(slots, 1), SieveGame.MaxPerRun) ? (Texts.Get("station.ready"), true)
        : (Texts.Get("station.outputFull"), false);

    public override StationTask Begin(Transform model, StationSlots slots) => new SieveTask(model, Texts, _swings);

    public override void Complete(StationTask task, StationSlots slots)
    {
        var count = Math.Min(SieveGame.MaxPerRun, slots.First.Quantity);
        if (Sifted(slots, count) is not { } sifted) return;
        StationSlots.Take(slots.First, count);
        slots.Put(sifted);
        Log.Msg($"Sifted {count} scraps");
    }

    private ItemInstance? Sifted(StationSlots slots, int count) => _scraps.Create(WeedScraps.SiftedId, count, GameApi.QualityOf(slots.First.ItemInstance));
}

internal sealed class PressJob : StationJob
{
    private readonly HashProducts _products;
    private readonly int _seconds;
    private readonly Action<string> _prepare;

    public PressJob(MelonLogger.Instance log, Localizer texts, HashProducts products, int seconds, Action<string> prepare) : base(log, texts) =>
        (_products, _seconds, _prepare) = (products, seconds, prepare);

    public override (Vector3 From, Vector3 To) View => (new Vector3(0f, 1.95f, 1.35f), new Vector3(0f, 1.2f, 0f));

    public override StationSlots Open(Action begin)
    {
        var slots = new StationSlots(Texts.Get("press.name"), Texts.Get("press.weed"), Texts.Get("press.scraps"), Texts.Get("station.output"), Texts.Get("press.begin"), begin);
        GameApi.AcceptLooseWeed(slots.First);
        GameApi.AcceptOnly(slots.Second, WeedScraps.SiftedId);
        return slots;
    }

    public override (string Hint, bool Ready) Check(StationSlots slots)
    {
        var (first, second, output) = (slots.First, slots.Second, slots.Output);
        if (first.ItemInstance == null || second.ItemInstance == null) return (Texts.Get("press.hint"), false);
        if (first.Quantity < HashFormula.WeedPerCycle || second.Quantity < HashFormula.ScrapsPerCycle)
            return (Texts.Get("press.need", HashFormula.WeedPerCycle, HashFormula.ScrapsPerCycle), false);
        var quality = Quality(slots);
        var known = _products.Known(first.ItemInstance.ID);
        var example = known == null ? null : NewProducts.Create(known, 1, quality);
        return output.ItemInstance == null || example != null && Room(output, example, HashFormula.Pieces(quality, PressResult.Perfect))
            ? (Texts.Get("station.ready"), true)
            : (Texts.Get("station.outputFull"), false);
    }

    public override string? Needs(StationSlots slots) => slots.First.ItemInstance?.ID;
    public override bool Exists(StationSlots slots) => _products.Known(slots.First.ItemInstance.ID) != null;
    public override void Prepare(StationSlots slots) => _prepare(slots.First.ItemInstance.ID);
    public override StationTask Begin(Transform model, StationSlots slots) => new PressTask(model, Texts, _seconds, Quality(slots));

    public override void Complete(StationTask task, StationSlots slots)
    {
        var press = ((PressTask)task).Result;
        var quality = Quality(slots);
        var hash = _products.Known(slots.First.ItemInstance.ID);
        var pieces = HashFormula.Pieces(quality, press);
        var item = hash == null ? null : NewProducts.Create(hash, pieces, quality);
        if (item == null)
        {
            GameApi.Notify(Texts.Get("press.failed"));
            return;
        }
        StationSlots.Take(slots.First, HashFormula.WeedPerCycle);
        StationSlots.Take(slots.Second, HashFormula.ScrapsPerCycle);
        slots.Put(item);
        Log.Msg($"Pressed {pieces} x {hash!.Name}, quality {quality}, {press}");
    }

    private static int Quality(StationSlots slots)
    {
        static int[] Pieces(ItemSlot slot, int count) => Enumerable.Repeat(GameApi.QualityOf(slot.ItemInstance), count).ToArray();
        return HashFormula.Quality(Pieces(slots.First, HashFormula.WeedPerCycle), Pieces(slots.Second, HashFormula.ScrapsPerCycle));
    }
}
