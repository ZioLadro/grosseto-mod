using System.Globalization;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Poker;
using GrossetoMod.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>The poker window. Rules and money live in <see cref="VideoPokerGame"/>; this only shows them.</summary>
internal sealed class VideoPokerView
{
    public const float Width = 1640f;
    public const float Height = 860f;
    private const float RevealDelay = 0.14f;
    private const float RevealStep = 0.09f;

    private static readonly Color Selected = new(0.75f, 0.5f, 0.1f);
    private static readonly Color Normal = new(0.2f, 0.24f, 0.32f);
    private static readonly Color Gold = new(1f, 0.85f, 0.25f);
    private static readonly Color Pale = new(0.88f, 0.9f, 0.94f);
    private static readonly Color Column = new(0.42f, 0.12f, 0.14f);
    private static readonly Key[] HoldKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
    private static readonly HandRank[] Paying = Enum.GetValues<HandRank>().Where(r => r != HandRank.Nothing).Reverse().ToArray();

    private readonly GameObject _root;
    private readonly Localizer _texts;
    private readonly Sfx _sfx;
    private readonly VideoPokerGame _game = new(GameApi.TryTakeCash, GameApi.GiveCash);
    private readonly CardView[] _cards = new CardView[5];
    private readonly Image[] _columns = new Image[PayTable.MaxCoins];
    private readonly Dictionary<HandRank, Text[]> _rows = new();
    private readonly Dictionary<int, Image> _valueButtons = new();
    private readonly Text _message, _cash, _bet, _dealLabel;
    private int _coins = 1;
    private int _coinValue = PayTable.CoinValues[0];
    private int _held;
    private int _won;
    private bool _resultPending;

    public VideoPokerView(Transform parent, float x, float y, Localizer texts, Sfx sfx, Action onClose)
    {
        _texts = texts;
        _sfx = sfx;
        var window = Ui.Box("VideoPoker", parent, new Color(0.05f, 0.09f, 0.2f), x, y, Width, Height);
        _root = window.gameObject;
        var t = window.transform;

        var title = Ui.Box("Title", t, new Color(0.12f, 0.14f, 0.19f), 0f, 0f, Width, 44f);
        Ui.Label(title.transform, texts.Get("poker.title"), 22, Pale, 16f, 0f, 800f, 44f, TextAnchor.MiddleLeft);
        Ui.Button(title.transform, "X", 22, new Color(0.65f, 0.16f, 0.16f), Width - 56f, 0f, 56f, 44f, onClose);

        const float tableX = 30f, tableY = 60f, rowHeight = 28f, nameWidth = 480f, columnWidth = 220f;
        for (var c = 0; c < _columns.Length; c++)
            _columns[c] = Ui.Box("Column", t, Column, tableX + nameWidth + c * columnWidth, tableY, columnWidth, Paying.Length * rowHeight);
        for (var r = 0; r < Paying.Length; r++)
        {
            var rowY = tableY + r * rowHeight;
            var row = new Text[PayTable.MaxCoins + 1];
            row[0] = Ui.Label(t, texts.Get("hand." + Paying[r]), 21, Gold, tableX + 10f, rowY, nameWidth, rowHeight, TextAnchor.MiddleLeft);
            for (var c = 1; c <= PayTable.MaxCoins; c++)
                row[c] = Ui.Label(t, (PayTable.PerCoin(Paying[r], c) * c).ToString(), 21, Gold,
                    tableX + nameWidth + (c - 1) * columnWidth, rowY, columnWidth - 24f, rowHeight, TextAnchor.MiddleRight);
            _rows[Paying[r]] = row;
        }

        _message = Ui.Label(t, texts.Get("poker.start"), 30, Pale, 0f, 318f, Width, 44f, style: FontStyle.Bold);
        for (var i = 0; i < 5; i++)
        {
            var index = i;
            _cards[i] = new CardView(t, 260f + i * (CardView.Width + 30f), 402f, texts.Get("poker.held"), () => ToggleHold(index));
        }

        const float buttonY = 700f, buttonHeight = 66f;
        for (var i = 0; i < PayTable.CoinValues.Count; i++)
        {
            var value = PayTable.CoinValues[i];
            _valueButtons[value] = Ui.Button(t, "$" + value, 26, Normal, 260f + i * 120f, buttonY, 110f, buttonHeight, () => SetCoinValue(value)).box;
        }
        Ui.Button(t, texts.Get("poker.betOne"), 24, Normal, 640f, buttonY, 200f, buttonHeight, () => SetCoins(_coins % PayTable.MaxCoins + 1));
        Ui.Button(t, texts.Get("poker.betMax"), 24, Normal, 850f, buttonY, 200f, buttonHeight, () => SetCoins(PayTable.MaxCoins));
        _dealLabel = Ui.Button(t, "", 28, new Color(0.13f, 0.5f, 0.28f), 1080f, buttonY, 300f, buttonHeight, DealOrDraw).label;

        _cash = Ui.Label(t, "", 26, Pale, 260f, 776f, 560f, 36f, TextAnchor.MiddleLeft);
        _bet = Ui.Label(t, "", 26, Pale, 820f, 776f, 560f, 36f, TextAnchor.MiddleRight);
        Ui.Label(t, texts.Get("poker.help"), 18, new Color(0.6f, 0.65f, 0.75f), 0f, 818f, Width, 30f);
        RefreshBet();
    }

