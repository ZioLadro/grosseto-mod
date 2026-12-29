using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Sting;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>What the police took and what was wrong in the message.</summary>
internal sealed class RaidReportScreen
{
    private const int MaxGoods = 6;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PlayerControl _control;
    private GameObject? _root;
    private Action? _onRead;
    private bool _closeRequested;

    public RaidReportScreen(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
        _control = new PlayerControl(() => _closeRequested = true);
    }

    public bool IsOpen => _root != null;

    /// <summary>Does nothing while another screen is open: try again later.</summary>
    /// <param name="onRead">Only when the player closes it.</param>
    public void TryOpen(RaidReport report, Action onRead)
    {
        if (_root != null || GameApi.PlayerIncapacitated || !_control.TryTake()) return;
        _closeRequested = false;
        _onRead = onRead;
        try
        {
            Build(report);
        }
        catch (Exception e)
        {
            _log.Error($"The raid report could not open: {e}");
            Close();
            onRead();
        }
    }

    public void Update()
    {
        if (_root == null) return;
        if (_closeRequested)
        {
            var read = _onRead;
            Close();
            read?.Invoke();
        }
        else if (GameApi.PlayerIncapacitated) Close();
        else _control.KeepMouseFree();
    }

    public void Close()
    {
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _onRead = null;
        _control.Release();
    }

    private void Build(RaidReport report)
    {
        const float width = 1100f, height = 720f, half = width / 2f;
        var pale = new Color(0.88f, 0.9f, 0.94f);
        var red = new Color(1f, 0.55f, 0.5f);
        _root = Ui.Canvas("GrossetoRaidReportUI");
        Ui.Fill("Backdrop", _root.transform, new Color(0f, 0f, 0f, 0.6f));
        var window = Ui.Centered("Window", _root.transform, new Color(0.1f, 0.12f, 0.16f), width, height).transform;
        Ui.Label(window, _texts.Get("raid.title", report.PlaceName), 34, Color.white, 0f, 20f, width, 50f, style: FontStyle.Bold);

        var lost = new List<string>();
        if (report.Cash > 0) lost.Add(_texts.Get("raid.cash", report.Cash));
        lost.AddRange(report.Goods.Take(MaxGoods).Select(g => _texts.Get("raid.goods", g.Units, g.Name)));
        if (report.Goods.Count > MaxGoods) lost.Add(_texts.Get("raid.more", report.Goods.Count - MaxGoods));
        if (lost.Count == 0) lost.Add(_texts.Get("raid.nothing"));
        var clues = report.Clues.Select(c => _texts.Get("clue." + c)).ToList();
        if (clues.Count == 0) clues.Add(_texts.Get("raid.noClues"));
        Column(window, _texts.Get("raid.lost"), lost, 40f, half - 60f, red);
        Column(window, _texts.Get("raid.clues"), clues, half + 20f, half - 60f, pale);

        if (report.Messages.Count > 0)
        {
            var quote = Ui.Label(window, "\"" + string.Join("\"\n\"", report.Messages) + "\"", 19, new Color(0.7f, 0.75f, 0.82f),
                40f, 440f, width - 80f, 170f, TextAnchor.UpperLeft, FontStyle.Italic);
            quote.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Long messages get smaller instead of running over the button.
            quote.verticalOverflow = VerticalWrapMode.Truncate;
            quote.resizeTextForBestFit = true;
            quote.resizeTextMinSize = 12;
            quote.resizeTextMaxSize = 19;
        }
        Ui.Button(window, _texts.Get("raid.close"), 24, new Color(0.2f, 0.24f, 0.32f), half - 130f, 630f, 260f, 65f, () => _closeRequested = true);
    }

    private static void Column(Transform window, string title, List<string> rows, float x, float width, Color color)
    {
        Ui.Label(window, title, 24, Color.white, x, 95f, width, 36f, TextAnchor.MiddleLeft, FontStyle.Bold);
        for (var i = 0; i < rows.Count; i++) Ui.Label(window, rows[i], 22, color, x, 140f + i * 34f, width, 32f, TextAnchor.MiddleLeft);
    }
}
