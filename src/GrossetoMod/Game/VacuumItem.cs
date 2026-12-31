using GrossetoMod.Core.Gear;
using GrossetoMod.Core.Localization;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts.WateringCan;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.UI.Items;
using MelonLoader;
using S1API.Items;
using UnityEngine;
using ItemInstance = Il2CppScheduleOne.ItemFramework.ItemInstance;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The vacuum cleaner is a copy of the game's trash grabber: the litter inside, the save, the network and the way it is emptied stay the game's.
/// Registered even when it is switched off, or saves that hold one would refer to an unknown item.
/// </summary>
internal sealed class VacuumItem
{
    private const string Template = "trashgrabber";
    private const string Wand = "Trash Grabber", Tank = "Small Bin";

    private static Suction _rules = new(60, 3f, 25f);
    private static TrashGrabberDefinition? _made;
    private static GameObject? _store;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _price;

    public VacuumItem(MelonLogger.Instance log, Localizer texts, float price, Suction rules)
    {
        (_log, _texts, _price) = (log, texts, price);
        _rules = rules;
    }

    public static bool Is(ItemInstance? item) => item?.ID == Suction.Id;

    public void Register(string moment)
    {
        try
        {
            if (Il2CppScheduleOne.Registry.GetItem(Suction.Id) != null) return;
            if (_made == null) _made = Make();
            Singleton<Il2CppScheduleOne.Registry>.Instance.AddToRegistry(_made);
            // The texts of a copy are found through the item once the game knows it.
            var known = ItemManager.GetDefinition(Suction.Id)!;
            known.Name = _texts.Get("vacuum.name");
            known.Description = _texts.Get("vacuum.description");
            GameApi.KeepLoaded(Suction.Id);
            _log.Msg($"Vacuum cleaner registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Vacuum cleaner registration failed ({moment}): {e}");
        }
    }

    private TrashGrabberDefinition Make()
    {
        var original = Il2CppScheduleOne.Registry.GetItem(Template).Cast<TrashGrabberDefinition>();
        _store = new GameObject("GrossetoVacuum");
        Object.DontDestroyOnLoad(_store);
        _store.SetActive(false);
        var made = Object.Instantiate(original);
        made.name = "GrossetoVacuum";
        made._id = Suction.Id;
        made.BasePurchasePrice = _price;
        made.hideFlags |= HideFlags.DontUnloadUnusedAsset;

        var held = Object.Instantiate(original.Equippable.gameObject, _store.transform).GetComponent<Equippable_TrashGrabber>();
        held.name = "GrossetoVacuum_Equippable";
        Dress(held.transform);
        // The level of the litter, in the window of the tank.
        var tank = held.Bin;
        held.TrashContent = Level(tank, "Level", 0.01f);
        held.TrashContent_Min = Level(tank, "Level Min", 0.01f);
        held.TrashContent_Max = Level(tank, "Level Max", 1f);
        held.TrashContent_Min.gameObject.SetActive(false);
        held.TrashContent_Max.gameObject.SetActive(false);
        made.Equippable = held;

        var stored = Object.Instantiate(original.StoredItem.gameObject, _store.transform).GetComponent<StoredItem>();
        stored.name = "GrossetoVacuum_Stored";
        Dress(stored.transform);
        made.StoredItem = stored;
        made._icon = ItemPhotos.Of(Suction.Id, () => Alone(stored.transform));
        return made;
    }

    /// <summary>The tank with its hose: with the tube too it would be very small.</summary>
    private static GameObject Alone(Transform stored)
    {
        var model = Object.Instantiate(stored.Find(Tank).gameObject);
        model.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
        return model;
    }

