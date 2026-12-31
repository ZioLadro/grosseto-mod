using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Pills;
using GrossetoMod.UI;
using MelonLoader;
using S1API.Items;
using UnityEngine;
using Grade = S1API.Products.Quality;

namespace GrossetoMod.Game;

/// <summary>
/// The powder a drug is made from, in three grades, bought at the black market. Registered even when its drug is switched
/// off, or saves that hold it would refer to an unknown item.
/// </summary>
internal sealed class DrugBase
{
    /// <summary>Written into save files: never change it.</summary>
    public const string Pills = "grossetomod:pillbase";

    /// <summary>Their places on the shelves are copied for our items. The game counts the quality of the low and high grades with the second.</summary>
    private const string Plain = "phosphorus", Graded = "pseudo";
    private const int StackLimit = 20;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly string _id, _key;
    private readonly float _price;
    private readonly Color _powder, _cap;
    private S1API.Items.Storable.StorableItemDefinition? _standard;
    private readonly Dictionary<int, S1API.Items.Quality.QualityItemDefinition> _graded = new();

    /// <param name="key">Of its texts.</param>
    /// <param name="price">Of the standard grade.</param>
    public DrugBase(MelonLogger.Instance log, Localizer texts, string id, string key, float price, Color powder, Color cap) =>
        (_log, _texts, _id, _key, _price, _powder, _cap) = (log, texts, id, key, price, powder, cap);

    public bool Registered => _standard != null && _graded.Count == 2;

    /// <summary>Must run after the game's item registry exists and before the save's objects load.</summary>
    public void Register(string moment)
    {
        try
        {
            var plain = Il2CppScheduleOne.Registry.GetItem(Plain).Cast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>();
            var shelf = StationPieces.StoredShaker(_id, plain.StoredItem.gameObject, _powder, _cap);
            // The standard grade was there before the others, without a quality of its own: the saves hold it like that.
            if (_standard != null) ItemManager.EnsureItemRegistered(_standard);
            else
                _standard = S1API.Items.Storable.ItemCreator.CloneFrom(Plain)
                    .WithBasicInfo(_id, _texts.Get(BaseGrade.Key(_key, BaseGrade.Standard)), _texts.Get(_key + ".description"), ItemCategory.Ingredient)
                    .WithIcon(Portrait.Powder(_powder, _cap))
                    .WithPricing(_price, 0.5f)
                    .WithLegalStatus(LegalStatus.Illegal)
                    .WithStackLimit(StackLimit)
                    .WithStoredItem(shelf)
                    .WithStationItem(StationPieces.Shaker(_id, plain.StationItem.gameObject, _powder, _cap))
                    .WithRequiredRank(null)
                    .Build();
            GameApi.KeepLoaded(_id);
            foreach (var grade in new[] { BaseGrade.Low, BaseGrade.High })
            {
                var id = BaseGrade.Id(_id, grade);
                if (_graded.TryGetValue(grade, out var known)) ItemManager.EnsureItemRegistered(known);
                else
                    _graded[grade] = S1API.Items.Quality.QualityItemCreator.CloneFrom(Graded)
                        .WithBasicInfo(id, _texts.Get(BaseGrade.Key(_key, grade)), _texts.Get(_key + ".description"), ItemCategory.Ingredient)
                        .WithIcon(Portrait.Powder(_powder, _cap))
                        .WithPricing(BaseGrade.Price(_price, grade), 0.5f)
                        .WithLegalStatus(LegalStatus.Illegal)
                        .WithStackLimit(StackLimit)
                        .WithDefaultQuality((Grade)grade)
                        .WithStoredItem(shelf)
                        .WithStationItem(StationPieces.Shaker(_id, plain.StationItem.gameObject, _powder, _cap))
                        .WithRequiredRank(null)
                        .Build();
                GameApi.KeepLoaded(id);
            }
            // Held, all three are the shaker: the graded template would show the game's blister of pills.
            if (plain.Equippable != null)
            {
                var hand = StationPieces.HeldShaker(_id, plain.Equippable.gameObject, _powder, _cap).GetComponent<Il2CppScheduleOne.Equipping.Equippable>();
                for (var grade = BaseGrade.Low; grade <= BaseGrade.High; grade++) Il2CppScheduleOne.Registry.GetItem(BaseGrade.Id(_id, grade)).Equippable = hand;
            }
            _log.Msg($"{_id} registered in three grades ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"{_id} registration failed ({moment}): {e}");
        }
    }

    public bool Give(int quantity, int grade = BaseGrade.Standard) =>
        (grade == BaseGrade.Standard ? _standard?.CreateInstance(quantity).ToS1() : _graded.TryGetValue(grade, out var item) ? item.CreateInstance(quantity, (Grade)grade).ToS1() : null)
            is { } made && GameApi.TryGiveItem(made);
}
