using GrossetoMod.Core.Localization;
using GrossetoMod.UI;
using MelonLoader;
using S1API.Items;

namespace GrossetoMod.Game;

/// <summary>What the pills are pressed from, bought as it is at the black market. Registered even when the pills are switched off, or saves that hold it would refer to an unknown item.</summary>
internal sealed class PillBase
{
    /// <summary>Written into save files: never change it.</summary>
    public const string Id = "grossetomod:pillbase";
    /// <summary>Its place on the shelves is copied for our item.</summary>
    private const string Template = "phosphorus";
    private const int StackLimit = 20;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _price;
    private S1API.Items.Storable.StorableItemDefinition? _definition;

    public PillBase(MelonLogger.Instance log, Localizer texts, float price) => (_log, _texts, _price) = (log, texts, price);

    public bool Registered => _definition != null;

    /// <summary>Must run after the game's item registry exists and before the save's objects load.</summary>
    public void Register(string moment)
    {
        try
        {
            if (_definition != null) ItemManager.EnsureItemRegistered(_definition);
            else
                _definition = S1API.Items.Storable.ItemCreator.CloneFrom(Template)
                    .WithBasicInfo(Id, _texts.Get("pillbase.name"), _texts.Get("pillbase.description"), ItemCategory.Ingredient)
                    .WithIcon(Portrait.PillBase())
                    .WithPricing(_price, 0.5f)
                    .WithLegalStatus(LegalStatus.Illegal)
                    .WithStackLimit(StackLimit)
                    .WithoutStationItem()
                    .WithRequiredRank(null)
                    .Build();
            GameApi.KeepLoaded(Id);
            _log.Msg($"{Id} registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"{Id} registration failed ({moment}): {e}");
        }
    }

    public bool Give(int quantity) => _definition != null && GameApi.TryGiveItem(_definition.CreateInstance(quantity).ToS1());
}