    public void Update()
    {
        var now = Time.unscaledTime;
        foreach (var card in _cards)
            if (card.Update(now)) _sfx.Card();
        _cash.text = _texts.Get("poker.cash", Dollars(GameApi.Cash));

        if (_cards.Any(c => c.Revealing)) return;
        if (_resultPending) ShowResult();
        for (var i = 0; i < HoldKeys.Length; i++)
            if (GameApi.KeyPressed(HoldKeys[i])) ToggleHold(i);
        if (GameApi.KeyPressed(Key.Space)) DealOrDraw();
    }

    /// <summary>Leaving during a hand loses the bet, which was already taken.</summary>
    public void Close()
    {
        _game.Abandon();
        UnityEngine.Object.Destroy(_root);
    }

    private void DealOrDraw()
    {
        if (_cards.Any(c => c.Revealing) || _resultPending) return;
        var start = Time.unscaledTime + RevealDelay;
        if (!_game.HandInProgress)
        {
            if (!_game.Deal(_coins, _coinValue))
            {
                SetMessage(_texts.Get("poker.noMoney"), Gold);
                return;
            }
            _held = 0;
            Highlight(HandRank.Nothing);
            SetMessage(_texts.Get("poker.choose"), Pale);
            for (var i = 0; i < 5; i++)
            {
                _cards[i].SetHeld(false);
                _cards[i].Show(_game.Hand[i], start + i * RevealStep);
            }
        }
        else
        {
            _won = _game.Draw(_held);
            _resultPending = true;
            SetMessage("", Pale);
            var changed = 0;
            for (var i = 0; i < 5; i++)
                if ((_held & (1 << i)) == 0) _cards[i].Show(_game.Hand[i], start + changed++ * RevealStep);
        }
        RefreshBet();
    }

    private void ShowResult()
    {
        _resultPending = false;
        if (_won > 0)
        {
            Highlight(_game.Rank);
            SetMessage(_texts.Get("poker.won", _texts.Get("hand." + _game.Rank), Dollars(_won)), Gold);
            _sfx.Win();
        }
        else
        {
            SetMessage(_texts.Get("poker.lost"), Pale);
            _sfx.Lose();
        }
    }

    private void ToggleHold(int index)
    {
        if (!_game.HandInProgress || _cards.Any(c => c.Revealing)) return;
        _held ^= 1 << index;
        _cards[index].SetHeld((_held & (1 << index)) != 0);
        _sfx.Hold();
    }

    private void SetCoins(int coins)
    {
        if (_game.HandInProgress) return;
        _coins = coins;
        _sfx.Hold();
        RefreshBet();
    }

    private void SetCoinValue(int value)
    {
        if (_game.HandInProgress) return;
        _coinValue = value;
        _sfx.Hold();
        RefreshBet();
    }

    private void RefreshBet()
    {
        for (var c = 0; c < _columns.Length; c++) _columns[c].enabled = c == _coins - 1;
        foreach (var (value, box) in _valueButtons) box.color = value == _coinValue ? Selected : Normal;
        _bet.text = _texts.Get("poker.bet", _coins, _coinValue, _coins * _coinValue);
        _dealLabel.text = _texts.Get(_game.HandInProgress ? "poker.draw" : "poker.deal");
    }

    private void Highlight(HandRank winner)
    {
        foreach (var (rank, row) in _rows)
        foreach (var cell in row)
            cell.color = rank == winner ? Color.white : Gold;
    }

    private void SetMessage(string text, Color color)
    {
        _message.text = text;
        _message.color = color;
    }

    private static string Dollars(double amount) => Math.Floor(amount).ToString("#,0", CultureInfo.InvariantCulture);
}
