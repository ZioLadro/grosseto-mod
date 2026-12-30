using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.UI.Phone.Delivery;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace GrossetoMod.Modules;

/// <summary>The supplier of Grosseto. He and the boxes are there also with the module off, see <see cref="TownDrops"/>.</summary>
internal sealed class SupplierModule : IGameModule
{
    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private float _next;
    private bool _failed;
    private IntPtr _told, _shown;

    public SupplierModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        _log = log;
        _texts = texts;
        FattoreNpc.Credit = config.SupplierCredit;
        FattoreNpc.Hint = texts.Get("supplier.hint");
        FattoreNpc.Lines = FarmGoods.Lines.Keys.ToDictionary(key => key, key => texts.Get("supplier.say." + key));
    }

    public ModuleId Id => ModuleId.Supplier;

    /// <summary>His box, once the player knows him.</summary>
    public static Vector3? Box => FattoreNpc.Works && FattoreNpc.Find() is { IsReady: true } him && him.AsSupplier.RelationData.Unlocked && him.AsSupplier.Stash is { } stash && stash != null
        ? stash.transform.position : null;

    public void OnStart()
    {
        FattoreNpc.Works = true;
        _log.Msg("Module Supplier: started");
    }

    public void OnUpdate() { }

    public void OnStop()
    {
        FattoreNpc.Works = false;
        _log.Msg("Module Supplier: stopped");
    }

    public void Forget()
    {
        _told = _shown = IntPtr.Zero;
        _failed = false;
    }

    /// <summary>On every PC and with the module on or off.</summary>
    public void Dress()
    {
        if (_failed || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        try
        {
            if (FattoreNpc.Find() is not { IsReady: true } him) return;
            him.EnsureDressed();
            if (him.AsSupplier.Stash is { } stash && stash != null) Name(stash);
            Show(him.AsSupplier);
        }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The supplier could not be dressed: {e}");
        }
    }

    /// <summary>In the deliveries app S1API copies the page of another shop, with the face of its owner.</summary>
    private void Show(Supplier him)
    {
        if (him.Shop == null || !PlayerSingleton<DeliveryApp>.InstanceExists) return;
        foreach (var page in PlayerSingleton<DeliveryApp>.Instance._shopElements)
        {
            if (page.Shop == null || page.Button == null || page.Shop.MatchingShopInterfaceCode != him.Shop.ShopCode || page.Shop.Pointer == _shown) continue;
            _shown = page.Shop.Pointer;
            var text = _texts.Get("supplier.shop");
            him.Shop._description = Townsfolk.Plain(text);
            page.Shop._descriptionLabel.text = text;
            if (page.Button.transform.Find("Description")?.GetComponent<TextMeshProUGUI>() is { } label) label.text = text;
            foreach (var icon in new[] { page.Button.transform.Find("Icon/Image"), page.Shop.transform.Find("Container/Header/Container/Icon/Image") })
                if (icon != null) icon.GetComponent<Image>().sprite = Portrait.Of(FattoreNpc.SaveId);
        }
    }

    /// <summary>S1API writes the texts of the box in English, once.</summary>
    private void Name(SupplierStash stash)
    {
        // The game would point at it on the map of Hyland Point: it is on ours.
        if (stash.StashPoI != null && stash.StashPoI.enabled) stash.StashPoI.enabled = false;
        if (_told == stash.Pointer || !stash.Storage.StorageEntityName.Contains(FattoreNpc.Look.Name)) return;
        _told = stash.Pointer;
        stash.Storage.StorageEntityName = _texts.Get("supplier.stash");
        stash.IntObj.SetMessage(_texts.Get("supplier.view"));
        Action tell = () => stash.Storage.StorageEntitySubtitle = _texts.Get("supplier.owe", stash.Supplier.Debt.ToString("0"));
        stash.IntObj.onInteractStart.AddListener(tell);
    }
}
