using GrossetoMod.Game;
using HarmonyLib;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Quests;
using Il2CppScheduleOne.UI.Phone.Map;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>Where the missions of the journal send the player in Grosseto: deals, tutorials, everything that has a marker of the game's.</summary>
internal static class TownQuests
{
    private static Vector2? _focused;

    /// <summary>Those that the player follows, with the marker to copy. A deal has its countdown in the title, after a tag: left out. The game has a list of the active ones, but never fills it.</summary>
    public static List<(POI Marker, string Title)> Marks()
    {
        var marks = new List<(POI, string)>();
        void Add(Quest? quest)
        {
            if (quest == null || !quest.IsTracked || quest.State != EQuestState.Active || quest.GetFirstActiveEntry() is not { } entry || entry == null) return;
            if (entry.PoI is { } poi && poi != null && poi.IconContainer != null && TownWorld.IsInside(poi.transform.position)) marks.Add((poi, quest.DisplayTitle.Split('<')[0].Trim()));
        }
        var quests = Quest.Quests;
        for (var i = 0; quests != null && i < quests.Count; i++) Add(quests[i]);
        // Ours are not in the list that the game saves.
        foreach (var quest in Modules.TutorialModule.Missions) Add(quest);
        if (Modules.ExportModule.Mission is { } load) Add(load);
        return marks;
    }

    /// <summary>The place in town that "Show on map" has just asked for: the game would look for it on the sheet of Hyland Point.</summary>
    public static Vector3? Asked()
    {
        if (_focused is not { } at) return null;
        foreach (var (marker, _) in Marks())
            if (marker.UI != null && Vector2.Distance(marker.UI.anchoredPosition, at) < 0.01f) return marker.transform.position;
        return null;
    }

    [HarmonyPatch(typeof(MapApp), nameof(MapApp.FocusPosition))]
    private static class FocusPatch
    {
        private static void Prefix(Vector2 __0) => _focused = __0;
    }
}
