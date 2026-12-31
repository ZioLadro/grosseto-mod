using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Poker;
using GrossetoMod.Game;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>The poker window. Rules and money live in <see cref="VideoPokerGame"/>; this only shows them.</summary>
internal sealed class VideoPokerView : CasinoWindow
{
    private const float RevealDelay = 0.14f, RevealStep = 0.09f, CardsX = 352f, CardsStep = 193f, CardsY = 336f;
    private static readonly Key[] HoldKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
    private static readonly HandRank[] Paying = Enum.GetValues<HandRank>().Where(r => r != HandRank.Nothing).Reverse().ToArray();

    private readonly VideoPokerGame _game = new(GameApi.TryTakeCash, GameApi.GiveCash);
    private readonly CardView[] _cards = new CardView[5];
    private readonly TextMeshProUGUI[] _heldLabels = new TextMeshProUGUI[5];
    private readonly Image[] _columns = new Image[PayTable.MaxCoins];
    private readonly Dictionary<HandRank, TextMeshProUGUI[]> _rows = new();
    private readonly Dictionary<int, Button> _valueButtons = new();
    private readonly TextMeshProUGUI _message, _bet, _dealLabel;
    private int _coins = 1;
    private int _coinValue = PayTable.CoinValues[0];
    private int _held;
    private int _won;
    private bool _resultPending;

    public VideoPokerView(Transform parent, float x, float y, CasinoPieces pieces, Localizer texts, Sfx sfx, Action onClose)
        : base(parent, x, y, "poker", pieces, texts, sfx, onClose)
    {
        const float tableX = 320f, tableY = 20f, tableWide = 1300f, rowHeight = 25f, nameWidth = 400f, columnWidth = 178f;
        Look.Box("Prizes", Table, new Color(0f, 0f, 0f, 0.63f), tableX, tableY, tableWide, Paying.Length * rowHeight + 11f);
        for (var c = 0; c < _columns.Length; c++)
            _columns[c] = Look.Box("Column", Table, Look.Red, tableX + nameWidth + c * columnWidth, tableY + 4f, columnWidth - 4f, Paying.Length * rowHeight + 3f, 8f);
        for (var r = 0; r < Paying.Length; r++)
        {
            var rowY = tableY + 5f + r * rowHeight;
            var row = new TextMeshProUGUI[PayTable.MaxCoins + 1];
            row[0] = Look.Text(Table, texts.Get("hand." + Paying[r]), 18f, Look.Gold, tableX + 20f, rowY, nameWidth, rowHeight, TextAlignmentOptions.Left);
            for (var c = 1; c <= PayTable.MaxCoins; c++)
                row[c] = Look.Text(Table, (PayTable.PerCoin(Paying[r], c) * c).ToString(), 18f, Look.Gold,
                    tableX + nameWidth + (c - 1) * columnWidth, rowY, columnWidth - 28f, rowHeight, TextAlignmentOptions.Right);
            _rows[Paying[r]] = row;
        }

        for (var i = 0; i < 5; i++)
        {
            var index = i;
            _heldLabels[i] = Look.Text(Table, texts.Get("poker.held"), 20f, Look.Chosen, CardsX + i * CardsStep, CardsY - 34f, CardView.Width, 30f, font: Look.Slanted);
            _cards[i] = new CardView(Table, pieces, CardsX + i * CardsStep, CardsY, () => ToggleHold(index));
            SetHeld(i, false);
        }
        _message = Look.Outline(Look.Text(Table, texts.Get("poker.start"), 32f, Color.white, 0f, 578f, Width, 50f, font: Look.Slanted));

        const float panelX = 320f, panelY = 640f, panelWide = 1000f, buttonY = panelY + 62f, buttonHeight = 60f;
        Look.Shade(Table, panelX, panelY, panelWide, 146f);
        Look.Box("Panel", Table, new Color(0f, 0f, 0f, 0.78f), panelX, panelY, panelWide, 146f);
        _bet = Look.Text(Table, "", 24f, Look.Money, panelX, panelY + 10f, panelWide, 44f);
        for (var i = 0; i < PayTable.CoinValues.Count; i++)
        {
            var value = PayTable.CoinValues[i];
            _valueButtons[value] = Look.Button(Table, "$" + value, 20f, Look.Dark, panelX + 20f + i * 100f, buttonY, 90f, buttonHeight, () => SetCoinValue(value)).Button;
        }
        Look.Button(Table, texts.Get("poker.betOne"), 18f, Look.Dark, panelX + 336f, buttonY, 180f, buttonHeight, () => SetCoins(_coins % PayTable.MaxCoins + 1));
        Look.Button(Table, texts.Get("poker.betMax"), 18f, Look.Dark, panelX + 526f, buttonY, 180f, buttonHeight, () => SetCoins(PayTable.MaxCoins));
        _dealLabel = Look.Button(Table, "", 20f, Look.Red, panelX + 730f, buttonY, 250f, buttonHeight, DealOrDraw).Label;
        RefreshBet();
    }

