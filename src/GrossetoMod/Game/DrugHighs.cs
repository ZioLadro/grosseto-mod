using GrossetoMod.Core.Drugs;
using GrossetoMod.Core.Pills;
using HarmonyLib;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Core.Avatar;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.FX;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Tools;
using Il2CppScheduleOne.UI;
using MelonLoader;
using UnityEngine;
using Avatar = Il2CppScheduleOne.AvatarFramework.Avatar;

namespace GrossetoMod.Game;

/// <summary>
/// In the game every drug has something of its own, besides the effects mixed into it: weed reddens the eyes, meth shakes the sight.
/// It is written in the class of each drug, and ours are of the general one that has nothing. Here is theirs, made with the same
/// controls of the game and at the same moments, so that it ends when the game says and reaches the other players as well.
/// </summary>
internal static class DrugHighs
{
    private const string Label = "grosseto_high";
    /// <summary>Above the drugs of the game and below most of the effects, which say more about the mix.</summary>
    private const int Rank = 5;
    private static readonly Color Amber = new(1.1f, 0.98f, 0.78f), Rosy = new(1.45f, 1.12f, 1.4f), Warm = new(1.06f, 0.84f, 0.62f);

    /// <summary>The game takes a second or two to follow: a beat and a nod would be over before.</summary>
    private const float Quick = 14f, Calm = 4f;

    private static readonly List<(FloatSmoother What, float Speed)> Hurried = new();
    private static float _mdmaSpeed = 1.1f, _heroinSpeed = 0.85f;
    private static bool _on;
    private static float _since, _colours;

    public static void Use(bool on, float mdmaSpeed, float heroinSpeed) => (_on, _mdmaSpeed, _heroinSpeed) = (on, Highs.Speed(mdmaSpeed), Highs.Speed(heroinSpeed));

    public static High Of(string? productId) => productId == null ? High.None
        : HashProducts.IsHash(productId) ? High.Hash
        : PillId.IsPill(productId) ? High.Mdma
        : HeroinProducts.IsHeroin(productId) ? High.Heroin : High.None;

    /// <summary>Every frame: what moves while it lasts.</summary>
    public static void Update()
    {
        if (!_on || Player.Local is not { } player || player == null || player.ConsumedProduct is not { } taken) return;
        if (!Singleton<PostProcessingManager>.InstanceExists || !PlayerSingleton<PlayerCamera>.InstanceExists) return;
        var seconds = Time.time - _since;
        switch (Of(taken.ID))
        {
            case High.Mdma:
                var light = Highs.Pulse(Beat(seconds)) * Mathf.Clamp01(seconds / 4f);
                var look = Singleton<PostProcessingManager>.Instance;
                look.BloomController.AddOverride(2f + 12f * light, Rank, Label);
                look.ColorFilterController.AddOverride(Color.Lerp(Color.white, Rosy, light), 1, Label);
                look.SaturationController.AddOverride(65f + 30f * light, Rank, Label);
                look.ChromaticAberrationController.AddOverride(0.1f + 0.5f * light, Rank, Label);
                break;
            case High.Heroin:
                Singleton<EyelidOverlay>.Instance.OpenMultiplier.AddOverride(Highs.Eyelids(seconds), Rank + 2, Label);
                break;
        }
    }

    /// <summary>With the sound one hears, if it is playing.</summary>
    private static float Beat(float seconds)
    {
        var sound = PlayerSingleton<PlayerCamera>.Instance.HeartbeatSoundController._sound;
        return sound != null && sound.IsPlaying && sound.Clip is { } clip && clip != null && clip.length > 0.1f ? Highs.BeatAt(sound.Time, clip.length) : seconds * 1.6f;
    }

    private static void Look(Avatar body, High high)
    {
        switch (high)
        {
            case High.Hash:
                body.Eyes.SetEyeballColor(new Color32(255, 150, 150, 255));
                body.Eyes.SetEyelidRestingPosition(EyelidPosition.Relaxed);
                break;
            case High.Mdma:
                body.EmotionManager.AddEmotionOverride("Cheery", Label);
                body.Eyes.SetPupilDilation(1f, false);
                break;
            case High.Heroin:
                body.Eyes.SetEyelidRestingPosition(EyelidPosition.Sedated);
                body.Eyes.SetPupilDilation(0f, false);
                break;
        }
        body.Eyes.Blink();
    }

    private static void Unlook(Avatar body, High high)
    {
        if (high == High.Hash) body.Eyes.ResetEyeballColor();
        if (high == High.Mdma) body.EmotionManager.RemoveEmotionOverride(Label);
        if (high != High.Hash) body.Eyes.ResetPupilDilation();
        if (high != High.Mdma) body.Eyes.ResetEyelidRestingPosition();
        body.Eyes.Blink();
    }

