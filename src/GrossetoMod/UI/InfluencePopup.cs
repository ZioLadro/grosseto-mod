using GrossetoMod.Core.Gang;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.UI;

/// <summary>The game's own sign for the influence of its cartel, with the name of our town.</summary>
internal static class InfluencePopup
{
    private const float Seconds = 1.5f;

    public static void Show(string title, int before, int now) => MelonLoader.MelonCoroutines.Start(Play(title, before / (float)GangState.Most, now / (float)GangState.Most));

    private static System.Collections.IEnumerator Play(string title, float before, float now)
    {
        while (Singleton<DealCompletionPopup>.Instance is { } deal && deal != null && deal.IsPlaying || Singleton<NewCustomerPopup>.Instance is { } friend && friend != null && friend.IsPlaying) yield return null;
        yield return new WaitForSeconds(0.5f);
        var sign = Object.FindObjectOfType<CartelInfluenceChangePopup>(true);
        if (sign == null) yield break;
        sign.SetDisplayedInfluence(before);
        // So that the game writes its own title again next time.
        sign._regionLocalizer.SetReplacement("RegionName", "Grosseto");
        sign.TitleLabel.text = title;
        sign.Anim.Play();
        yield return new WaitForSeconds(0.8f);
        for (var t = 0f; t < Seconds; t += Time.deltaTime)
        {
            if (sign == null) yield break;
            sign.TitleLabel.text = title;
            sign.SetDisplayedInfluence(Mathf.Lerp(before, now, t / Seconds));
            yield return null;
        }
        if (sign != null) sign.SetDisplayedInfluence(now);
    }
}
