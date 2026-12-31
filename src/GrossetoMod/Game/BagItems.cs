using GrossetoMod.Core.Gear;
using GrossetoMod.Core.Localization;
using Il2CppScheduleOne.Clothing;
using MelonLoader;
using S1API.Items;
using S1API.Items.Clothing;
using UnityEngine;
using ClothingItemDefinition = S1API.Items.Clothing.ClothingItemDefinition;
using ClothingItemCreator = S1API.Items.Clothing.ClothingItemCreator;
using ClothingColor = S1API.Items.Clothing.ClothingColor;

namespace GrossetoMod.Game;

/// <summary>
/// The bags are clothes of the game, with a place of their own on the body. Registered even when they are switched off,
/// or saves that hold one would refer to an unknown item.
/// </summary>
internal sealed class BagItems
{
    /// <summary>A place the game does not have, after its last.</summary>
    public const EClothingSlot Place = (EClothingSlot)10;

    /// <summary>What it looks like on a shelf and in the hand is the same for all the clothes.</summary>
    private const string Template = "belt";

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Dictionary<string, ClothingItemDefinition> _items = new();

    public BagItems(MelonLogger.Instance log, Localizer texts, ModConfig config) => (_log, _texts, _config) = (log, texts, config);

    public bool Registered => _items.Count == Bags.All.Count;

    /// <summary>The picture of the empty place.</summary>
    public static Sprite? Outline => ItemPhotos.Known(Bags.Backpack.Id);

    public void Register(string moment)
    {
        try
        {
            foreach (var bag in Bags.All)
            {
                var worn = BagModels.Worn(bag);
                if (_items.TryGetValue(bag.Id, out var known)) ItemManager.EnsureItemRegistered(known);
                else
                {
                    var made = ClothingItemCreator.CloneFrom(Template)!
                        .WithBasicInfo(bag.Id, _texts.Get(bag.Key + ".name"), _texts.Get("bag.description", bag.Slots, _config.BagKey), ItemCategory.Clothing)
                        .WithPricing(_config.PriceOf(bag), 0.5f)
                        .WithColorable(true)
                        .WithDefaultColor(ClothingColor.DarkGrey)
                        .WithIcon(Icon(bag))
                        .WithRequiredRank(null)
                        .Build();
                    _items[bag.Id] = made;
                }
                var item = Il2CppScheduleOne.Registry.GetItem(bag.Id).Cast<ClothingDefinition>();
                item.Slot = Place;
                item.ClothingAvatarObject = worn;
                GameApi.KeepLoaded(bag.Id);
            }
            _log.Msg($"Bags registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Bag registration failed ({moment}): {e}");
        }
    }

    /// <summary>From the side it is seen from when it is worn, or the straps would hide it.</summary>
    private static Sprite Icon(Bag bag) => ItemPhotos.Of(bag.Id, () =>
    {
        var model = BagModels.Alone(bag);
        model.transform.rotation = Quaternion.Euler(0f, bag == Bags.FannyPack ? 0f : 180f, 0f);
        return model;
    });
}
