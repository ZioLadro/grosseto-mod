using GrossetoMod.Core.Casino;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>The slot machine's window. Rules and money live in <see cref="SlotGame"/>.</summary>
internal sealed class SlotView : CasinoWindow
{
    private const int Symbols = 6;
    private const float CellWide = 210f, CellHigh = 300f, WindowHigh = 430f, Step = 236f, MachineX = 340f, MachineY = 24f, MachineWide = 780f, SymbolsEachSecond = 1000f / 60f;
    private static readonly Color Yellow = Look.Hex(0xFFE300), Green = Look.Hex(0x4CFF00), Body = Look.Hex(0x14501F);

    private readonly SlotGame _game = new(GameApi.TryTakeCash, GameApi.GiveCash);
    private readonly RawImage[][] _cells = new RawImage[SlotGame.Reels][];
    private readonly double[] _at = new double[SlotGame.Reels];
    private readonly bool[] _turning = new bool[SlotGame.Reels];
    private readonly TextMeshProUGUI _bet, _message;
    private readonly Button _pull, _less, _more;
    private int _choice = 1;

    public SlotView(Transform parent, float x, float y, CasinoPieces pieces, Localizer texts, Sfx sfx, Action onClose)
        : base(parent, x, y, "slot", pieces, texts, sfx, onClose, cloth: false)
    {
        Look.Shade(Table, MachineX, MachineY, MachineWide, Inside - 48f);
        Look.Box("Machine", Table, Yellow, MachineX, MachineY, MachineWide, Inside - 48f, 26f);
        Look.Box("Body", Table, Body, MachineX + 8f, MachineY + 8f, MachineWide - 16f, Inside - 64f, 20f);
        for (var r = 0; r < SlotGame.Reels; r++)
        {
            var reelX = MachineX + (MachineWide - 2f * Step - CellWide) / 2f + r * Step;
            Look.Box("Edge", Table, Color.black, reelX - 8f, MachineY + 32f, CellWide + 16f, WindowHigh + 16f, 10f);
            var hole = Ui.Child("Reel", Table, reelX, MachineY + 40f, CellWide, WindowHigh);
            hole.gameObject.AddComponent<RectMask2D>();
            _cells[r] = new RawImage[3];
            for (var c = 0; c < 3; c++) _cells[r][c] = Look.Picture("Symbol", hole, pieces.Reel, new Rect(0f, 0f, 1f, 1f), 0f, 0f, CellWide, CellHigh);
            _at[r] = r * 2;
        }
        // The line on which the symbols count.
        Ui.Box("Line", Table, new Color(1f, 0.89f, 0f, 0.55f), MachineX + 20f, MachineY + 40f + WindowHigh / 2f - 2f, MachineWide - 40f, 4f).raycastTarget = false;

        const float low = MachineY + 506f;
        Look.Box("Screen", Table, Color.black, MachineX + 36f, low, MachineWide - 72f, 104f, 10f);
        _message = Look.Text(Table, texts.Get("slot.start"), 48f, Yellow, MachineX + 36f, low, MachineWide - 72f, 104f, font: Look.Pixels);
        const float buttons = low + 132f;
        _less = Look.Button(Table, "-", 34f, Look.Dark, MachineX + 36f, buttons, 64f, 64f, () => Choose(-1)).Button;
        Look.Box("Bet", Table, Color.black, MachineX + 110f, buttons, 190f, 64f, 10f);
        _bet = Look.Text(Table, "", 40f, Green, MachineX + 110f, buttons, 190f, 64f, font: Look.Pixels);
        _more = Look.Button(Table, "+", 34f, Look.Dark, MachineX + 310f, buttons, 64f, 64f, () => Choose(1)).Button;
        _pull = Look.Button(Table, texts.Get("slot.pull"), 26f, Look.Red, MachineX + 410f, buttons, MachineWide - 446f, 64f, Pull).Button;

        Prizes(1150f, 24f, 470f);
        Choose(0);
    }

    public override void Update()
    {
        base.Update();
        for (var r = 0; r < SlotGame.Reels; r++)
        {
            if (_turning[r]) _at[r] += SymbolsEachSecond * Math.Min(0.1f, Time.unscaledDeltaTime);
            var whole = (int)Math.Floor(_at[r]);
            for (var c = 0; c < 3; c++)
            {
                _cells[r][c].uvRect = PartOf((SlotSymbol)((whole + c - 1 + Symbols) % Symbols));
                var y = (WindowHigh - CellHigh) / 2f + (float)(_at[r] - whole - (c - 1)) * CellHigh;
                _cells[r][c].rectTransform.anchoredPosition = new Vector2(0f, -y);
            }
        }
        var free = !_game.Spinning;
        _less.interactable = free && _choice > 0;
        _more.interactable = free && _choice < SlotGame.Bets.Count - 1;
        _pull.interactable = free && GameApi.Cash >= SlotGame.Bets[_choice];
        if (GameApi.KeyPressed(UnityEngine.InputSystem.Key.Space)) Pull();
    }

