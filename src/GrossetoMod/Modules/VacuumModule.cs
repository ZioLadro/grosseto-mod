using GrossetoMod.Core.Gear;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Trash;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Modules;

/// <summary>The vacuum cleaner: while the right button is held, the litter in front comes to the nozzle and goes in as if it were picked up.</summary>
internal sealed class VacuumModule : IGameModule
{
    private const int MostAtOnce = 64;
    private const float FullSeconds = 5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Suction _rules;
    private readonly VacuumItem _item;
    private Il2CppReferenceArray<Collider>? _near;
    private AudioSource? _motor;
    private AudioClip? _hum;
    private float _nextFull;

    public VacuumModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        (_log, _texts, _rules) = (log, texts, config.Vacuum);
        _item = new VacuumItem(log, texts, config.VacuumPrice, _rules);
    }

    public ModuleId Id => ModuleId.Vacuum;

    public void RegisterItems(string moment) => _item.Register(moment);

    public void OnStart()
    {
        _item.Register("late");
        _near = new Il2CppReferenceArray<Collider>(MostAtOnce);
        _hum = Sfx.Motor();
        _motor = new GameObject("GrossetoMod_VacuumMotor").AddComponent<AudioSource>();
        _motor.playOnAwake = false;
        _motor.loop = true;
        _motor.clip = _hum;
        _log.Msg($"Module Vacuum: started, holds {_rules.Capacity}, reaches {_rules.Reach} m");
    }

    public void OnUpdate()
    {
        var held = Held();
        var on = held != null && PlayerSingleton<PlayerCamera>.Instance.ActiveUIElementCount == 0 && !GameApi.PlayerIncapacitated && GameInput.GetButton(GameInput.ButtonCode.SecondaryClick);
        Hum(on);
        if (!on) return;
        var room = _rules.Room(held!.trashGrabberInstance.GetTotalSize());
        if (room > 0) Pull(held, room);
        else if (Time.unscaledTime >= _nextFull)
        {
            _nextFull = Time.unscaledTime + FullSeconds;
            GameApi.Notify(_texts.Get("vacuum.full"));
        }
    }

    public void OnStop()
    {
        if (_motor != null) Object.Destroy(_motor.gameObject);
        if (_hum != null) Object.Destroy(_hum);
        _motor = null;
        _hum = null;
        _log.Msg("Module Vacuum: stopped");
    }

    private static Equippable_TrashGrabber? Held()
    {
        var hand = PlayerSingleton<PlayerInventory>.Instance;
        if (hand == null || !hand.isAnythingEquipped) return null;
        var held = hand.Equippable?.TryCast<Equippable_TrashGrabber>();
        return held != null && VacuumItem.Is(held.trashGrabberInstance) ? held : null;
    }

    private void Hum(bool on)
    {
        if (_motor == null) return;
        _motor.volume = Mathf.MoveTowards(_motor.volume, on ? 0.35f * GameApi.MasterVolume : 0f, Time.deltaTime * 2f);
        if (on && !_motor.isPlaying)
        {
            _motor.volume = 0f;
            _motor.Play();
        }
        else if (!on && _motor.isPlaying && _motor.volume <= 0f) _motor.Stop();
    }

    private void Pull(Equippable_TrashGrabber held, int room)
    {
        var eyes = PlayerSingleton<PlayerCamera>.Instance.transform;
        var (from, way) = (eyes.position, eyes.forward);
        // The nozzle: a little ahead and below the eyes.
        var mouth = from + way * 0.7f + eyes.right * 0.15f - eyes.up * 0.25f;
        var trash = 1 << LayerMask.NameToLayer("Trash");
        var count = Physics.OverlapSphereNonAlloc(from, _rules.Reach + 0.5f, _near!, trash, QueryTriggerInteraction.Ignore);
        var seen = new HashSet<IntPtr>();
        for (var i = 0; i < count && room > 0; i++)
        {
            var item = _near![i].GetComponentInParent<TrashItem>();
            if (item == null || !seen.Add(item.Pointer) || !item.CanGoInTrashContainer()) continue;
            var to = item.transform.position - from;
            if (!_rules.Pulls(to.magnitude, Vector3.Angle(way, to)) || Walled(from, item.transform.position)) continue;
            if ((item.transform.position - mouth).magnitude < Suction.Mouth || to.magnitude < Suction.Mouth)
            {
                room -= Math.Max(1, item.Size);
                held.PickupTrash(item);
                continue;
            }
            item._rigidbody.velocity = (mouth - item.transform.position).normalized * _rules.Speed(to.magnitude);
        }
    }

    /// <summary>Not through walls.</summary>
    private static bool Walled(Vector3 from, Vector3 to) =>
        Physics.Linecast(from, to + Vector3.up * 0.15f, out var hit, 1 << LayerMask.NameToLayer("Default") | 1 << LayerMask.NameToLayer("Terrain"), QueryTriggerInteraction.Ignore) && (hit.point - to).magnitude > 0.4f;
}
