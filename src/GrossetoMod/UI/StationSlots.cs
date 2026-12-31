using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Items;
using Il2CppScheduleOne.UI.Stations;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using SlotList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.ItemFramework.ItemSlot>;

namespace GrossetoMod.UI;

/// <summary>
/// The window of a station, made from a copy of the packaging station's: same slots to drag items into, same
/// button. What is in the slots belongs to the player and goes back to the pockets when the window closes.
/// </summary>
internal sealed class StationSlots
{
    private readonly GameObject _root, _container;
    private readonly GraphicRaycaster _raycaster;
    private readonly TMP_Text _hint;
    private readonly Button _begin;
    private readonly List<ItemSlotUI> _views = new();
    private readonly bool _outputStays;

    public ItemSlot First { get; } = new();
    public ItemSlot Second { get; } = new();
    public ItemSlot Output { get; } = new();

    /// <param name="second">Null for a station with a single ingredient.</param>
    /// <param name="outputStays">What is left in the output belongs to the machine.</param>
    public StationSlots(string title, string first, string? second, string output, string begin, Action onBegin, bool outputStays = false)
    {
        _outputStays = outputStays;
        var game = Resources.FindObjectsOfTypeAll<PackagingStationCanvas>().First(c => c.gameObject.scene.IsValid());
        _root = new GameObject("GrossetoStationUI");
        try
        {
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = game.GetComponent<Canvas>().sortingOrder;
            var scaler = _root.AddComponent<UnityEngine.UI.CanvasScaler>();
            var from = game.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = from.uiScaleMode;
            scaler.referenceResolution = from.referenceResolution;
            scaler.screenMatchMode = from.screenMatchMode;
            scaler.matchWidthOrHeight = from.matchWidthOrHeight;
            scaler.scaleFactor = from.scaleFactor;
            _raycaster = _root.AddComponent<GraphicRaycaster>();

            var source = game.transform.Find("Container");
            _container = Object.Instantiate(source.gameObject);
            _container.SetActive(false);
            _container.transform.SetParent(_root.transform, false);
            foreach (var panel in _container.GetComponents<Il2CppScheduleOne.UIContentPanel>()) Object.DestroyImmediate(panel);

            Text("Top/Title", title);
            _hint = Text("Top/Instructions", "");
            _hint.gameObject.SetActive(true);
            _hint.enabled = true;
            var mode = Find("Item Slots/ModeButton");
            foreach (var button in mode.GetComponents<Button>()) button.enabled = false;
            foreach (var part in new[] { "PackageLabel", "Unpackage" }) mode.Find(part).gameObject.SetActive(false);

            View("Product", First, first);
            View("Packaging", Second, second ?? "");
            View("Output", Output, output);
            if (second == null)
            {
                Find("Item Slots/Packaging").gameObject.SetActive(false);
                Find("Item Slots/Product").GetComponent<RectTransform>().anchoredPosition = Find("Item Slots/Packaging").GetComponent<RectTransform>().anchoredPosition;
            }
            Output.SetIsAddLocked(true);

            var start = Find("BeginButton");
            // They also carry the packaging station's own reaction.
            foreach (var trigger in start.GetComponents<Il2CppScheduleOne.UISelectable>()) Object.DestroyImmediate(trigger);
            foreach (var trigger in start.GetComponents<Il2CppScheduleOne.UITrigger>()) Object.DestroyImmediate(trigger);
            start.Find("Container/EmbeddedInputPrompt1").gameObject.SetActive(false);
            Text("BeginButton/Container/Text (TMP)", begin);
            _begin = start.GetComponent<Button>();
            _begin.onClick = new Button.ButtonClickedEvent();
            _begin.onClick.AddListener((UnityAction)onBegin);
        }
        catch
        {
            Object.Destroy(_root);
            throw;
        }
    }

    /// <summary>For what a station adds to the window: hidden and shown with it.</summary>
    public Transform Panel => _container.transform;

    public bool Visible => _container.activeSelf;

    public void Show()
    {
        _container.SetActive(true);
        var manager = Singleton<ItemUIManager>.Instance;
        manager.SetDraggingEnabled(true);
        if (!manager._raycasters.Contains(_raycaster)) manager.AddRaycaster(_raycaster);
        var ours = new SlotList();
        foreach (var view in _views)
            if (view.gameObject.activeSelf) ours.Add(view.assignedSlot);
        // Shift + click, as in the other stations.
        manager.EnableQuickMove(PlayerSingleton<PlayerInventory>.Instance.GetAllInventorySlots(), ours);
    }

    public void Hide()
    {
        _container.SetActive(false);
        if (!Singleton<ItemUIManager>.InstanceExists) return;
        var manager = Singleton<ItemUIManager>.Instance;
        manager.DisableQuickMove();
        manager.SetDraggingEnabled(false);
    }

    public void Say(string hint, bool canBegin)
    {
        if (_hint.text != hint) _hint.text = hint;
        _begin.interactable = canBegin;
    }

    public void Put(ItemInstance item)
    {
        Output.SetIsAddLocked(false);
        Output.AddItem(item, true);
        Output.SetIsAddLocked(true);
    }

    public static void Take(ItemSlot slot, int count)
    {
        if (slot.Quantity <= count) slot.ClearStoredInstance(true);
        else slot.ChangeQuantity(-count, true);
    }

    /// <summary>Everything left in the slots goes to the player, as far as it fits. What does not is returned.</summary>
    public List<ItemInstance> Empty()
    {
        var left = new List<ItemInstance>();
        if (_outputStays) Output.ClearStoredInstance(true);
        foreach (var slot in new[] { Output, First, Second })
        {
            if (slot.ItemInstance == null) continue;
            var item = slot.ItemInstance.GetCopy(slot.Quantity);
            slot.ClearStoredInstance(true);
            if (!GameApi.TryGiveAll(item)) left.Add(item);
        }
        return left;
    }

    /// <summary>What is in the slots would fit in the player's pockets.</summary>
    public bool PocketsHaveRoom()
    {
        var empty = GameApi.EmptyPockets;
        foreach (var slot in new[] { Output, First, Second })
            if (slot.ItemInstance != null && !(_outputStays && slot == Output) && !GameApi.FitsWithoutNewSlot(slot.ItemInstance, slot.Quantity) && --empty < 0) return false;
        return true;
    }

    public void Destroy()
    {
        Hide();
        if (Singleton<ItemUIManager>.InstanceExists) Singleton<ItemUIManager>.Instance._raycasters.Remove(_raycaster);
        foreach (var view in _views)
            if (view != null) view.ClearSlot();
        if (_root != null) Object.Destroy(_root);
    }

    private Transform Find(string path) => _container.transform.Find(path) ?? throw new InvalidOperationException($"the packaging station has no {path}");

    private TMP_Text Text(string path, string text)
    {
        var part = Find(path);
        // Or it would write the packaging station's text again.
        foreach (var translation in part.GetComponents<LocalizeStringEvent>()) Object.DestroyImmediate(translation);
        var label = part.GetComponent<TMP_Text>();
        label.text = text;
        return label;
    }

    private void View(string name, ItemSlot slot, string label)
    {
        Text($"Item Slots/{name}/Label", label);
        var view = Find("Item Slots/" + name).GetComponent<ItemSlotUI>();
        view.AssignSlot(slot);
        _views.Add(view);
    }
}
