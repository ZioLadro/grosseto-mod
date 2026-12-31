using GrossetoMod.Core.Casino;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppTMPro;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>The blackjack window. Rules and money live in <see cref="BlackjackGame"/>.</summary>
internal sealed class BlackjackView : CasinoWindow
{
    private const float DealerY = 20f, PlayerY = 534f, Step = 175f, Side = 1390f;

    private readonly BlackjackGame _game = new(GameApi.TryTakeCash, GameApi.GiveCash);
    private readonly CardView[] _dealer = new CardView[BlackjackGame.MostCards], _player = new CardView[BlackjackGame.MostCards];
    private readonly BetPanel _bet;
    private readonly GameObject _choice;
    private readonly TextMeshProUGUI _dealerScore, _playerScore;

    public BlackjackView(Transform parent, float x, float y, CasinoPieces pieces, Localizer texts, Sfx sfx, Action onClose)
        : base(parent, x, y, "blackjack", pieces, texts, sfx, onClose)
    {
        Look.Picture("Print", Table, pieces.BlackjackCloth, new Rect(0.26f, 0.325f, 0.5f, 0.25f), (Width - 512f) / 2f, 262f, 512f, 256f);
        for (var i = 0; i < BlackjackGame.MostCards; i++)
        {
            _dealer[i] = new CardView(Table, pieces, 0f, DealerY);
            _player[i] = new CardView(Table, pieces, 0f, PlayerY);
        }
        _dealerScore = Score("blackjack.dealer", 70f);
        _playerScore = Score("blackjack.you", 540f);
        _choice = Ui.Child("Choice", Table, Side, 636f, 220f, 110f).gameObject;
        Look.Button(_choice.transform, texts.Get("blackjack.hit"), 18f, Look.Red, 0f, 0f, 210f, 46f, Hit);
        Look.Button(_choice.transform, texts.Get("blackjack.stand"), 18f, Look.Dark, 0f, 56f, 210f, 46f, Stand);
        _bet = new BetPanel(Table, texts, 548f, Deal);
        Clear();
    }

    public override void Update()
    {
        base.Update();
        _bet.Update();
        foreach (var card in _dealer.Concat(_player))
            if (card.Update(Time.unscaledTime)) Sfx.Play(Pieces.Flip);
    }

    /// <summary>Leaving during a round loses the bet, as in the casino.</summary>
    public override void Close()
    {
        _game.Abandon();
        base.Close();
    }

    private TextMeshProUGUI Score(string name, float y)
    {
        Look.Box("Score", Table, new Color(0f, 0f, 0f, 0.43f), Side, y, 210f, 80f);
        Look.Text(Table, Texts.Get(name), 17f, Color.white, Side + 18f, y, 100f, 80f, TextAlignmentOptions.Left);
        return Look.Text(Table, "", 36f, Look.Gold, Side + 110f, y, 82f, 80f, TextAlignmentOptions.Right, Look.Slanted);
    }

    private void Clear()
    {
        HideOutcome();
        foreach (var card in _dealer.Concat(_player)) card.Visible = false;
        _dealerScore.text = _playerScore.text = "";
        _choice.SetActive(false);
        _bet.Visible = true;
    }

    private void Deal()
    {
        if (Busy || !_game.Deal(_bet.Bet)) return;
        _bet.Visible = false;
        for (var i = 0; i < 2; i++)
        {
            var count = i + 1;
            Then(0.3f, () => Put(_player, _game.Player, count, _playerScore));
            Then(0.3f, () => Put(_dealer, _game.Dealer, count, _dealerScore, count == 2));
        }
        Then(0.5f, Go);
    }

    /// <param name="down">The last card stays covered.</param>
    private static void Put(CardView[] places, IReadOnlyList<int> cards, int count, TextMeshProUGUI score, bool down = false)
    {
        for (var i = 0; i < count; i++) places[i].Middle = Width / 2f + (i - (count - 1) / 2f) * Step;
        var last = places[count - 1];
        last.Visible = true;
        last.TurnDown();
        if (down) return;
        last.Show(cards[count - 1], Time.unscaledTime + 0.15f);
        score.text = BlackjackGame.Score(cards.Take(count)).ToString();
    }

    private void Go()
    {
        if (_game.Turn == BlackjackTurn.Player) _choice.SetActive(true);
        else if (_game.Turn == BlackjackTurn.Dealer) DealerTurn();
        else End();
    }

    private void Hit()
    {
        if (Busy || _game.Turn != BlackjackTurn.Player) return;
        _choice.SetActive(false);
        _game.Hit();
        Put(_player, _game.Player, _game.Player.Count, _playerScore);
        Then(0.6f, Go);
    }

    private void Stand()
    {
        if (Busy || _game.Turn != BlackjackTurn.Player) return;
        _choice.SetActive(false);
        _game.Stand();
        DealerTurn();
    }

    private void DealerTurn()
    {
        Then(0.5f, () =>
        {
            _dealer[1].Show(_game.Dealer[1], Time.unscaledTime + 0.15f);
            _dealerScore.text = BlackjackGame.Score(_game.Dealer).ToString();
        });
        Then(1f, NextOfDealer);
    }

    private void NextOfDealer()
    {
        if (_game.DealerDraws())
        {
            Put(_dealer, _game.Dealer, _game.Dealer.Count, _dealerScore);
            Then(0.7f, NextOfDealer);
        }
        else End();
    }

    private void End()
    {
        var color = _game.Result == BlackjackResult.Bust ? Look.Lost : Color.white;
        ShowOutcome(Texts.Get("blackjack.result." + _game.Result), color, _game.Paid, 325f);
        if (_game.Result is BlackjackResult.Won or BlackjackResult.Blackjack) Sfx.Play(Pieces.Wins[(int)(_game.Result == BlackjackResult.Won ? SlotPrize.Mini : SlotPrize.Small)], Sfx.Win);
        else if (_game.Result != BlackjackResult.Push) Sfx.Lose();
        Then(2.5f, Clear);
    }
}
