using GrossetoMod.Core.Pills;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.StationFramework;
using Il2CppScheduleOne.UI.Stations;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <param name="Product">What comes out.</param>
/// <param name="Ingredients">At most three. Each may be any of several items, as the game's own pseudo.</param>
/// <param name="Open">Whether it can be chosen now.</param>
internal sealed record StationRecipeSpec(string Product, int Quantity, int Minutes, Color Liquid, (string[] Items, int Quantity)[] Ingredients, Func<bool> Open)
{
    /// <summary>As the game writes it into its saves.</summary>
    public string Id => $"{Quantity}x{Product}";
}

/// <summary>
/// Our recipes for the game's own chemistry station: the player finds them in its window, and on the clipboard for the station
/// of a chemist, who then works by the game's rules alone. S1API has something for it, but only for products that are the
/// same in every save.
/// </summary>
internal static class StationRecipes
{
    private static readonly Dictionary<string, StationRecipeSpec> Wanted = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, StationRecipe> Made = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Failed = new(StringComparer.OrdinalIgnoreCase);
    private static IntPtr _window;

    public static void Want(StationRecipeSpec spec)
    {
        Wanted[spec.Id] = spec;
        Update();
    }

    /// <summary>The products of a save go away with it.</summary>
    public static void Forget()
    {
        foreach (var recipe in Made.Values)
            if (recipe != null) Object.Destroy(recipe);
        Made.Clear();
        Wanted.Clear();
        Failed.Clear();
        _window = IntPtr.Zero;
    }

    /// <summary>A recipe is made as soon as all its items exist. A station that is read from a save looks for it at once.</summary>
    public static void Update()
    {
        if (!Singleton<ChemistryStationInterface>.InstanceExists) return;
        var window = Singleton<ChemistryStationInterface>.Instance;
        if (_window != window.Pointer)
        {
            _window = window.Pointer;
            Made.Clear();
        }
        foreach (var spec in Wanted.Values)
        {
            if (!Made.TryGetValue(spec.Id, out var recipe))
            {
                if (Failed.Contains(spec.Id)) continue;
                try
                {
                    if (Make(spec) is not { } made) continue;
                    recipe = Made[spec.Id] = made;
                    window.Recipes.Add(recipe);
                }
                catch (Exception e)
                {
                    Failed.Add(spec.Id);
                    MelonLogger.Error($"Grosseto: no recipe {spec.Id} for the chemistry station: {e}");
                    continue;
                }
            }
            if (recipe != null) recipe.Unlocked = spec.Open();
        }
    }

    private static StationRecipe? Make(StationRecipeSpec spec)
    {
        static ItemDefinition? Item(string id) => Il2CppScheduleOne.Registry.ItemExists(id) ? Il2CppScheduleOne.Registry.GetItem(id) : null;
        if (Item(spec.Product) is not { } product) return null;
        var ingredients = new Il2CppSystem.Collections.Generic.List<StationRecipe.IngredientQuantity>();
        foreach (var (ids, quantity) in spec.Ingredients)
        {
            var one = new StationRecipe.IngredientQuantity { Items = new Il2CppSystem.Collections.Generic.List<ItemDefinition>(), Quantity = quantity };
            foreach (var id in ids)
            {
                if (Item(id) is not { } item) return null;
                one.Items.Add(item);
            }
            ingredients.Add(one);
        }
        var recipe = ScriptableObject.CreateInstance<StationRecipe>();
        recipe.hideFlags = HideFlags.DontUnloadUnusedAsset;
        recipe.name = "Grosseto " + spec.Id;
        recipe.RecipeTitle = product.Name;
        recipe.IsDiscovered = true;
        recipe.Ingredients = ingredients;
        recipe.Product = new StationRecipe.ItemQuantity { Item = product, Quantity = spec.Quantity };
        recipe.FinalLiquidColor = spec.Liquid;
        recipe.CookTime_Mins = spec.Minutes;
        // As the only recipe of the game.
        recipe.CookTemperature = 250f;
        recipe.CookTemperatureTolerance = 25f;
        return recipe;
    }

    private static bool IsOurs(StationRecipe? recipe) => recipe != null && recipe.Product?.Item != null && Made.TryGetValue(recipe.RecipeID, out var made) && made == recipe;

    /// <summary>
    /// The game counts an ingredient over all the slots, but then takes the whole quantity from the first slot of every grade it
    /// finds. With ours goods would be lost, or not paid: there must be one grade at a time, and enough of it.
    /// </summary>
    private static bool Enough(StationRecipe recipe, Il2CppSystem.Collections.Generic.List<ItemInstance> ingredients)
    {
        for (var i = 0; i < recipe.Ingredients.Count; i++)
        {
            var need = recipe.Ingredients[i];
            var slots = 0;
            for (var j = 0; j < ingredients.Count; j++)
                for (var k = 0; k < need.Items.Count; k++)
                    if (ingredients[j] != null && ingredients[j].ID == need.Items[k].ID && (ingredients[j].Quantity < need.Quantity || ++slots > 1)) return false;
        }
        return true;
    }

    [HarmonyPatch(typeof(StationRecipe), nameof(StationRecipe.DoIngredientsSuffice))]
    private static class SufficePatch
    {
        private static void Postfix(StationRecipe __instance, Il2CppSystem.Collections.Generic.List<ItemInstance> ingredients, ref bool __result)
        {
            if (__result && IsOurs(__instance) && !Enough(__instance, ingredients)) __result = false;
        }
    }

    [HarmonyPatch(typeof(StationRecipeEntry), nameof(StationRecipeEntry.RefreshValidity))]
    private static class EntryPatch
    {
        private static void Postfix(StationRecipeEntry __instance, Il2CppSystem.Collections.Generic.List<ItemInstance> ingredients)
        {
            if (!__instance.IsValid || !IsOurs(__instance.Recipe) || Enough(__instance.Recipe, ingredients)) return;
            __instance.IsValid = false;
            __instance.Button.interactable = false;
        }
    }

    /// <summary>The window makes the lines of its recipes only once, before ours are there.</summary>
    [HarmonyPatch(typeof(ChemistryStationInterface), nameof(ChemistryStationInterface.Open))]
    private static class WindowPatch
    {
        private static void Prefix(ChemistryStationInterface __instance)
        {
            try
            {
                Update();
                foreach (var recipe in Made.Values)
                {
                    var known = false;
                    for (var i = 0; i < __instance.recipeEntries.Count && !known; i++) known = __instance.recipeEntries[i].Recipe == recipe;
                    if (known) continue;
                    var line = Object.Instantiate(__instance.RecipeEntryPrefab, __instance.RecipeContainer).GetComponent<StationRecipeEntry>();
                    line.AssignRecipe(recipe);
                    __instance.recipeEntries.Add(line);
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error($"Grosseto: our recipes are missing from the chemistry station: {e}");
            }
        }
    }
}
