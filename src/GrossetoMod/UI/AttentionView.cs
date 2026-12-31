using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Game;
using Il2CppTMPro;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>The window about the police: one row for each place in Grosseto. Looks like the programs on the game's old computers.</summary>
internal sealed class AttentionView : ILaptopWindow
{
    private const float Width = CasinoWindow.Width, Margin = 30f, RowsY = 84f, RowsHeight = 668f, HighestRow = 100f, BarX = 440f, BarWidth = 760f, BarHeight = 24f;

    private readonly GameObject _root;
    private readonly Transform _inside;
    private readonly Localizer _texts;
    private readonly Func<AttentionNews?> _news;
    private readonly Action _onClose;
    private GameObject? _rows;
    private string? _shown;

    public AttentionView(Transform parent, float x, float y, Localizer texts, Func<AttentionNews?> news, Action onClose)
    {
        (_texts, _news, _onClose) = (texts, news, onClose);
        (_root, _inside) = CasinoWindow.Window(parent, x, y, texts.Get("attention.title"), onClose);
        Ui.Box("Back", _inside, Look.Desk, 0f, 0f, Width, CasinoWindow.Height - CasinoWindow.TitleHeight);
        Look.Text(_inside, texts.Get("attention.intro", AttentionDesk.DropPerDay), 20f, Color.white, Margin, 22f, Width - 2f * Margin, 40f, TextAlignmentOptions.Left);
        Look.Box("List", _inside, Look.Panel, Margin, RowsY, Width - 2f * Margin, RowsHeight, 14f);
        Look.Text(_inside, texts.Get("attention.help", AttentionDesk.WatchedFrom, AttentionDesk.RaidFrom, AttentionDesk.DaysBetweenRaids), 17f, Look.Pale, 0f, 766f, Width, 34f);
    }

    public void Update()
    {
        if (_news() is not { } news)
        {
            _onClose();
            return;
        }
        // Drawn again only when something is different: a new day changes "today" too.
        var today = GameClock.DayOf(GameApi.Minute);
        var key = today + string.Concat(news.Places.Select(p => $"|{p.Name};{p.Level};" + string.Join(",", p.Signs.Select(s => $"{s.Cause}{s.Minute}"))));
        if (key == _shown) return;
        _shown = key;
        if (_rows != null) UnityEngine.Object.Destroy(_rows);
        var rows = Ui.Child("Rows", _inside, 0f, RowsY + 4f, Width, RowsHeight - 8f);
        _rows = rows.gameObject;
        if (news.Places.Count == 0) Look.Text(rows, _texts.Get("attention.none"), 24f, Look.Pale, 0f, 0f, Width, RowsHeight);
        var high = Math.Min(HighestRow, (RowsHeight - 8f) / Math.Max(1, news.Places.Count));
        for (var i = 0; i < news.Places.Count; i++) Row(rows, news.Places[i], i * high, today);
    }

    public void Close() => UnityEngine.Object.Destroy(_root);

    private void Row(Transform rows, PlaceNews place, float y, int today)
    {
        var band = AttentionDesk.BandOf(place.Level);
        var color = band switch { Band.Quiet => Look.Money, Band.Watched => Look.Orange, _ => Look.Hex(0xFF6464) };
        if (y > 0f) Ui.Box("Line", rows, Look.Line, Margin + 14f, y, Width - 2f * Margin - 28f, 2f);
        Look.Text(rows, place.Name, 24f, Color.white, Margin + 24f, y + 10f, BarX - Margin - 40f, 34f, TextAlignmentOptions.Left);
        Look.Box("Bar", rows, Look.Hex(0x28323C), BarX, y + 15f, BarWidth, BarHeight, 8f);
        if (place.Level > 0) Look.Box("Level", rows, color, BarX, y + 15f, Math.Max(16f, BarWidth * place.Level / AttentionDesk.Most), BarHeight, 8f);
        foreach (var mark in new[] { AttentionDesk.WatchedFrom, AttentionDesk.RaidFrom })
            Ui.Box("Mark", rows, Look.Mist, BarX + BarWidth * mark / AttentionDesk.Most - 1f, y + 10f, 3f, BarHeight + 10f);
        Look.Text(rows, place.Level.ToString(), 24f, Color.white, BarX + BarWidth + 16f, y + 10f, 70f, 34f, TextAlignmentOptions.Left);
        Look.Text(rows, _texts.Get("attention.band." + band), 20f, color, BarX + BarWidth + 86f, y + 10f, 300f, 34f, TextAlignmentOptions.Left, Look.Slanted);
        var signs = place.Signs.Select(s => _texts.Get("attention.sign", _texts.Get("attention.cause." + s.Cause), When(today - GameClock.DayOf(s.Minute)), GameClock.Format(s.Minute))).ToList();
        Look.Text(rows, signs.Count == 0 ? _texts.Get("attention.noSigns") : _texts.Get("attention.signs", string.Join("  ·  ", signs)), 17f, Look.Mist, BarX, y + 48f, Width - BarX - Margin, 28f, TextAlignmentOptions.Left);
    }

    private string When(int days) => days <= 0 ? _texts.Get("attention.today") : days == 1 ? _texts.Get("attention.yesterday") : _texts.Get("attention.daysAgo", days);
}
