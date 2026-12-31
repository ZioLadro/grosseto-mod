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

/// <summary>The suppliers of Grosseto. They and the boxes are there also with the module off, see <see cref="TownDrops"/>.</summary>
internal sealed class SupplierModule : IGameModule
{
    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private float _next;
    private bool _failed;
    private readonly HashSet<IntPtr> _told = new(), _shown = new();
    private readonly Func<ModuleId> _running;

    public SupplierModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Func<ModuleId> running)
    {
        _log = log;
        _texts = texts;
        _running = running;
        TownSupplier.Farm.Credit = config.SupplierCredit;
        TownSupplier.Herbs.Credit = config.HerbalistCredit;
        foreach (var card in TownSupplier.Cards.Values)
        {
            card.Hint = texts.Get(card.Texts + ".hint");
            card.Lines = FarmGoods.Lines.Keys.ToDictionary(key => key, key => texts.Get($"{card.Texts}.say.{key}"));
        }
    }

    public ModuleId Id => ModuleId.Supplier;

    /// <summary>Their boxes, once the player knows them, and the key of what is written next to each.</summary>
    public static IEnumerable<(Vector3 At, string Text)> Boxes
    {
        get
        {
            foreach (var who in TownSupplier.Everybody)
                if (who.Card.Works && who.IsReady && who.AsSupplier.RelationData.Unlocked && who.AsSupplier.Stash is { } stash && stash != null) yield return (stash.transform.position, who.Card.Texts + ".stash");
        }
    }

    public void OnStart()
    {
        TownSupplier.Farm.Works = true;
        _log.Msg("Module Supplier: started");
    }

    /// <summary>What grows from her seeds is worked only by the heroin module.</summary>
    public void OnUpdate() => TownSupplier.Herbs.Works = _running().HasFlag(ModuleId.Heroin);

    public void OnStop()
    {
        TownSupplier.Farm.Works = TownSupplier.Herbs.Works = false;
        _log.Msg("Module Supplier: stopped");
    }

    public void Forget()
    {
        _told.Clear();
        _shown.Clear();
        _failed = false;
    }

    /// <summary>On every PC and with the module on or off.</summary>
    public void Dress()
    {
        if (_failed || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        try
        {
            foreach (var who in TownSupplier.Everybody)
            {
                if (!who.IsReady) continue;
                who.EnsureDressed();
                if (who.AsSupplier.Stash is { } stash && stash != null) Name(stash, who);
                Show(who.AsSupplier, who);
            }
        }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The supplier could not be dressed: {e}");
        }
    }

    /// <summary>In the deliveries app S1API copies the page of another shop, with the face of its owner.</summary>
    private void Show(Supplier him, TownSupplier who)
    {
        if (him.Shop == null || !PlayerSingleton<DeliveryApp>.InstanceExists) return;
        foreach (var page in PlayerSingleton<DeliveryApp>.Instance._shopElements)
        {
            if (page.Shop == null || page.Button == null || page.Shop.MatchingShopInterfaceCode != him.Shop.ShopCode || !_shown.Add(page.Shop.Pointer)) continue;
            var text = _texts.Get(who.Card.Texts + ".shop");
            him.Shop._description = Townsfolk.Plain(text);
            page.Shop._descriptionLabel.text = text;
            if (page.Button.transform.Find("Description")?.GetComponent<TextMeshProUGUI>() is { } label) label.text = text;
            foreach (var icon in new[] { page.Button.transform.Find("Icon/Image"), page.Shop.transform.Find("Container/Header/Container/Icon/Image") })
                if (icon != null) icon.GetComponent<Image>().sprite = Portrait.Of(who.Look.SaveId);
        }
    }

    /// <summary>S1API writes the texts of the box in English, once.</summary>
    private void Name(SupplierStash stash, TownSupplier who)
    {
        // The game would point at it on the map of Hyland Point: it is on ours.
        if (stash.StashPoI != null && stash.StashPoI.enabled) stash.StashPoI.enabled = false;
        if (_told.Contains(stash.Pointer) || !stash.Storage.StorageEntityName.Contains(who.Look.Name)) return;
        _told.Add(stash.Pointer);
        var key = who.Card.Texts;
        stash.Storage.StorageEntityName = _texts.Get(key + ".stash");
        stash.IntObj.SetMessage(_texts.Get(key + ".view"));
        Action tell = () => stash.Storage.StorageEntitySubtitle = _texts.Get(key + ".owe", stash.Supplier.Debt.ToString("0"));
        stash.IntObj.onInteractStart.AddListener(tell);
    }
}
