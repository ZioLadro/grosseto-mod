using System.Globalization;
using GrossetoMod.Core.Casino;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>What the desktop shows one at a time.</summary>
internal interface ILaptopWindow
{
    void Update();
    void Close();
}

/// <summary>What the casino's games share: the window, the cloth, the panel with the name, the player's cash, the outcome.</summary>
internal abstract class CasinoWindow : ILaptopWindow
{
    public const float Width = 1640f, Height = 860f, TitleHeight = 44f;
    protected const float Inside = Height - TitleHeight;

    protected readonly CasinoPieces Pieces;
    protected readonly Localizer Texts;
    protected readonly Sfx Sfx;
    /// <summary>Everything under the title bar.</summary>
    protected readonly Transform Table;
    private readonly GameObject _root;
    private readonly TextMeshProUGUI _cash;
    private readonly Queue<(float Wait, Action Do)> _steps = new();
    private GameObject? _outcome;
    private float _nextStep;

    /// <param name="name">Of the game, for the texts.</param>
    protected CasinoWindow(Transform parent, float x, float y, string name, CasinoPieces pieces, Localizer texts, Sfx sfx, Action onClose, bool cloth = true)
    {
        (Pieces, Texts, Sfx) = (pieces, texts, sfx);
        (_root, Table) = Window(parent, x, y, texts.Get(name + ".title"), onClose);
        if (cloth)
        {
            // The part of the blackjack table without anything printed on it.
            var felt = Look.Picture("Cloth", Table, pieces.BlackjackCloth, new Rect(0.02f, 0.59f, 0.96f, 0.21f), 0f, 0f, Width, Inside);
            if (!felt.enabled) Ui.Box("Cloth", Table, Look.Hex(0x357548), 0f, 0f, Width, Inside);
        }
        const float wide = 280f, high = 236f;
        Look.Box("Name", Table, new Color(0f, 0f, 0f, 0.63f), 20f, 20f, wide, high);
        Look.Text(Table, texts.Get(name + ".title"), 20f, Color.white, 20f, 32f, wide, 28f);
        var about = Look.Text(Table, texts.Get(name + ".help"), 16f, Look.Grey, 36f, 68f, wide - 32f, high - 60f, TextAlignmentOptions.Top);
        about.enableWordWrapping = true;
        Look.Box("Cash", Table, new Color(0f, 0f, 0f, 0.63f), 20f, Inside - 84f, wide, 64f);
        Look.Text(Table, texts.Get("casino.cash"), 16f, Color.white, 38f, Inside - 84f, 120f, 64f, TextAlignmentOptions.Left);
        _cash = Look.Text(Table, "", 24f, Look.Money, 120f, Inside - 84f, wide - 118f, 64f, TextAlignmentOptions.Right);
    }

    /// <summary>A window of the old computers of the game.</summary>
    public static (GameObject Root, Transform Inside) Window(Transform parent, float x, float y, string title, Action onClose, float width = Width, float height = Height)
    {
        var root = Ui.Child("Window", parent, x, y, width, height);
        Look.Shade(root, 0f, 0f, width, height);
        Ui.Box("Back", root, Look.Panel, 0f, 0f, width, height);
        var bar = Ui.Box("Title", root, Look.Bar, 0f, 0f, width, TitleHeight).transform;
        Look.Text(bar, title, 20f, Color.white, 18f, 0f, width - 90f, TitleHeight, TextAlignmentOptions.Left);
        Look.Button(bar, "X", 18f, Look.Stop, width - 60f, 6f, 52f, TitleHeight - 12f, onClose, 6f);
        return (root.gameObject, Ui.Child("Inside", root, 0f, TitleHeight, width, height - TitleHeight));
    }

    /// <summary>True while cards or reels are moving.</summary>
    protected bool Busy => _steps.Count > 0;

    public virtual void Update()
    {
        _cash.text = Dollars(GameApi.Cash);
        while (_steps.Count > 0 && Time.unscaledTime >= _nextStep)
        {
            var step = _steps.Dequeue();
            step.Do();
            if (_steps.Count > 0) _nextStep = Time.unscaledTime + _steps.Peek().Wait;
        }
    }

    public virtual void Close() => UnityEngine.Object.Destroy(_root);

    /// <summary>One after the other, each so many seconds after the one before.</summary>
    protected void Then(float wait, Action act)
    {
        if (_steps.Count == 0) _nextStep = Time.unscaledTime + wait;
        _steps.Enqueue((wait, act));
    }

    /// <summary>The words over the table at the end of a round, like those of the casino.</summary>
    protected void ShowOutcome(string text, Color color, int paid, float y)
    {
        HideOutcome();
        var strip = Ui.Box("Outcome", Table, new Color(0f, 0f, 0f, 0.63f), 0f, y, Width, 130f);
        _outcome = strip.gameObject;
        strip.raycastTarget = false;
        Look.Outline(Look.Text(strip.transform, text.ToUpperInvariant(), 34f, color, 0f, paid > 0 ? 8f : 0f, Width, paid > 0 ? 50f : 130f, font: Look.Slanted));
        if (paid > 0) Look.Outline(Look.Text(strip.transform, Dollars(paid), 56f, Look.Money, 0f, 54f, Width, 70f, font: Look.Slanted));
    }

    protected void HideOutcome()
    {
        if (_outcome != null) UnityEngine.Object.Destroy(_outcome);
        _outcome = null;
    }

    protected static string Dollars(double amount) => "$" + Math.Floor(amount).ToString("#,0", CultureInfo.InvariantCulture);
}

/// <summary>The casino's panel for choosing the bet.</summary>
internal sealed class BetPanel
{
    private const float Width = 505f, Height = 240f;
    private readonly GameObject _root;
    private readonly TextMeshProUGUI _amount;
    private readonly Button _play;
    private int _shown = -1;

    public BetPanel(Transform table, Localizer texts, float y, Action onPlay)
    {
        _root = Ui.Child("Bet", table, (CasinoWindow.Width - Width) / 2f, y, Width, Height).gameObject;
        var t = _root.transform;
        Look.Shade(t, 0f, 0f, Width, Height);
        Look.Box("Panel", t, new Color(0f, 0f, 0f, 0.78f), 0f, 0f, Width, Height);
        Look.Text(t, texts.Get("casino.chooseBet"), 18f, Color.white, 0f, 18f, Width, 40f, font: Look.Slanted);
        _amount = Look.Text(t, "", 30f, Look.Money, 0f, 62f, Width, 44f);
        Look.Slider(t, Deck.MostBet / Deck.BetStep, 60f, 126f, Width - 120f, v => Bet = v * Deck.BetStep);
        _play = Look.Button(t, texts.Get("casino.play"), 18f, Look.Red, (Width - 210f) / 2f, 176f, 210f, 40f, onPlay).Button;
    }

    public int Bet { get; private set; } = Deck.LeastBet;

    public bool Visible { get => _root.activeSelf; set => _root.SetActive(value); }

    public void Update()
    {
        var enough = GameApi.Cash >= Bet;
        _play.interactable = enough;
        _amount.color = enough ? Look.Money : Look.NoMoney;
        if (_shown == Bet) return;
        _shown = Bet;
        _amount.text = "$" + Bet.ToString("#,0", CultureInfo.InvariantCulture);
    }
}
