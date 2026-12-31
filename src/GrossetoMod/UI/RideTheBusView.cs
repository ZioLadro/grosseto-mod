using GrossetoMod.Core.Casino;
using GrossetoMod.Core.Localization;
using GrossetoMod.Game;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>The Ride the Bus window. Rules and money live in <see cref="RideTheBusGame"/>.</summary>
internal sealed class RideTheBusView : CasinoWindow
{
    private const float PanelWide = 900f, PanelY = 588f, BarWide = 500f;

    private readonly RideTheBusGame _game = new(GameApi.TryTakeCash, GameApi.GiveCash);
    private readonly CardView[] _cards = new CardView[RideTheBusGame.Multipliers.Count];
    private readonly BetPanel _bet;
    private readonly GameObject _panel;
    private readonly TextMeshProUGUI _question;
    private readonly Image _time;
    private GameObject? _answers;
    private float _until;
    private bool _asking;

    public RideTheBusView(Transform parent, float x, float y, CasinoPieces pieces, Localizer texts, Sfx sfx, Action onClose)
        : base(parent, x, y, "bus", pieces, texts, sfx, onClose)
    {
        // In two parts, because further down the cloth is round and ends before the corners.
        const float printX = (Width - 788f) / 2f, printY = 272f;
        Look.Picture("Print", Table, pieces.BusCloth, new Rect(128f / 1024f, 334f / 1024f, 788f / 1024f, 250f / 1024f), printX, printY, 788f, 250f);
        Look.Picture("Print", Table, pieces.BusCloth, new Rect(290f / 1024f, 282f / 1024f, 430f / 1024f, 52f / 1024f), printX + 162f, printY + 250f, 430f, 52f);
        for (var i = 0; i < _cards.Length; i++) _cards[i] = new CardView(Table, pieces, Width / 2f + (i - 1.5f) * 200f - CardView.Width / 2f, 24f);
        _panel = Ui.Child("Question", Table, (Width - PanelWide) / 2f, PanelY, PanelWide, 200f).gameObject;
        var t = _panel.transform;
        Look.Shade(t, 0f, 0f, PanelWide, 200f);
        Look.Box("Panel", t, new Color(0f, 0f, 0f, 0.78f), 0f, 0f, PanelWide, 200f);
        _question = Look.Text(t, "", 24f, Color.white, 0f, 12f, PanelWide, 40f, font: Look.Slanted);
        Look.Box("TimeBack", t, Look.Hex(0x4C4C4B), (PanelWide - BarWide) / 2f, 58f, BarWide, 10f, 5f);
        _time = Look.Box("Time", t, Look.Orange, (PanelWide - BarWide) / 2f, 58f, BarWide, 10f, 5f);
        _bet = new BetPanel(Table, texts, 560f, Start);
        Clear();
    }

    public override void Update()
    {
        base.Update();
        _bet.Update();
        foreach (var card in _cards)
            if (card.Update(Time.unscaledTime)) Sfx.Play(Pieces.Flip);
        if (!_asking) return;
        var left = Math.Max(0f, (_until - Time.unscaledTime) / RideTheBusGame.SecondsToAnswer);
        _time.rectTransform.sizeDelta = new Vector2(Math.Max(10f, BarWide * left), 10f);
        _time.color = Color.Lerp(Look.Orange, Look.Hex(0xFFE300), left);
        if (left <= 0f) Answer(null);
    }

    /// <summary>Leaving takes home what the ride is worth, as in the casino.</summary>
    public override void Close()
    {
        _game.Leave();
        base.Close();
    }

    private void Clear()
    {
        HideOutcome();
        _asking = false;
        _panel.SetActive(false);
        foreach (var card in _cards)
        {
            card.TurnDown();
            card.Visible = false;
        }
        _bet.Visible = true;
    }

    private void Start()
    {
        if (Busy || !_game.Start(_bet.Bet)) return;
        _bet.Visible = false;
        foreach (var card in _cards) card.Visible = true;
        Then(0.4f, Ask);
    }

    private void Ask()
    {
        HideOutcome();
        var question = _game.Question;
        _question.text = Texts.Get("bus.question." + question);
        if (_answers != null) UnityEngine.Object.Destroy(_answers);
        _answers = Ui.Child("Answers", _panel.transform, 0f, 84f, PanelWide, 110f).gameObject;
        var count = RideTheBusGame.AnswersTo(question);
        const float wide = 190f, step = 206f;
        for (var i = 0; i < count; i++)
        {
            var index = i;
            var red = question == BusQuestion.RedOrBlack ? i == 0 : question != BusQuestion.Suit || RideTheBusGame.Suits[i] is Suit.Hearts or Suit.Diamonds;
            Look.Button(_answers.transform, Texts.Get($"bus.answer.{question}.{i}"), 18f, red ? Look.Red : Look.Dark,
                PanelWide / 2f + (i - (count - 1) / 2f) * step - wide / 2f, 0f, wide, 44f, () => Answer(index));
        }
        Look.Button(_answers.transform, Texts.Get("bus.leave", Dollars(_game.Worth)), 16f, Look.Blue, (PanelWide - 300f) / 2f, 58f, 300f, 38f, Leave);
        _until = Time.unscaledTime + RideTheBusGame.SecondsToAnswer;
        _asking = true;
        _panel.SetActive(true);
    }

    private void Answer(int? answer)
    {
        if (!_asking) return;
        StopAsking();
        var right = _game.Answer(answer);
        var turned = _game.Cards.Count;
        _cards[turned - 1].Show(_game.Cards[turned - 1], Time.unscaledTime + 0.5f);
        Then(1f, () =>
        {
            if (!right)
            {
                ShowOutcome(Texts.Get("casino.lost"), Color.white, 0, PanelY + 30f);
                Sfx.Lose();
            }
            else
            {
                ShowOutcome(Texts.Get(_game.Riding ? "bus.right" : "bus.whole", RideTheBusGame.Multipliers[turned - 1]), Look.Gold, _game.Worth, PanelY + 30f);
                Sfx.Play(Pieces.Wins[(int)(_game.Riding ? SlotPrize.Mini : SlotPrize.Big)], Sfx.Win);
            }
        });
        if (_game.Riding) Then(1.8f, Ask);
        else Then(2.5f, Clear);
    }

    private void Leave()
    {
        if (!_asking) return;
        StopAsking();
        ShowOutcome(Texts.Get("bus.left"), Color.white, _game.Leave(), PanelY + 30f);
        Then(2f, Clear);
    }

    private void StopAsking()
    {
        _asking = false;
        _panel.SetActive(false);
    }
}
