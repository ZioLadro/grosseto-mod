using GrossetoMod.Core.Gear;
using GrossetoMod.Core.Localization;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.Storage;
using MelonLoader;
using S1API.Items;
using UnityEngine;
using ItemInstance = Il2CppScheduleOne.ItemFramework.ItemInstance;
using Equippable = Il2CppScheduleOne.Equipping.Equippable;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The submachine gun and its magazine are copies of the game's pistol: hands, gestures, shots, hits, save and network stay the game's.
/// Registered even when it is switched off, or saves that hold one would refer to an unknown item.
/// </summary>
internal sealed class SmgItem
{
    private const string Template = "m1911", MagazineTemplate = "m1911mag";
    private const string Gun = "M1911", Fixed = "1911", Slide = "1911/Slide", Clip = "Magazine";
    /// <summary>How much longer than the pistol the barrel is.</summary>
    private const float Longer = 0.085f;

    private static IntegerItemDefinition? _gun, _magazine;
    private static GameObject? _store;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly BurstGun _rules;
    private readonly float _price, _magazinePrice;

    public SmgItem(MelonLogger.Instance log, Localizer texts, BurstGun rules, float price, float magazinePrice) =>
        (_log, _texts, _rules, _price, _magazinePrice) = (log, texts, rules, price, magazinePrice);

    public static bool Is(ItemInstance? item) => item?.ID == BurstGun.Id;

    public void Register(string moment)
    {
        try
        {
            if (Il2CppScheduleOne.Registry.GetItem(BurstGun.Id) != null) return;
            if (_gun == null || _magazine == null) Make();
            Add(_magazine!, "smg.magazine");
            Add(_gun!, "smg");
            _log.Msg($"Submachine gun registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Submachine gun registration failed ({moment}): {e}");
        }
    }

    private void Add(IntegerItemDefinition item, string text)
    {
        Singleton<Il2CppScheduleOne.Registry>.Instance.AddToRegistry(item);
        // The texts of a copy are found through the item once the game knows it.
        var known = ItemManager.GetDefinition(item.ID)!;
        known.Name = _texts.Get(text + ".name");
        known.Description = _texts.Get(text + ".description");
        GameApi.KeepLoaded(item.ID);
    }

    private void Make()
    {
        var pistol = Il2CppScheduleOne.Registry.GetItem(Template).Cast<IntegerItemDefinition>();
        var clip = Il2CppScheduleOne.Registry.GetItem(MagazineTemplate).Cast<IntegerItemDefinition>();
        _store = new GameObject("GrossetoSmg");
        Object.DontDestroyOnLoad(_store);
        _store.SetActive(false);
        // Our magazine is drawn where it sits in the gun: elsewhere it goes on the same spot of the game's one.
        var seat = pistol.StoredItem.transform.Find(Gun).Find(Clip);

        _magazine = Copy(clip, BurstGun.MagazineId, "GrossetoSmgMagazine", _magazinePrice);
        _magazine.Equippable = Clone(clip.Equippable.gameObject, "Magazine_Equippable").GetComponent<Equippable>();
        DressMagazine(_magazine.Equippable.transform.Find(Clip), seat);
        _magazine.StoredItem = Clone(clip.StoredItem.gameObject, "Magazine_Stored").GetComponent<StoredItem>();
        DressMagazine(_magazine.StoredItem.transform.Find(Clip), seat);
        var lying = _magazine.StoredItem.transform;
        _magazine._icon = ItemPhotos.Of(BurstGun.MagazineId, () => Alone(lying.Find(Clip), Quaternion.Euler(300f, 150f, 20f)));

        _gun = Copy(pistol, BurstGun.Id, "GrossetoSmg", _price);
        var held = Clone(pistol.Equippable.gameObject, "Equippable").GetComponent<Equippable_RangedWeapon>();
        Dress(held.transform.Find(Gun));
        held.Magazine = _magazine;
        held.MagazineSize = BurstGun.Rounds;
        held.FireCooldown = _rules.Cooldown;
        held.Damage = _rules.Damage;
        held.ImpactForce = 60f;
        // Every round opens the spread a little, a long burst all of it.
        (held.MinSpread, held.MaxSpread, held.AccuracyDropPerShot) = (5f, 14f, 0.22f);
        held.FireSound._pitchMultiplier = 1.2f;
        _gun.Equippable = held;
        _gun.StoredItem = Clone(pistol.StoredItem.gameObject, "Stored").GetComponent<StoredItem>();
        var stored = _gun.StoredItem.transform.Find(Gun);
        Dress(stored);
        _gun._icon = ItemPhotos.Of(BurstGun.Id, () => Alone(stored, Quaternion.Euler(30f, 120f, 0f)));
    }

    private static IntegerItemDefinition Copy(IntegerItemDefinition original, string id, string name, float price)
    {
        var made = Object.Instantiate(original);
        made.name = name;
        made._id = id;
        made.BasePurchasePrice = price;
        made.DefaultValue = BurstGun.Rounds;
        made.RequiresLevelToPurchase = true;
        made.RequiredRank = new FullRank(ERank.Shot_Caller, 1);
        made.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        return made;
    }

    private static GameObject Clone(GameObject original, string name)
    {
        var made = Object.Instantiate(original, _store!.transform);
        made.name = "GrossetoSmg_" + name;
        return made;
    }