    /// <summary>Our pieces in place of the stick and of the bin, which stay there unseen: the game moves them.</summary>
    private static void Dress(Transform root)
    {
        foreach (var old in root.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(old);
        Color orange = new(0.85f, 0.38f, 0.1f), dark = new(0.13f, 0.13f, 0.14f), steel = new(0.55f, 0.57f, 0.6f);

        // Along z, from the hand to the ground.
        var wand = root.Find(Wand);
        Piece(wand, "Tube", steel, new Shapes().Sweep(new[] { V(0f, -0.06f, -0.2f), V(0f, -0.06f, 0.76f) }, 0.03f, 0.03f, sides: 8));
        Piece(wand, "Grip", dark, new Shapes()
            .Sweep(new[] { V(0f, -0.06f, -0.42f), V(0f, -0.06f, -0.18f) }, 0.042f, 0.042f, sides: 8)
            .Sweep(new[] { V(0f, -0.06f, 0.18f), V(0f, -0.06f, 0.24f) }, 0.038f, 0.038f, sides: 8)
            .Sweep(Shapes.Curve(5, V(0f, -0.06f, -0.4f), V(-0.02f, -0.1f, -0.62f), V(-0.12f, -0.34f, -0.72f), V(-0.3f, -0.7f, -0.6f)), 0.045f, 0.045f, sides: 8));
        Piece(wand, "Nozzle", orange, new Shapes().Loft(2, 0.3f, (V(0f, -0.06f, 0.72f), 0.04f, 0.04f), (V(0f, -0.065f, 0.84f), 0.085f, 0.045f), (V(0f, -0.075f, 1.02f), 0.13f, 0.045f)));
        Piece(wand, "Mouth", dark, new Shapes().Loft(2, 0.3f, (V(0f, -0.075f, 1.015f), 0.115f, 0.032f), (V(0f, -0.075f, 1.025f), 0.115f, 0.032f)));

        var tank = root.Find(Tank);
        Piece(tank, "Drum", orange, new Shapes().Loft(1, 1f, (V(0f, 0.06f, 0f), 0.23f, 0.23f), (V(0f, 0.12f, 0f), 0.25f, 0.25f), (V(0f, 0.7f, 0f), 0.25f, 0.25f))
            .Loft(1, 1f, (V(0f, 0.76f, 0f), 0.24f, 0.24f), (V(0f, 0.84f, 0f), 0.2f, 0.2f), (V(0f, 0.88f, 0f), 0.13f, 0.13f)));
        Piece(tank, "Motor", dark, new Shapes()
            .Loft(1, 1f, (V(0f, 0.7f, 0f), 0.265f, 0.265f), (V(0f, 0.76f, 0f), 0.265f, 0.265f))
            .Sweep(Shapes.Curve(5, V(-0.11f, 0.85f, 0f), V(-0.08f, 0.96f, 0f), V(0.08f, 0.96f, 0f), V(0.11f, 0.85f, 0f)), 0.025f, 0.018f, _ => Vector3.up)
            // The hose goes away to the right, towards the hand.
            .Sweep(Shapes.Curve(5, V(0.2f, 0.56f, 0f), V(0.36f, 0.55f, -0.04f), V(0.42f, 0.36f, -0.12f), V(0.4f, 0.04f, -0.2f)), 0.045f, 0.045f, sides: 8)
            // The window, towards who holds it, and the wheels.
            .Box(V(0f, 0.4f, -0.245f), V(0.12f, 0.46f, 0.03f))
            .Box(V(-0.17f, 0.04f, -0.12f), V(0.05f, 0.08f, 0.08f)).Box(V(0.17f, 0.04f, -0.12f), V(0.05f, 0.08f, 0.08f)).Box(V(-0.17f, 0.04f, 0.12f), V(0.05f, 0.08f, 0.08f)).Box(V(0.17f, 0.04f, 0.12f), V(0.05f, 0.08f, 0.08f)));
    }

    private static Transform Level(Transform tank, string name, float scale)
    {
        var level = new GameObject(name).transform;
        level.SetParent(tank, false);
        level.localPosition = V(0f, 0.19f, 0f);
        level.localScale = V(1f, scale, 1f);
        Piece(level, "Litter", new Color(0.62f, 0.56f, 0.4f), new Shapes().Box(V(0f, 0.21f, -0.255f), V(0.09f, 0.42f, 0.02f)));
        return level;
    }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static void Piece(Transform parent, string name, Color color, Shapes shape)
    {
        var piece = new GameObject("Grosseto " + name);
        piece.transform.SetParent(parent, false);
        piece.AddComponent<MeshFilter>().sharedMesh = shape.Build("GrossetoVacuum" + name);
        var paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
        paint.SetColor("_BaseColor", color);
        paint.SetFloat("_Smoothness", 0.25f);
        piece.AddComponent<MeshRenderer>().sharedMaterial = paint;
    }

    [HarmonyPatch(typeof(Equippable_TrashGrabber), nameof(Equippable_TrashGrabber.GetCapacity))]
    private static class CapacityPatch
    {
        private static void Postfix(Equippable_TrashGrabber __instance, ref int __result)
        {
            if (Is(__instance.trashGrabberInstance)) __result = _rules.Room(__instance.trashGrabberInstance.GetTotalSize());
        }
    }

    [HarmonyPatch(typeof(Equippable_TrashGrabber), nameof(Equippable_TrashGrabber.RefreshVisuals))]
    private static class LevelPatch
    {
        private static void Postfix(Equippable_TrashGrabber __instance)
        {
            if (!Is(__instance.trashGrabberInstance)) return;
            var full = _rules.Percent(__instance.trashGrabberInstance.GetTotalSize()) / 100f;
            __instance.TrashContent.localScale = Vector3.Lerp(__instance.TrashContent_Min.localScale, __instance.TrashContent_Max.localScale, full);
        }
    }

    [HarmonyPatch(typeof(TrashGrabberItemUI), nameof(TrashGrabberItemUI.UpdateUI))]
    private static class PercentPatch
    {
        private static void Postfix(TrashGrabberItemUI __instance)
        {
            if (!__instance.Destroyed && Is(__instance.trashGrabberInstance)) __instance.ValueLabel.text = _rules.Percent(__instance.trashGrabberInstance.GetTotalSize()) + "%";
        }
    }
}
