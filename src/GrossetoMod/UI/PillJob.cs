using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Pills;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>The pill press: base, one ingredient of the game if one likes, and the look to choose.</summary>
internal sealed class PillJob : StationJob
{
    private const float Cell = 72f, Gap = 10f, Pad = 20f, Head = 34f;

    private readonly PillProducts _products;
    private readonly Action<PillLook, string> _prepare;
    private readonly List<(Image Box, Image Icon, Func<PillLook> Look)> _cells = new();
    /// <summary>The last choice stays for the next time.</summary>
    private PillLook _look = PillLook.First;

    public PillJob(MelonLogger.Instance log, Localizer texts, PillProducts products, Action<PillLook, string> prepare) : base(log, texts) => (_products, _prepare) = (products, prepare);

    public override (Vector3 From, Vector3 To) View => (new Vector3(0f, 1.95f, 1.35f), new Vector3(0f, 1.2f, 0f));

    public override StationSlots Open(Action begin)
    {
        var slots = new StationSlots(Texts.Get("pillpress.name"), Texts.Get("pillpress.base"), Texts.Get("pillpress.extra"), Texts.Get("station.output"), Texts.Get("pillpress.begin"), begin);
        GameApi.AcceptOnly(slots.First, BaseGrade.Ids(DrugBase.Pills));
        slots.Second.AddFilter(new Il2CppScheduleOne.ItemFramework.ItemFilter_MixingIngredient());
        Chooser(slots.Panel);
        return slots;
    }

    private void Chooser(Transform window)
    {
        Look.Prepare();
        _cells.Clear();
        var width = 2f * Pad + 6f * Cell + 5f * Gap;
        var height = 2f * Pad + 2f * (Head + Cell) + Gap;
        var area = Ui.Child("GrossetoLooks", window, 0f, 0f, width, height);
        area.anchorMin = area.anchorMax = area.pivot = new Vector2(0f, 0.5f);
        area.anchoredPosition = new Vector2(60f, -60f);
        Look.Box("Panel", area, Look.Hex(0x262626, 0.85f), 0f, 0f, width, height);
        Row(area, "pillpress.color", Pad, PillLook.Colors, c => _look with { Color = c });
        Row(area, "pillpress.stamp", Pad + Head + Cell + Gap, PillLook.Stamps, s => _look with { Stamp = s });
        Paint();
    }

    private void Row(Transform area, string title, float y, IReadOnlyList<string> names, Func<string, PillLook> with)
    {
        Look.Text(area, Texts.Get(title), 22f, Color.white, Pad, y - 4f, 300f, Head, Il2CppTMPro.TextAlignmentOptions.Left);
        for (var i = 0; i < names.Count; i++)
        {
            var name = names[i];
            var box = Look.Box("Cell", area, Color.white, Pad + i * (Cell + Gap), y + Head, Cell, Cell, 10f);
            Ui.MakeClickable(box, () =>
            {
                _look = with(name);
                Paint();
            });
            var icon = Ui.Box("Icon", box.transform, Color.white, 6f, 6f, Cell - 12f, Cell - 12f);
            icon.raycastTarget = false;
            _cells.Add((box, icon, () => with(name)));
        }
    }

    /// <summary>Every button shows the pill one would get.</summary>
    private void Paint()
    {
        foreach (var (box, icon, look) in _cells)
        {
            box.color = look() == _look ? Look.Chosen : Look.Hex(0x4C4C4B);
            icon.sprite = PillProducts.Icon(look());
        }
    }

    public override (string Hint, bool Ready) Check(StationSlots slots)
    {
        if (slots.First.ItemInstance == null) return (Texts.Get("pillpress.hint"), false);
        if (slots.First.Quantity < PillFormula.BasePerCycle) return (Texts.Get("pillpress.need", PillFormula.BasePerCycle), false);
        if (!_products.CanTake(Extra(slots))) return (Texts.Get("pillpress.badExtra"), false);
        if (slots.Output.ItemInstance == null) return (Texts.Get("station.ready"), true);
        // Without knowing how well it will go: the result must be taken away, unless it is a pill like the ones to come.
        var known = PillProducts.Known(_look, Extra(slots));
        return known != null && Enum.GetValues<Core.Hash.PressResult>().All(r => Room(slots.Output, NewProducts.Create(known, 1, PillFormula.Quality(r, Grade(slots))), PillFormula.PillsPerCycle))
            ? (Texts.Get("station.ready"), true) : (Texts.Get("station.outputFull"), false);
    }

    private static int Grade(StationSlots slots) => BaseGrade.Of(DrugBase.Pills, slots.First.ItemInstance?.ID ?? "") ?? BaseGrade.Standard;

    private static string Extra(StationSlots slots) => slots.Second.ItemInstance?.ID ?? "";

    public override string? Needs(StationSlots slots) => PillId.For(_look, Extra(slots));
    public override bool Exists(StationSlots slots) => PillProducts.Known(_look, Extra(slots)) != null;
    public override void Prepare(StationSlots slots) => _prepare(_look, Extra(slots));
    public override StationTask Begin(Transform model, StationSlots slots) => new PillTask(model, Texts, _look);

    public override void Complete(StationTask task, StationSlots slots)
    {
        var press = ((PillTask)task).Result;
        var extra = Extra(slots);
        var quality = PillFormula.Quality(press, Grade(slots));
        var product = PillProducts.Known(_look, extra);
        var pills = product == null ? null : NewProducts.Create(product, PillFormula.PillsPerCycle, quality);
        if (pills == null)
        {
            GameApi.Notify(Texts.Get("press.failed"));
            return;
        }
        StationSlots.Take(slots.First, PillFormula.BasePerCycle);
        if (extra.Length > 0) StationSlots.Take(slots.Second, PillFormula.IngredientsPerCycle);
        slots.Put(pills);
        Log.Msg($"Pressed {PillFormula.PillsPerCycle} x {product!.Name}, quality {quality}, {press}");
    }
}
