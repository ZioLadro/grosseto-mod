using GrossetoMod.Core.Map;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.NPCs.CharacterClasses;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.Vehicles;
using Il2CppScheduleOne.Vehicles.Modification;
using UnityEngine;
using Flat = System.Numerics.Vector2;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The paint screen of the game, with the car and the camera in our yard instead of the one of Hyland Point. No road
/// leads to Grosseto: the cars are fetched and sent back the way Marco recovers one that is stuck.
/// </summary>
internal static class PaintYard
{
    private static Transform? _bay, _eye, _marcosBay, _marcosEye;
    private static LandVehicle? _painted;
    private static EVehicleColor _before;
    private static float _since;
    private static (LandVehicle Car, Transform Place, float At, int Left)? _moved;

    /// <summary>The car of a player that stands in the yard, the nearest to the bay.</summary>
    public static LandVehicle? Here()
    {
        if (TownPlan.Map.Paint is not { } bay) return null;
        return Owned().Where(c => PaintShop.Holds(bay, At(c))).OrderBy(c => Flat.Distance(bay.Middle, At(c))).FirstOrDefault();
    }

    /// <summary>The car to fetch: the last one this player drove, or the first there is.</summary>
    public static LandVehicle? Away()
    {
        var here = Here();
        var away = Owned().Where(c => here == null || c.Pointer != here.Pointer).ToList();
        var last = Player.Local != null ? Player.Local.LastDrivenVehicle : null;
        return away.FirstOrDefault(c => last != null && c.Pointer == last.Pointer) ?? away.FirstOrDefault();
    }

    public static void Fetch(LandVehicle car)
    {
        MakePlaces();
        Move(car, _bay!);
    }

    /// <summary>To the yard of Marco. False if the game has none.</summary>
    public static bool SendBack(LandVehicle car)
    {
        var marco = Object.FindObjectOfType<Marco>(true);
        if (marco == null || marco.VehicleRecoveryPoint == null) return false;
        Move(car, marco.VehicleRecoveryPoint);
        return true;
    }

    /// <summary>
    /// The game freezes the cars that are far away, and physics takes the jump of a frozen body for speed: it would shoot
    /// off as soon as it wakes. So it is woken first, and put back if it did not stay (somebody else may be moving it).
    /// </summary>
    private static void Move(LandVehicle car, Transform place)
    {
        Put(car, place);
        _moved = (car, place, Time.unscaledTime + 0.7f, 3);
    }

    private static void Put(LandVehicle car, Transform place)
    {
        car.Rb.isKinematic = false;
        car.Rb.velocity = car.Rb.angularVelocity = Vector3.zero;
        car.AlignTo(place, EParkingAlignment.RearToKerb, true);
    }

    private static void Follow()
    {
        if (_moved is not { } m || Time.unscaledTime < m.At) return;
        _moved = null;
        if (m.Car == null || m.Place == null || m.Car.IsOccupied || (m.Car.transform.position - m.Place.position).magnitude < 5f) return;
        Put(m.Car, m.Place);
        if (m.Left > 1) _moved = (m.Car, m.Place, Time.unscaledTime + 0.7f, m.Left - 1);
    }

    public static bool Paint(LandVehicle car)
    {
        if (!Singleton<VehicleModMenu>.InstanceExists || Singleton<VehicleModMenu>.Instance is not { IsOpen: false, openCloseRoutine: null } menu) return false;
        MakePlaces();
        if (_marcosBay == null) (_marcosBay, _marcosEye) = (menu.VehiclePosition, menu.CameraPosition);
        (menu.VehiclePosition, menu.CameraPosition) = (_bay, _eye);
        (_painted, _before, _since) = (car, car.OwnedColor, Time.unscaledTime);
        menu.Open(car);
        return true;
    }

    /// <summary>Every frame: gives the screen back to Marco once it is closed. True when that happens after a colour was paid.</summary>
    public static bool Update()
    {
        Follow();
        if (_marcosBay == null) return false;
        if (!Singleton<VehicleModMenu>.InstanceExists)
        {
            Forget();
            return false;
        }
        if (Time.unscaledTime <= _since + 1f || Singleton<VehicleModMenu>.Instance is not { IsOpen: false, openCloseRoutine: null }) return false;
        var paid = _painted != null && _painted.OwnedColor != _before;
        GiveBack();
        return paid;
    }

    public static void Stop()
    {
        if (_marcosBay == null || !Singleton<VehicleModMenu>.InstanceExists) return;
        if (Singleton<VehicleModMenu>.Instance.IsOpen) Singleton<VehicleModMenu>.Instance.Close();
        GiveBack();
    }

    public static void Forget()
    {
        _moved = null;
        _marcosBay = _marcosEye = null;
        _painted = null;
    }

    private static void GiveBack()
    {
        var menu = Singleton<VehicleModMenu>.Instance;
        (menu.VehiclePosition, menu.CameraPosition) = (_marcosBay, _marcosEye);
        Forget();
    }

    private static IEnumerable<LandVehicle> Owned()
    {
        if (!NetworkSingleton<VehicleManager>.InstanceExists) yield break;
        var all = NetworkSingleton<VehicleManager>.Instance.AllVehicles;
        for (var i = 0; i < all.Count; i++)
            if (all[i] is { IsPlayerOwned: true } car && car != null && !TownCars.IsOurs(car)) yield return car;
    }

    private static Flat At(LandVehicle car) => new(car.transform.position.x - TownWorld.Origin.x, car.transform.position.z - TownWorld.Origin.z);

    private static void MakePlaces()
    {
        if (_bay != null && _eye != null) return;
        var bay = TownPlan.Map.Paint!;
        _bay = new GameObject("GrossetoMod_PaintBay").transform;
        _bay.SetPositionAndRotation(TownWorld.ToWorld(bay.Rear), Quaternion.Euler(0f, bay.Degrees, 0f));
        _eye = new GameObject("GrossetoMod_PaintEye").transform;
        _eye.SetPositionAndRotation(TownWorld.ToWorld(bay.Eye), Quaternion.LookRotation(TownWorld.ToWorld(bay.Target) - TownWorld.ToWorld(bay.Eye)));
    }
}