    private static void Begin(Player player, High high)
    {
        Look(player.Avatar, high);
        if (!player.IsOwner) return;
        _since = Time.time;
        var look = Singleton<PostProcessingManager>.Instance;
        var camera = PlayerSingleton<PlayerCamera>.Instance;
        var steps = PlayerSingleton<PlayerMovement>.Instance.MoveSpeedMultiplierStack;
        var (volume, pitch) = (camera.HeartbeatSoundController.VolumeController, camera.HeartbeatSoundController.PitchController);
        switch (high)
        {
            case High.Hash:
                look.ChromaticAberrationController.AddOverride(0.25f, Rank, Label);
                look.SaturationController.AddOverride(60f, Rank, Label);
                look.BloomController.AddOverride(4f, Rank, Label);
                look.ColorFilterController.AddOverride(Amber, 1, Label);
                Singleton<EnvironmentFX>.Instance.FogEndDistanceController.AddOverride(0.35f, 1, Label);
                camera.SmoothLookSmoother.AddOverride(0.45f, 1, Label);
                break;
            case High.Mdma:
                Hurry(look.SaturationController, Quick);
                Hurry(look.BloomController, Quick);
                Hurry(look.ChromaticAberrationController, Quick);
                _colours = look.ColorFilterController.SmoothingSpeed;
                look.ColorFilterController.SmoothingSpeed = Quick;
                camera.FoVChangeSmoother.AddOverride(4f, 1, Label);
                volume.AddOverride(0.35f, 1, Label);
                pitch.AddOverride(1.2f, 1, Label);
                steps.Add(new FloatStack.StackEntry(Label, _mdmaSpeed, FloatStack.EStackMode.Multiplicative, 0));
                break;
            case High.Heroin:
                look.ColorFilterController.AddOverride(Warm, 1, Label);
                look.BloomController.AddOverride(3.5f, Rank, Label);
                Edges(look, 0.25f);
                Hurry(Singleton<EyelidOverlay>.Instance.OpenMultiplier, Calm);
                camera.FoVChangeSmoother.AddOverride(-6f, 1, Label);
                camera.SmoothLookSmoother.AddOverride(0.7f, 1, Label);
                volume.AddOverride(0.4f, 1, Label);
                pitch.AddOverride(0.6f, 1, Label);
                steps.Add(new FloatStack.StackEntry(Label, _heroinSpeed, FloatStack.EStackMode.Multiplicative, 0));
                break;
        }
        Singleton<MusicManager>.Instance.SetMusicDistorted(true);
        Singleton<AudioManager>.Instance.SetDistorted(true);
    }

    private static void End(Player player, High high)
    {
        Unlook(player.Avatar, high);
        if (!player.IsOwner) return;
        var look = Singleton<PostProcessingManager>.Instance;
        var camera = PlayerSingleton<PlayerCamera>.Instance;
        foreach (var smoother in new[]
                 {
                     look.ChromaticAberrationController, look.SaturationController, look.BloomController, Singleton<EnvironmentFX>.Instance.FogEndDistanceController, camera.FoVChangeSmoother,
                     camera.SmoothLookSmoother, camera.HeartbeatSoundController.VolumeController, camera.HeartbeatSoundController.PitchController, Singleton<EyelidOverlay>.Instance.OpenMultiplier,
                 }) smoother.RemoveOverride(Label);
        foreach (var (what, speed) in Hurried) what.SetSmoothingSpeed(speed);
        Hurried.Clear();
        if (high == High.Mdma) look.ColorFilterController.SmoothingSpeed = _colours;
        look.ColorFilterController.RemoveOverride(Label);
        if (high == High.Heroin) Edges(look, -0.25f);
        PlayerSingleton<PlayerMovement>.Instance.MoveSpeedMultiplierStack.Remove(Label);
        Singleton<MusicManager>.Instance.SetMusicDistorted(false);
        Singleton<AudioManager>.Instance.SetDistorted(false);
    }

    private static void Hurry(FloatSmoother what, float speed)
    {
        Hurried.Add((what, what.SmoothingSpeed));
        what.SetSmoothingSpeed(speed);
    }

    /// <summary>Who crouches gets darker edges too, and goes back to these.</summary>
    private static void Edges(PostProcessingManager look, float darker)
    {
        look.Vig_DefaultIntensity += darker;
        look.ResetVignette();
    }

    private static void Begin(NPC who, High high)
    {
        Look(who.Avatar, high);
        if (Pace(high) is not { } pace) return;
        who.Movement.SpeedController.SetSpeedMultiplier(pace.Walk);
        who.TryCast<Employee>()?.WorkSpeedController.Add(new FloatStack.StackEntry(Label, pace.Work, FloatStack.EStackMode.Multiplicative, 0));
    }

    private static void End(NPC who, High high)
    {
        Unlook(who.Avatar, high);
        if (Pace(high) == null) return;
        who.Movement.SpeedController.SetSpeedMultiplier(1f);
        who.TryCast<Employee>()?.WorkSpeedController.Remove(Label);
    }

    /// <summary>Cocaine gives 1.25 and 1.2.</summary>
    private static (float Walk, float Work)? Pace(High high) => high switch { High.Mdma => (1.15f, 1.1f), High.Heroin => (0.7f, 0.75f), _ => null };

    private static void Safely(ProductItemInstance product, Action<High> what)
    {
        if (!_on || Of(product.ID) is not (var high and not High.None)) return;
        try
        {
            what(high);
        }
        catch (Exception e)
        {
            MelonLogger.Error($"Grosseto: {product.ID} does not feel like it should: {e}");
        }
    }

    // Before the effects mixed into it, as in the game: where both touch the same thing the effect has the last word.
    [HarmonyPatch(typeof(ProductItemInstance), nameof(ProductItemInstance.ApplyEffectsToPlayer))]
    private static class PlayerBegins
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ProductItemInstance __instance, Player player) => Safely(__instance, high => Begin(player, high));
    }

    [HarmonyPatch(typeof(ProductItemInstance), nameof(ProductItemInstance.ClearEffectsFromPlayer))]
    private static class PlayerEnds
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ProductItemInstance __instance, Player Player) => Safely(__instance, high => End(Player, high));
    }

    [HarmonyPatch(typeof(ProductItemInstance), nameof(ProductItemInstance.ApplyEffectsToNPC))]
    private static class PersonBegins
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ProductItemInstance __instance, NPC npc) => Safely(__instance, high => Begin(npc, high));
    }

    [HarmonyPatch(typeof(ProductItemInstance), nameof(ProductItemInstance.ClearEffectsFromNPC))]
    private static class PersonEnds
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ProductItemInstance __instance, NPC npc) => Safely(__instance, high => End(npc, high));
    }
}
