using GrossetoMod.Core.Casino;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Casino;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// Cards, cloth, reels and sounds of the casino in Hyland Point, as they are in memory. Nothing is changed and nothing is
/// copied into the mod. Whatever is missing stays null.
/// </summary>
internal sealed class CasinoPieces
{
    private readonly Sprite?[] _cards = new Sprite?[52];

    public CasinoPieces(MelonLogger.Instance log)
    {
        try
        {
            foreach (var card in Resources.FindObjectsOfTypeAll<PlayingCard>())
            {
                if (card.CardSprites == null || card.CardSprites.Length < 52) continue;
                foreach (var face in card.CardSprites) _cards[Number(face.Suit, face.Value)] = face.Sprite;
                foreach (var side in card.GetComponentsInChildren<SpriteRenderer>(true))
                    if (side.name == "Back") Back = side.sprite;
                Flip = Clip(card.FlipSound);
                break;
            }
            foreach (var renderer in Resources.FindObjectsOfTypeAll<MeshRenderer>())
            {
                if (renderer.name != "gaming table") continue;
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null) continue;
                    if (material.name.StartsWith("Blackjack surface")) BlackjackCloth = material.mainTexture;
                    else if (material.name.StartsWith("RTB surface")) BusCloth = material.mainTexture;
                }
                if (BlackjackCloth != null && BusCloth != null) break;
            }
            var machines = Resources.FindObjectsOfTypeAll<SlotMachine>();
            if (machines.Length > 0)
            {
                var machine = machines[0];
                Reel = machine.Reels[0].GetComponentInChildren<MeshRenderer>(true)?.sharedMaterial?.mainTexture;
                Spin = Clip(machine.SpinLoop);
                Stop = Clip(machine.Reels[0].StopSound);
                Wins = new[] { null, Clip(machine.MiniWinSound), Clip(machine.SmallWinSound), Clip(machine.BigWinSound), Clip(machine.JackpotSound) };
            }
        }
        catch (Exception e)
        {
            log.Warning($"Some pieces of the casino are not available: {e.Message}");
        }
        if (_cards.Any(c => c == null) || Back == null || BlackjackCloth == null || BusCloth == null || Reel == null)
            log.Warning("Some pieces of the casino are missing: its games look plainer on the laptop");
    }

    public Sprite? Back { get; }
    public Texture? BlackjackCloth { get; }
    public Texture? BusCloth { get; }
    public Texture? Reel { get; }
    public AudioClip? Flip { get; }
    public AudioClip? Spin { get; }
    public AudioClip? Stop { get; }
    /// <summary>By <see cref="SlotPrize"/>.</summary>
    public AudioClip?[] Wins { get; } = new AudioClip?[5];

    /// <summary>Numbered as in <see cref="Deck"/>.</summary>
    public Sprite? Card(int card) => _cards[card];

    private static AudioClip? Clip(AudioSourceController? sound) => sound == null ? null : sound.GetComponent<AudioSource>()?.clip;

    private static int Number(PlayingCard.ECardSuit suit, PlayingCard.ECardValue value)
    {
        var ours = suit switch
        {
            PlayingCard.ECardSuit.Clubs => Suit.Clubs,
            PlayingCard.ECardSuit.Diamonds => Suit.Diamonds,
            PlayingCard.ECardSuit.Hearts => Suit.Hearts,
            _ => Suit.Spades,
        };
        // There the ace is 1 and the king 13.
        return ((int)value + 11) % 13 * 4 + (int)ours;
    }
}
