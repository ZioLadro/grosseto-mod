using GrossetoMod.Core.Gear;
using HarmonyLib;
using Il2CppScheduleOne.Clothing;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Product.Packaging;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Items;
using UnityEngine;
using Object = UnityEngine.Object;
using SlotList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.ItemFramework.ItemSlot>;

namespace GrossetoMod.Game;

/// <summary>
/// What is in the bag. The game keeps, on the host, a copy of everybody's pockets and writes it in the save: the bag comes after them.
/// Without the mod the game leaves out what is beyond the pockets. All this works also with the module switched off, or a save would empty the bags.
/// </summary>
internal static class BagSlots
{
    private static readonly List<ItemSlot> Slots = new();
    private static GameObject? _holder;
    private static StorageEntity? _owner;
    private static bool _arrest;

    /// <summary>The module is running: the bag can be worn, opened and searched.</summary>
    public static bool Active { get; set; }

    public static IReadOnlyList<ItemSlot> Mine
    {
        get
        {
            while (Slots.Count < Bags.Most)
            {
                var index = Bags.GamePockets + Slots.Count;
                var slot = new ItemSlot();
                // Cash has its own pocket: the game would take the one in the bag for the whole of it when it loads.
                var never = new Il2CppSystem.Collections.Generic.List<string>();
                never.Add("cash");
                slot.AddFilter(new ItemFilter_ID(never) { IsWhitelist = false });
                slot.onItemDataChanged = (Il2CppSystem.Action)(() => Changed(index, slot));
                Slots.Add(slot);
            }
            return Slots;
        }
    }

    public static Bag? Worn => Bags.Of(Player.Local?.Clothing?.GetClothingSlot(BagItems.Place)?.ItemInstance?.ID);

    public static int Open => Bags.Open(Worn, Mine.Select(s => s.ItemInstance != null).ToList());

    /// <summary>For as long as a save is loaded.</summary>
    public static void Forget()
    {
        Slots.Clear();
        _arrest = false;
    }

    /// <summary>The game's own window for containers.</summary>
    public static void Show(string title, string subtitle)
    {
        if (_owner == null)
        {
            _holder = new GameObject("GrossetoBagSlots") { hideFlags = HideFlags.HideAndDontSave };
            // It never wakes up: the game only asks it for its slots.
            _holder.SetActive(false);
            _owner = _holder.AddComponent<StorageEntity>();
        }
        _owner.ItemSlots = Some(Open);
        Singleton<StorageMenu>.Instance.Open(_owner.Cast<IItemSlotOwner>(), title, subtitle);
    }

    /// <summary>To the host, who may not have been told while the module was off.</summary>
    public static void Tell()
    {
        for (var i = 0; i < Mine.Count; i++)
            if (Mine[i].ItemInstance != null) Changed(Bags.GamePockets + i, Mine[i]);
        Hold();
    }

    private static SlotList Some(int count)
    {
        var list = new SlotList();
        for (var i = 0; i < count; i++) list.Add(Mine[i]);
        return list;
    }

    private static void Changed(int index, ItemSlot slot)
    {
        Hold();
        // A host without this version of the mod has no room for it.
        if (Player.Local != null && (Active || GameApi.Role != Core.Net.SessionRole.Client)) Player.Local.SetInventoryItem(index, slot.ItemInstance);
    }

    /// <summary>A bag cannot be taken off while there is something in it.</summary>
    private static void Hold() => Player.Local?.Clothing?.GetClothingSlot(BagItems.Place)?.SetIsRemovalLocked(Mine.Any(s => s.ItemInstance != null));

