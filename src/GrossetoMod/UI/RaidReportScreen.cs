using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Sting;
using GrossetoMod.Game;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>What the police took, and what was wrong in the message or drew them there.</summary>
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
        Look.Prepare();
        _root = Ui.Canvas("GrossetoRaidReportUI");
        Ui.Fill("Backdrop", _root.transform, new Color(0f, 0f, 0f, 0.6f));
        var middle = Ui.Centered("Middle", _root.transform, Color.clear, width, height).transform;
        var window = CasinoWindow.Window(middle, 0f, 0f, _texts.Get("raid.title", report.PlaceName), () => _closeRequested = true, width, height).Inside;

        var lost = new List<string>();
        if (report.Cash > 0) lost.Add(_texts.Get("raid.cash", report.Cash));
        lost.AddRange(report.Goods.Take(MaxGoods).Select(g => _texts.Get("raid.goods", g.Units, g.Name)));
        if (report.Goods.Count > MaxGoods) lost.Add(_texts.Get("raid.more", report.Goods.Count - MaxGoods));
        var spared = lost.Count == 0;
        if (spared) lost.Add(_texts.Get("raid.nothing"));
        var clues = report.Clues.Select(c => _texts.Get("clue." + c)).ToList();
        if (clues.Count == 0) clues.Add(_texts.Get("raid.noClues"));
        Column(window, _texts.Get("raid.lost"), lost, 24f, spared ? Look.Money : Look.Lost);
        // Nobody wrote: the place had been noticed.
        if (report.Causes.Count > 0) clues = report.Causes.Select(c => _texts.Get("attention.cause." + c)).ToList();
        Column(window, _texts.Get(report.Causes.Count > 0 ? "raid.causes" : "raid.clues"), clues, half + 12f, Color.white);

        if (report.Messages.Count > 0)
        {
            Look.Box("Messages", window, Look.Line, 24f, 392f, width - 48f, 180f).raycastTarget = false;
            // Long messages get smaller instead of running over the button.
            var quote = Look.Text(window, "\"" + string.Join("\"\n\"", report.Messages) + "\"", 24f, Look.Pale, 44f, 402f, width - 88f, 160f, TextAlignmentOptions.TopLeft);
            quote.enableWordWrapping = true;
            quote.enableAutoSizing = true;
            quote.fontSizeMin = 13f;
            quote.fontSizeMax = 24f;
        }
        Look.Button(window, _texts.Get("raid.close"), 28f, Look.Blue, half - 130f, 592f, 260f, 64f, () => _closeRequested = true);
    }

    private static void Column(Transform window, string title, List<string> rows, float x, Color color)
    {
        const float width = 514f;
        Look.Box("Column", window, Look.Desk, x, 24f, width, 350f).raycastTarget = false;
        Look.Text(window, title, 27f, Color.white, x + 20f, 34f, width - 40f, 40f, TextAlignmentOptions.Left, Look.Bold);
        for (var i = 0; i < rows.Count; i++) Look.Text(window, rows[i], 23f, color, x + 20f, 84f + i * 36f, width - 40f, 34f, TextAlignmentOptions.Left);
    }
}