    /// <summary>The reels already have their result: leaving early does not change it.</summary>
    public override void Close()
    {
        _game.Collect();
        Sfx.StopLoop();
        base.Close();
    }

    private void Choose(int by)
    {
        if (_game.Spinning) return;
        _choice = Math.Clamp(_choice + by, 0, SlotGame.Bets.Count - 1);
        _bet.text = Dollars(SlotGame.Bets[_choice]);
        if (by != 0) Sfx.Hold();
    }

    private void Pull()
    {
        if (Busy || !_game.Pull(SlotGame.Bets[_choice])) return;
        Say("", Yellow);
        for (var r = 0; r < SlotGame.Reels; r++)
        {
            var reel = r;
            Then(0.2f, () =>
            {
                _turning[reel] = true;
                if (reel == 0) Sfx.Loop(Pieces.Spin);
            });
        }
        // The rhythm of the machine in the casino, with its pause when the first two are the same.
        var symbols = _game.Symbols;
        var jackpot = _game.Prize == SlotPrize.Jackpot;
        for (var r = 0; r < SlotGame.Reels; r++)
        {
            var reel = r;
            var wait = 0.6f + (r == 0 ? 0.5f : jackpot ? 0.35f : 0f) + (r == SlotGame.Reels - 1 && !jackpot && symbols[0] == symbols[1] ? 0.3f : 0f);
            Then(wait, () =>
            {
                _turning[reel] = false;
                _at[reel] = (int)symbols[reel];
                Sfx.Play(Pieces.Stop);
                if (reel == 0 && jackpot) Sfx.Play(Pieces.Wins[(int)SlotPrize.Jackpot], Sfx.Win);
                if (reel == SlotGame.Reels - 1) Finish();
            });
        }
    }

    private void Finish()
    {
        Sfx.StopLoop();
        var won = _game.Collect();
        if (won == 0)
        {
            Say(Texts.Get("slot.lost"), Look.Grey);
            return;
        }
        Say(Texts.Get("slot.won." + _game.Prize, Dollars(won)), _game.Prize == SlotPrize.Mini ? Green : Yellow);
        if (_game.Prize != SlotPrize.Jackpot) Sfx.Play(Pieces.Wins[(int)_game.Prize], Sfx.Win);
    }

    private void Say(string text, Color color)
    {
        _message.text = text;
        _message.color = color;
    }

    private void Prizes(float x, float y, float width)
    {
        const float row = 116f, size = 74f;
        Look.Box("Prizes", Table, new Color(0f, 0f, 0f, 0.63f), x, y, width, 4f * row + 62f);
        Look.Text(Table, Texts.Get("slot.prizes"), 20f, Color.white, x, y + 12f, width, 30f);
        var rows = new[]
        {
            (SlotPrize.Jackpot, new[] { SlotSymbol.Seven, SlotSymbol.Seven, SlotSymbol.Seven }), (SlotPrize.Big, new[] { SlotSymbol.Bell, SlotSymbol.Bell, SlotSymbol.Bell }),
            (SlotPrize.Small, new[] { SlotSymbol.Grape, SlotSymbol.Grape, SlotSymbol.Grape }), (SlotPrize.Mini, new[] { SlotSymbol.Lemon, SlotSymbol.Grape, SlotSymbol.Cherry }),
        };
        for (var i = 0; i < rows.Length; i++)
        {
            var (prize, symbols) = rows[i];
            var top = y + 54f + i * row;
            for (var s = 0; s < 3; s++) Look.Picture("Symbol", Table, Pieces.Reel, PartOf(symbols[s]), x + 24f + s * (size + 6f), top, size, size / CellWide * CellHigh);
            Look.Text(Table, SlotGame.Multiplier(prize) + "x", 40f, Look.Hex(0xFFB400), x + 280f, top, 160f, 74f, font: Look.Bold);
            Look.Text(Table, Texts.Get("slot.prize." + prize), 14f, Look.Grey, x + 280f, top + 66f, 160f, 26f);
        }
    }

    /// <summary>Where a symbol is on the picture of the game's reel: two strips of three.</summary>
    public static Rect PartOf(SlotSymbol symbol)
    {
        var (strip, row) = symbol switch
        {
            SlotSymbol.Lemon => (0, 0),
            SlotSymbol.Bell => (0, 1),
            SlotSymbol.Cherry => (0, 2),
            SlotSymbol.Watermelon => (1, 0),
            SlotSymbol.Seven => (1, 1),
            _ => (1, 2),
        };
        return new Rect((strip == 0 ? 40f : 300f) / 1024f, 1f - (346f + row * 318f) / 1024f, 207f / 1024f, 316f / 1024f);
    }
}