    [HarmonyPatch(typeof(Player), nameof(Player.Awake))]
    private static class PocketsPatch
    {
        private static void Postfix(Player __instance)
        {
            var pockets = __instance._inventory;
            var more = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ItemSlot>(pockets.Length + Bags.Most);
            for (var i = 0; i < more.Length; i++) more[i] = i < pockets.Length ? pockets[i] : new ItemSlot();
            __instance._inventory = more;
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.LoadInventory))]
    private static class LoadPatch
    {
        private static void Postfix(Player __instance, string __0)
        {
            if (!__instance.IsOwner || string.IsNullOrEmpty(__0) || !ItemSet.TryDeserialize(__0, out var set) || set.Items == null) return;
            for (var i = 0; i < Bags.Most && Bags.GamePockets + i < set.Items.Length; i++)
                if (set.Items[Bags.GamePockets + i] is { } item) Mine[i].SetStoredItem(item, true);
        }
    }

    /// <summary>One more place for clothes, on everybody: the game dresses, saves and sends it like the others.</summary>
    [HarmonyPatch(typeof(PlayerClothing), nameof(PlayerClothing.Awake))]
    private static class PlacePatch
    {
        private static void Postfix(PlayerClothing __instance)
        {
            if (__instance._clothingSlots.ContainsKey(BagItems.Place)) return;
            var slot = new ItemSlot();
            slot.SetSlotOwner(__instance.Cast<IItemSlotOwner>());
            slot.AddFilter(new ItemFilter_ClothingSlot(BagItems.Place));
            slot.onItemDataChanged = (Il2CppSystem.Action)(() => __instance.RefreshAppearance());
            __instance._clothingSlots.Add(BagItems.Place, slot);
        }
    }

    [HarmonyPatch(typeof(CharacterInterface), nameof(CharacterInterface.Open))]
    private static class CharacterPatch
    {
        /// <summary>Next to the jackets, one column further out.</summary>
        private const float Aside = 0.3f;

        private static void Prefix(CharacterInterface __instance)
        {
            var slots = __instance.ClothingSlots;
            var known = slots.FirstOrDefault(s => s.SlotType == BagItems.Place);
            if (known == null)
            {
                if (__instance.SlotAlignmentPoints.Count > 0) return;
                var like = slots.First(s => s.SlotType == EClothingSlot.Outerwear);
                known = Object.Instantiate(like.gameObject, like.transform.parent).GetComponent<ClothingSlotUI>();
                known.name = "Grosseto Bag";
                known.SlotType = BagItems.Place;
                __instance.ClothingSlots = slots.Append(known).ToArray();
                var display = Singleton<CharacterDisplay>.Instance;
                var from = display.AlignmentPoints.First(p => p.SlotType == EClothingSlot.Outerwear).Point;
                var point = new GameObject("Grosseto Bag").transform;
                point.SetParent(from.parent, false);
                point.localPosition = from.localPosition + Vector3.right * Aside;
                display.AlignmentPoints = display.AlignmentPoints.Append(new CharacterDisplay.SlotAlignmentPoint { SlotType = BagItems.Place, Point = point }).ToArray();
            }
            known.gameObject.SetActive(Active || Worn != null);
        }
    }

    [HarmonyPatch(typeof(ClothingSlotUI), nameof(ClothingSlotUI.Start))]
    private static class PlaceIconPatch
    {
        private static void Postfix(ClothingSlotUI __instance)
        {
            if (__instance.SlotType == BagItems.Place) __instance.SlotTypeImage.sprite = BagItems.Outline;
        }
    }

    [HarmonyPatch(typeof(ClothingItemUI), nameof(ClothingItemUI.UpdateUI))]
    private static class ItemIconPatch
    {
        private static void Postfix(ClothingItemUI __instance)
        {
            if (Bags.Of(__instance.itemInstance?.ID) != null) __instance.ClothingTypeIcon.sprite = BagItems.Outline;
        }
    }

    /// <summary>The officers look into the bag too: with the eyes of the game, for the things it looks for.</summary>
    [HarmonyPatch(typeof(BodySearchBehaviour), nameof(BodySearchBehaviour.DoesPlayerContainItemsOfInterest))]
    private static class InterestPatch
    {
        private static void Postfix(BodySearchBehaviour __instance, ref bool __result)
        {
            if (__result || !Active) return;
            foreach (var slot in Mine)
            {
                if (slot.ItemInstance is not { } item) continue;
                __result = item.TryCast<ProductItemInstance>() is { } product
                    ? product.AppliedPackaging == null || product.AppliedPackaging.StealthLevel <= __instance.MaxStealthLevel
                    : item.Definition.legalStatus != Il2CppScheduleOne.Core.Items.Framework.ELegalStatus.Legal;
                if (__result) return;
            }
        }
    }

    [HarmonyPatch(typeof(ArrestNoticeScreen), nameof(ArrestNoticeScreen.RecordCrimes))]
    private static class ArrestPatch
    {
        private static void Prefix() => _arrest = true;
        private static void Finalizer() => _arrest = false;
    }

    [HarmonyPatch(typeof(ArrestNoticeScreen), nameof(ArrestNoticeScreen.Open))]
    private static class ConfiscationPatch
    {
        private static void Prefix() => _arrest = true;
        private static void Finalizer() => _arrest = false;
    }

    [HarmonyPatch(typeof(PlayerInventory), nameof(PlayerInventory.GetAllInventorySlots))]
    private static class EverythingPatch
    {
        private static void Postfix(SlotList __result)
        {
            if (!_arrest || !Active) return;
            foreach (var slot in Mine) __result.Add(slot);
        }
    }

    /// <summary>The slots of the bag after the pockets, in the same game of hiding things.</summary>
    [HarmonyPatch(typeof(BodySearchScreen), nameof(BodySearchScreen.Open))]
    private static class SearchPatch
    {
        private static readonly List<ItemSlotUI> Views = new();
        private static Vector2 _start, _end;

        private static void Prefix(BodySearchScreen __instance, ref float searchTime)
        {
            var slots = __instance.slots;
            if (Views.Count == 0 || Views[0] == null)
            {
                Views.Clear();
                (_start, _end) = (__instance.SearchIndicatorStart.anchoredPosition, __instance.SearchIndicatorEnd.anchoredPosition);
                for (var i = 0; i < Bags.Most; i++) Views.Add(View(__instance));
            }
            for (var i = slots.Count - 1; i >= 0; i--)
                if (Views.Any(v => v.Pointer == slots[i].Pointer)) slots.RemoveAt(i);
            var count = Active ? Open : 0;
            for (var i = 0; i < Views.Count; i++)
            {
                Views[i].gameObject.SetActive(i < count);
                if (i >= count) continue;
                Views[i].AssignSlot(Mine[i]);
                slots.Add(Views[i]);
            }
            var grid = __instance.SlotContainer.GetComponent<UnityEngine.UI.GridLayoutGroup>();
            var wider = Vector2.right * (count * (grid.cellSize.x + grid.spacing.x) / 2f);
            __instance.SearchIndicatorStart.anchoredPosition = _start - wider;
            __instance.SearchIndicatorEnd.anchoredPosition = _end + wider;
            searchTime = Bags.SearchSeconds(searchTime, count);
        }

        private static ItemSlotUI View(BodySearchScreen screen)
        {
            var view = Object.Instantiate(screen.ItemSlotPrefab, screen.SlotContainer);
            view.name = "Grosseto Bag";
            var trigger = view.Rect.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            trigger.triggers = new Il2CppSystem.Collections.Generic.List<UnityEngine.EventSystems.EventTrigger.Entry>();
            void On(UnityEngine.EventSystems.EventTriggerType type, Action act)
            {
                var entry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = type };
                entry.callback.AddListener((UnityEngine.Events.UnityAction<UnityEngine.EventSystems.BaseEventData>)(Action<UnityEngine.EventSystems.BaseEventData>)(_ => act()));
                trigger.triggers.Add(entry);
            }
            On(UnityEngine.EventSystems.EventTriggerType.PointerDown, () => screen.SlotHeld(view));
            On(UnityEngine.EventSystems.EventTriggerType.PointerUp, () => screen.SlotReleased(view));
            return view;
        }
    }
}
