using GrossetoMod.Core.Gear;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Game;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.Noise;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;

namespace GrossetoMod.Modules;

/// <summary>The submachine gun: while the button is held the game's own gun is told that the next shot waits. Switched off, it fires one round a click.</summary>
internal sealed class SmgModule : IGameModule
{
    private readonly MelonLogger.Instance _log;
    private readonly BurstGun _rules;
    private readonly SmgItem _item;
    private bool _firing;
    private int _rounds;
    private float _quiet;

    public SmgModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        (_log, _rules) = (log, config.Smg);
        _item = new SmgItem(log, texts, _rules, config.SmgPrice, config.SmgMagazinePrice);
    }

    public ModuleId Id => ModuleId.Smg;

    public void RegisterItems(string moment) => _item.Register(moment);

    public void OnStart()
    {
        _item.Register("late");
        _log.Msg($"Module Smg: started, {_rules.PerMinute} rounds a minute, damage {_rules.Damage}");
    }

    public void OnUpdate()
    {
        _quiet += UnityEngine.Time.deltaTime;
        if (Held() is not { } gun)
        {
            _firing = false;
            _rounds = 0;
            return;
        }
        var free = PlayerSingleton<PlayerCamera>.Instance.ActiveUIElementCount == 0 && !GameApi.PlayerIncapacitated;
        if (BurstGun.Goes(GameInput.GetButton(GameInput.ButtonCode.PrimaryClick), free, gun.Ammo))
        {
            gun.shotQueued = true;
            _firing = true;
        }
        else if (_firing)
        {
            // Nothing goes off after the finger is lifted.
            gun.shotQueued = false;
            _firing = false;
        }
        if (gun.Ammo < _rounds)
        {
            if (BurstGun.Starts(_quiet)) NoiseUtility.EmitNoise(gun.transform.position, ENoiseType.Gunshot, BurstGun.HeardFrom, Player.Local.gameObject);
            _quiet = 0f;
        }
        _rounds = gun.Ammo;
    }

    public void OnStop()
    {
        if (_firing && Held() is { } gun) gun.shotQueued = false;
        _firing = false;
        _log.Msg("Module Smg: stopped");
    }

    private static Equippable_RangedWeapon? Held()
    {
        var hand = PlayerSingleton<PlayerInventory>.Instance;
        if (hand == null || !hand.isAnythingEquipped) return null;
        var gun = hand.Equippable?.TryCast<Equippable_RangedWeapon>();
        return gun != null && SmgItem.Is(gun.weaponItem) ? gun : null;
    }
}
