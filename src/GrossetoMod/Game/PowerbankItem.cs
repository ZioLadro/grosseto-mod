using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Phone;
using HarmonyLib;
using Il2CppScheduleOne.AvatarFramework.Equipping;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Equipping;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.UI.Input;
using Il2CppScheduleOne.UI.Items;
using MelonLoader;
using S1API.Items;
using S1API.Shops;
using UnityEngine;
using Equippable = Il2CppScheduleOne.Equipping.Equippable;
using ItemInstance = Il2CppScheduleOne.ItemFramework.ItemInstance;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The powerbank is a copy of the game's pistol magazine, the item that holds a number: hand, save, network and the number in the
/// corner stay the game's. Registered even when it is switched off, or saves that hold one would refer to an unknown item.
/// </summary>
internal sealed class PowerbankItem
{
    private const string Template = "m1911mag", Model = "Magazine", OurPrompt = "GrossetoPowerbank", PhoneInHand = "Avatar/Equippables/Phone_Lowered";
    /// <summary>A product of the game, for its prompt: the button to hold down.</summary>
    private const string Consumed = "ogkush";

    private static IntegerItemDefinition? _made;
    private static GameObject? _store;
    private static InputPromptsData? _prompt;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _price;
    private bool _prompting;

    public PowerbankItem(MelonLogger.Instance log, Localizer texts, float price) => (_log, _texts, _price) = (log, texts, price);

    public static bool Is(ItemInstance? item) => item?.ID == Powerbank.Id;

    public void Register(string moment)
    {
        try
        {
            if (Il2CppScheduleOne.Registry.GetItem(Powerbank.Id) != null) return;
            if (_made == null) _made = Make();
            Singleton<Il2CppScheduleOne.Registry>.Instance.AddToRegistry(_made);
            // The texts of a copy are found through the item once the game knows it.
            var known = ItemManager.GetDefinition(Powerbank.Id)!;
            known.Name = _texts.Get("powerbank.name");
            known.Description = _texts.Get("powerbank.description");
            GameApi.KeepLoaded(Powerbank.Id);
            _log.Msg($"Powerbank registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Powerbank registration failed ({moment}): {e}");
        }
    }

    public void AddToShops()
    {
        if (ItemManager.GetDefinition(Powerbank.Id) is not { } item) return;
        ShopManager.AddToShops(item, "Gas-Mart (West)", "Gas-Mart (Central)");
        _log.Msg($"{Powerbank.Id} sold by: {string.Join(", ", ShopManager.FindShopsByItem(Powerbank.Id).Select(s => s.Name))}");
    }

    public static IntegerItemInstance? InHand =>
        PlayerSingleton<PlayerInventory>.InstanceExists && PlayerSingleton<PlayerInventory>.Instance.isAnythingEquipped
        && PlayerSingleton<PlayerInventory>.Instance.EquippedItem is { } held && Is(held) ? held.TryCast<IntegerItemInstance>() : null;

    /// <summary>At home those in the player's pockets fill up.</summary>
    public static void Refill(int percent)
    {
        if (percent <= 0) return;
        var slots = PlayerSingleton<PlayerInventory>.Instance.hotbarSlots;
        for (var i = 0; i < slots.Count; i++)
            if (slots[i].ItemInstance is { } item && Is(item) && item.TryCast<IntegerItemInstance>() is { } bank && bank.Value < Powerbank.Full)
                bank.SetValue(Math.Min(Powerbank.Full, bank.Value + percent));
    }

    /// <summary>The game's prompt for what is consumed by holding the button, with a word of ours.</summary>
    public void Prompt(bool on)
    {
        if (on == _prompting || !Singleton<InputPromptsManager>.InstanceExists) return;
        var manager = Singleton<InputPromptsManager>.Instance;
        if (on)
        {
            if (_prompt == null)
            {
                var game = Il2CppScheduleOne.Registry.GetItem(Consumed)?.Equippable?.TryCast<Il2CppScheduleOne.Product.Product_Equippable>()?._consumeInputPrompt;
                if (game == null || game.Descriptors.Count == 0) return;
                var word = Object.Instantiate(game.Descriptors[0]);
                word.hideFlags = HideFlags.HideAndDontSave;
                _prompt = Object.Instantiate(game);
                _prompt.hideFlags = HideFlags.HideAndDontSave;
                _prompt.Id = OurPrompt;
                _prompt.Descriptors = new Il2CppSystem.Collections.Generic.List<InputPromptsDescriptorData>();
                _prompt.Descriptors.Add(word);
                var text = new LocalizableString();
                text.SetNonLocalizedString(_texts.Get("powerbank.use"));
                text.SetMode(LocalizableString.EMode.NonLocalized);
                word._displayName = text;
            }
            manager.LoadModule(_prompt, _prompt.Position, "");
        }
        else manager.UnloadModule(OurPrompt);
        _prompting = on;
    }