    private static GameObject Alone(Transform piece, Quaternion turned)
    {
        var model = Object.Instantiate(piece.gameObject);
        model.transform.rotation = turned;
        return model;
    }

    /// <summary>In the pistol the muzzle is towards -z and the grip goes down. What the game moves, the slide and the magazine, takes our pieces along.</summary>
    private static void Dress(Transform gun)
    {
        Undress(gun.Find(Fixed));
        Undress(gun.Find(Clip));
        Color steel = new(0.33f, 0.34f, 0.36f), black = new(0.12f, 0.12f, 0.13f), bright = new(0.6f, 0.61f, 0.63f);

        var body = gun.Find(Fixed);
        new Shapes()
            .Loft(2, 0.25f, (V(0f, 0.052f, -0.13f), 0.018f, 0.024f), (V(0f, 0.052f, 0.1f), 0.018f, 0.024f))
            .Loft(2, 0.2f, (V(0f, 0.052f, 0.1f), 0.015f, 0.02f), (V(0f, 0.05f, 0.112f), 0.012f, 0.016f))
            // The sights.
            .Box(V(0f, 0.081f, -0.12f), V(0.004f, 0.014f, 0.008f))
            .Box(V(-0.007f, 0.08f, 0.085f), V(0.005f, 0.012f, 0.01f)).Box(V(0.007f, 0.08f, 0.085f), V(0.005f, 0.012f, 0.01f))
            .Stand(body, "Receiver", steel);
        new Shapes()
            .Sweep(new[] { V(0f, 0.054f, -0.125f), V(0f, 0.054f, -0.195f) }, 0.0095f, 0.0095f, sides: 8)
            .Sweep(new[] { V(0f, 0.054f, -0.128f), V(0f, 0.054f, -0.142f) }, 0.014f, 0.014f, sides: 8)
            // The port that throws the cases, and the trigger.
            .Box(V(0.0175f, 0.056f, 0.02f), V(0.003f, 0.018f, 0.05f))
            .Sweep(Shapes.Curve(3, V(0f, 0.03f, 0.018f), V(0f, 0.016f, 0.012f), V(0f, 0.006f, 0.017f)), 0.003f, 0.0025f, _ => Vector3.forward)
            .Stand(body, "Barrel", bright);
        new Shapes()
            .Loft(1, 0.5f, (V(0f, -0.066f, 0.089f), 0.026f, 0.0135f), (V(0f, 0.03f, 0.055f), 0.028f, 0.0145f))
            // Handguard and trigger guard.
            .Loft(2, 0.3f, (V(0f, 0.02f, -0.125f), 0.015f, 0.01f), (V(0f, 0.018f, -0.03f), 0.015f, 0.013f))
            .Sweep(Shapes.Curve(3, V(0f, 0.028f, -0.03f), V(0f, 0.004f, -0.018f), V(0f, -0.004f, 0.01f), V(0f, 0.004f, 0.04f)), 0.005f, 0.002f, _ => Vector3.up)
            // The stock, folded along the side.
            .Sweep(Shapes.Curve(3, V(-0.022f, 0.062f, 0.105f), V(-0.022f, 0.062f, 0.02f), V(-0.022f, 0.062f, -0.075f), V(-0.022f, 0.036f, -0.085f), V(-0.022f, 0.032f, 0.02f), V(-0.022f, 0.034f, 0.095f)), 0.003f, 0.003f, _ => Vector3.right)
            .Stand(body, "Grip", black);
        // The knob on top runs back and forth with every round.
        Follow(new Shapes().Box(V(0f, 0.079f, -0.03f), V(0.011f, 0.008f, 0.014f)).Box(V(0f, 0.086f, -0.03f), V(0.016f, 0.007f, 0.016f)).Stand(gun, "Bolt", bright), gun.Find(Slide));
        foreach (var piece in Magazine(gun)) Follow(piece, gun.Find(Clip));

        foreach (var name in new[] { "MuzzlePoint", "Smoke Particles", "Muzzle Flash" })
            if (gun.Find(name) is { } point && point != null) point.localPosition += Vector3.back * Longer;
    }

    private static void DressMagazine(Transform clip, Transform seat)
    {
        Undress(clip);
        foreach (var piece in Magazine(clip))
        {
            var back = Quaternion.Inverse(seat.localRotation);
            piece.transform.localRotation = back;
            piece.transform.localPosition = back * -seat.localPosition;
        }
    }

    /// <summary>Drawn as it sits in the grip, sticking out below.</summary>
    private static GameObject[] Magazine(Transform parent) => new[]
    {
        new Shapes().Loft(1, 0.2f, (V(0f, -0.145f, 0.117f), 0.019f, 0.0085f), (V(0f, 0.028f, 0.056f), 0.019f, 0.0085f)).Stand(parent, "Magazine", new Color(0.42f, 0.43f, 0.45f)),
        new Shapes().Loft(1, 0.2f, (V(0f, -0.155f, 0.12f), 0.023f, 0.0115f), (V(0f, -0.143f, 0.116f), 0.022f, 0.011f)).Stand(parent, "Magazine base", new Color(0.12f, 0.12f, 0.13f)),
    };

    private static void Undress(Transform root)
    {
        foreach (var lods in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lods);
        foreach (var old in root.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(old);
    }

    private static void Follow(GameObject piece, Transform mover) => piece.transform.SetParent(mover, true);

    private static Vector3 V(float x, float y, float z) => new(x, y, z);
}