    public override void Update()
    {
        base.Update();
        foreach (var card in _cards)
            if (card.Update(Time.unscaledTime)) Sfx.Play(Pieces.Flip, Sfx.Card);

        if (_cards.Any(c => c.Revealing)) return;
        if (_resultPending) ShowResult();
        for (var i = 0; i < HoldKeys.Length; i++)
            if (GameApi.KeyPressed(HoldKeys[i])) ToggleHold(i);
        if (GameApi.KeyPressed(Key.Space)) DealOrDraw();
    }

    /// <summary>Leaving during a hand loses the bet, which was already taken.</summary>
    public override void Close()
    {
        _game.Abandon();
        base.Close();
    }

    private void DealOrDraw()
    {
        if (_cards.Any(c => c.Revealing) || _resultPending) return;
        var start = Time.unscaledTime + RevealDelay;
        if (!_game.HandInProgress)
        {
            if (!_game.Deal(_coins, _coinValue))
            {
                SetMessage(Texts.Get("poker.noMoney"), Look.NoMoney);
                return;
            }
            _held = 0;
            Highlight(HandRank.Nothing);
            SetMessage(Texts.Get("poker.choose"), Color.white);
            for (var i = 0; i < 5; i++)
            {
                SetHeld(i, false);
                _cards[i].Show(_game.Hand[i], start + i * RevealStep);
            }
        }
        else
        {
            _won = _game.Draw(_held);
            _resultPending = true;
            SetMessage("", Color.white);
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
            SetMessage(Texts.Get("poker.won", Texts.Get("hand." + _game.Rank), Dollars(_won)), Look.Money);
            Sfx.Play(Pieces.Wins[_game.Rank switch { < HandRank.Straight => 1, < HandRank.FourOfAKind => 2, _ => 3 }], Sfx.Win);
        }
        else
        {
            SetMessage(Texts.Get("casino.lost"), Color.white);
            Sfx.Lose();
        }
    }

    private void ToggleHold(int index)
    {
        if (!_game.HandInProgress || _cards.Any(c => c.Revealing)) return;
        _held ^= 1 << index;
        SetHeld(index, (_held & (1 << index)) != 0);
        Sfx.Hold();
    }

    private void SetHeld(int index, bool held)
    {
        _cards[index].SetHeld(held);
        _heldLabels[index].enabled = held;
    }

    private void SetCoins(int coins)
    {
        if (_game.HandInProgress) return;
        _coins = coins;
        Sfx.Hold();
        RefreshBet();
    }

    private void SetCoinValue(int value)
    {
        if (_game.HandInProgress) return;
        _coinValue = value;
        Sfx.Hold();
        RefreshBet();
    }

    private void RefreshBet()
    {
        for (var c = 0; c < _columns.Length; c++) _columns[c].enabled = c == _coins - 1;
        foreach (var (value, button) in _valueButtons) Look.Tint(button, value == _coinValue ? Look.Blue : Look.Dark);
        _bet.text = Texts.Get("poker.bet", _coins, _coinValue, _coins * _coinValue);
        _dealLabel.text = Texts.Get(_game.HandInProgress ? "poker.draw" : "poker.deal");
    }

    private void Highlight(HandRank winner)
    {
        foreach (var (rank, row) in _rows)
        foreach (var cell in row)
            cell.color = rank == winner ? Color.white : Look.Gold;
    }

    private void SetMessage(string text, Color color)
    {
        _message.text = text.ToUpperInvariant();
        _message.color = color;
    }
}
