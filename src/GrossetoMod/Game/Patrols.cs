using Il2CppScheduleOne.Police;
using UnityEngine;

namespace GrossetoMod.Game;

internal static class Patrols
{
    /// <summary>Whether an officer who is up and about is this near.</summary>
    public static bool Near(Vector3 place, float within)
    {
        var all = PoliceOfficer.Officers;
        for (var i = 0; all != null && i < all.Count; i++)
        {
            var officer = all[i];
            if (officer != null && officer.IsConscious && officer.isVisible && !officer.isInBuilding && officer.gameObject.activeInHierarchy
                && Vector3.Distance(officer.Movement.FootPosition, place) < within) return true;
        }
        return false;
    }
}
