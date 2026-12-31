using GrossetoMod.Core.Casino;
using GrossetoMod.Game;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>One place for a card, drawn with the pack of the casino. The card flips when its time arrives.</summary>
internal sealed class CardView
{
    public const float Width = 163f, Height = 230f;
    private const float FlipSeconds = 0.12f;

    private readonly CasinoPieces _pieces;
    private readonly RectTransform _place;
    private readonly Image _face, _frame;
    private readonly TextMeshProUGUI _rank;
    private readonly Image _suit;
    private int _card = -1;
    private float _revealAt;
    private bool _shown;

    public CardView(Transform parent, CasinoPieces pieces, float x, float y, Action? onClick = null)
    {
        _pieces = pieces;
        _frame = Look.Box("Card", parent, Color.clear, x, y, Width, Height, 14f);
        _place = _frame.rectTransform;
        // Flip around the middle instead of the left edge.
        _place.pivot = new Vector2(0.5f, 1f);
        _place.anchoredPosition = new Vector2(x + Width / 2f, -y);
        if (onClick != null) Ui.MakeClickable(_frame, onClick).transition = Selectable.Transition.None;
        _face = Ui.Box("Face", _frame.transform, Color.white, 4f, 4f, Width - 8f, Height - 8f);
        _face.raycastTarget = false;
        // Only seen if the game's pack was not found.
        _rank = Look.Text(_face.transform, "", 60f, Look.Dark, 0f, 14f, Width - 8f, 70f);
        _suit = Ui.Box("Suit", _face.transform, Look.Dark, 42f, 100f, 70f, 70f);
        _suit.raycastTarget = false;
        Refresh();
    }

    public bool Revealing => _card >= 0 && !_shown;

    public bool Visible { set => _place.gameObject.SetActive(value); }

    /// <summary>Of the middle of the card.</summary>
    public float Middle { set => _place.anchoredPosition = new Vector2(value, _place.anchoredPosition.y); }

    public void SetHeld(bool held) => _frame.color = held ? Look.Chosen : Color.clear;

    public void TurnDown()
    {
        (_card, _shown) = (-1, false);
        Refresh();
    }

    public void Show(int card, float revealAt)
    {
        (_card, _revealAt, _shown) = (card, revealAt, false);
        Refresh();
    }

    /// <returns>True in the frame the card turns face up.</returns>
    public bool Update(float now)
    {
        // Negative before the reveal, so the back narrows and then the face widens.
        var phase = _card < 0 ? 1f : Math.Min(1f, Math.Abs(now - _revealAt) / FlipSeconds);
        _place.localScale = new Vector3(Math.Max(0.02f, phase), 1f, 1f);
        if (!Revealing || now < _revealAt) return false;
        _shown = true;
        Refresh();
        return true;
    }

    private void Refresh()
    {
        var picture = _shown ? _pieces.Card(_card) : _pieces.Back;
        _face.sprite = picture;
        _face.color = picture != null || _shown ? Color.white : Look.Red;
        _rank.enabled = _suit.enabled = _shown && picture == null;
        if (!_rank.enabled) return;
        var (value, suit) = (Deck.ValueOf(_card), Deck.SuitOf(_card));
        _rank.text = value switch { 14 => "A", 13 => "K", 12 => "Q", 11 => "J", _ => value.ToString() };
        _suit.sprite = SuitSprites.Get((int)suit);
        _rank.color = _suit.color = suit is Suit.Hearts or Suit.Diamonds ? Look.Red : Look.Dark;
    }
}
