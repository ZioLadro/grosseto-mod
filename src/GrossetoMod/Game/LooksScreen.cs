using Il2CppScheduleOne.UI.CharacterCustomization;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The mirrors of Hyland Point, the game's own: choices, prices, ranks and payment are all theirs.</summary>
internal static class LooksScreen
{
    /// <summary>False if the game has none, or it is already open.</summary>
    public static bool OpenBarber() => Open(Object.FindObjectOfType<BarbershopUI>(true));

    public static bool OpenTattoos() => Open(Object.FindObjectOfType<TattooShopUI>(true));

    private static bool Open(CharacterCustomizationUI? screen)
    {
        if (screen == null || screen.IsOpen) return false;
        screen.Open();
        return true;
    }
}
