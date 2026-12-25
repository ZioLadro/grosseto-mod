using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.UI;

/// <summary>One card on the table. It flips when its reveal time arrives.</summary>
internal sealed class CardView
{
    public const float Width = 200f;
    public const float Height = 270f;
    private const float FlipSeconds = 0.12f;
    private const string Ranks = "23456789TJQKA";
    private static readonly Color Back = new(0.13f, 0.3f, 0.5f);
    private static readonly Color Red = new(0.78f, 0.1f, 0.12f);
    private static readonly Color Black = new(0.1f, 0.1f, 0.12f);

    private readonly RectTransform _pivot;
    private readonly Image _face;
    private readonly Image _pattern;
    private readonly Text _rank;
    private readonly Image _smallSuit;
    private readonly Image _bigSuit;
    private readonly Text _held;
    private int _card = -1;
    private float _revealAt;
    private bool _shown;

    public CardView(Transform parent, float x, float y, string heldText, Action onClick)
    {
        _held = Ui.Label(parent, heldText, 24, new Color(1f, 0.85f, 0.25f), x, y - 34f, Width, 30f, style: FontStyle.Bold);
        _face = Ui.Box("Card", parent, Back, x, y, Width, Height);
        Ui.MakeClickable(_face, onClick);
        _pivot = _face.rectTransform;
        // Flip around the middle instead of the left edge.
        _pivot.pivot = new Vector2(0.5f, 1f);
        _pivot.anchoredPosition = new Vector2(x + Width / 2f, -y);

        _pattern = Ui.Box("Back", _face.transform, new Color(0.2f, 0.42f, 0.66f), 14f, 14f, Width - 28f, Height - 28f);
        _rank = Ui.Label(_face.transform, "", 54, Black, 8f, 6f, 70f, 60f, style: FontStyle.Bold);
        _smallSuit = Ui.Box("Suit", _face.transform, Black, 25f, 68f, 36f, 36f);
        _bigSuit = Ui.Box("BigSuit", _face.transform, Black, 48f, 106f, 120f, 120f);
        foreach (var part in new[] { _pattern, _smallSuit, _bigSuit }) part.raycastTarget = false;
        SetHeld(false);
        Refresh();
    }

    public bool Revealing => _card >= 0 && !_shown;

    public void SetHeld(bool held) => _held.enabled = held;

    public void Show(int card, float revealAt)
    {
        _card = card;
        _revealAt = revealAt;
        _shown = false;
        Refresh();
    }

    /// <returns>True in the frame the card turns face up.</returns>
    public bool Update(float now)
    {
        // Negative before the reveal, so the back narrows and then the face widens.
        var phase = _card < 0 ? 1f : Math.Min(1f, Math.Abs(now - _revealAt) / FlipSeconds);
        _pivot.localScale = new Vector3(Math.Max(0.02f, phase), 1f, 1f);
        if (!Revealing || now < _revealAt) return false;
        _shown = true;
        Refresh();
        return true;
    }

    private void Refresh()
    {
        _face.color = _shown ? new Color(0.97f, 0.96f, 0.92f) : Back;
        _pattern.enabled = !_shown;
        _rank.enabled = _smallSuit.enabled = _bigSuit.enabled = _shown;
        if (!_shown) return;
        var suit = _card % 4;
        var color = suit is 1 or 2 ? Red : Black;
        var rank = Ranks[_card / 4];
        _rank.text = rank == 'T' ? "10" : rank.ToString();
        _smallSuit.sprite = _bigSuit.sprite = SuitSprites.Get(suit);
        _rank.color = _smallSuit.color = _bigSuit.color = color;
    }
}