    private IntegerItemDefinition Make()
    {
        var original = Il2CppScheduleOne.Registry.GetItem(Template).Cast<IntegerItemDefinition>();
        _store = new GameObject("GrossetoPowerbank");
        Object.DontDestroyOnLoad(_store);
        _store.SetActive(false);
        var made = Object.Instantiate(original);
        made.name = "GrossetoPowerbank";
        made._id = Powerbank.Id;
        made.BasePurchasePrice = _price;
        made.DefaultValue = Powerbank.Full;
        made.StackLimit = 1;
        made.RequiresLevelToPurchase = false;
        made.legalStatus = Il2CppScheduleOne.Core.Items.Framework.ELegalStatus.Legal;
        made.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        var held = Dressed(original.Equippable.gameObject, "Equippable").GetComponent<Equippable_Viewmodel>();
        // Upright, its lights towards who holds it.
        (held.localPosition, held.localEulerAngles, held.localScale) = (V(0.13f, -0.11f, 0.3f), V(-62f, -18f, 0f), Vector3.one * 0.8f);
        // Seen by the others it is a small dark thing in the hand, like the phone.
        if (Resources.Load<GameObject>(PhoneInHand)?.GetComponent<AvatarEquippable>() is { } phone) held.AvatarEquippable = phone;
        made.Equippable = held;
        made.StoredItem = Dressed(original.StoredItem.gameObject, "Stored").GetComponent<StoredItem>();
        made._icon = ItemPhotos.Of(Powerbank.Id, () =>
        {
            var model = new GameObject("GrossetoPowerbankPhoto");
            Draw(model.transform);
            model.transform.rotation = Quaternion.Euler(-62f, 200f, 0f);
            return model;
        }, 1f);
        return made;
    }

    private static GameObject Dressed(GameObject original, string name)
    {
        var made = Object.Instantiate(original, _store!.transform);
        made.name = "GrossetoPowerbank_" + name;
        foreach (var lods in made.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lods);
        foreach (var old in made.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(old);
        var place = made.transform.Find(Model);
        place.localRotation = Quaternion.identity;
        Draw(place);
        return made;
    }

    /// <summary>A flat block that lies down, 8 by 14 centimetres, with its short cable folded on one end.</summary>
    private static void Draw(Transform parent)
    {
        Color shell = new(0.33f, 0.35f, 0.39f), stripe = new(0.36f, 0.86f, 0.18f), metal = new(0.72f, 0.73f, 0.75f);
        new Shapes().Loft(1, 0.35f, (V(0f, 0f, 0f), 0.066f, 0.036f), (V(0f, 0.004f, 0f), 0.07f, 0.04f), (V(0f, 0.018f, 0f), 0.07f, 0.04f), (V(0f, 0.022f, 0f), 0.066f, 0.036f)).Stand(parent, "Shell", shell);
        var lights = new Shapes();
        for (var i = 0; i < 4; i++) lights.Box(V(-0.018f + 0.012f * i, 0.0225f, 0.05f), V(0.007f, 0.002f, 0.004f));
        // The bolt of the chargers, in two strokes.
        lights.Sweep(new[] { V(0.01f, 0.0225f, 0.024f), V(-0.008f, 0.0225f, -0.004f), V(0.009f, 0.0225f, 0f), V(-0.009f, 0.0225f, -0.03f) }, 0.004f, 0.001f, _ => Vector3.up);
        lights.Stand(parent, "Lights", stripe);
        new Shapes().Box(V(-0.014f, 0.011f, 0.0705f), V(0.014f, 0.007f, 0.003f)).Box(V(0.014f, 0.011f, 0.0705f), V(0.014f, 0.007f, 0.003f)).Stand(parent, "Ports", metal);
        new Shapes().Sweep(Shapes.Curve(5, V(-0.014f, 0.011f, 0.072f), V(-0.016f, 0.011f, 0.1f), V(0.02f, 0.011f, 0.108f), V(0.044f, 0.011f, 0.085f), V(0.047f, 0.011f, 0.03f)), 0.0035f, 0.0035f, sides: 6)
            .Box(V(0.047f, 0.011f, 0.02f), V(0.009f, 0.007f, 0.022f)).Stand(parent, "Cable", new Color(0.8f, 0.81f, 0.83f));
    }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    [HarmonyPatch(typeof(IntegerItemUI), nameof(IntegerItemUI.UpdateUI))]
    private static class PercentPatch
    {
        private static void Postfix(IntegerItemUI __instance)
        {
            if (__instance.Destroyed || !Is(__instance.integerItemInstance)) return;
            __instance.ValueLabel.text = __instance.integerItemInstance.Value + "%";
            // Three figures would cover the number of the slot.
            __instance.ValueLabel.fontSize = 12;
        }
    }
}
