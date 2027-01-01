using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The shutter of the skateboard shop: a copy of the one in Hyland Point with its sign, which opens and closes together with
/// it. Both shops have the same hours, so the movement stays the game's own.
/// </summary>
internal sealed class TownShutter
{
    private const string Piece = "WindowCover", Shop = "Shred Shack";
    private readonly Transform _ours, _theirs;

    private TownShutter(Transform ours, Transform theirs) => (_ours, _theirs) = (ours, theirs);

    /// <param name="at">On the ground, in the middle of the container.</param>
    public static TownShutter? Hang(MelonLogger.Instance log, Transform town, Core.Map.Frame at)
    {
        var theirs = Object.FindObjectsOfType<Transform>(true).FirstOrDefault(t => t.name == Piece && t.parent != null && t.parent.parent != null && t.parent.parent.name == Shop);
        if (theirs == null)
        {
            log.Warning("Town: the game has no shutter for the skateboard shop");
            return null;
        }
        var holder = new GameObject("GrossetoMod_Shutter").transform;
        holder.SetParent(town, false);
        holder.localPosition = new Vector3(at.Origin.X, at.Origin.Y, at.Origin.Z);
        // The street is on the left of the original.
        holder.localRotation = Quaternion.Euler(0f, Mathf.Atan2(at.Out.X, at.Out.Z) * Mathf.Rad2Deg + 90f, 0f);
        var ours = Object.Instantiate(theirs.gameObject, holder).transform;
        ours.localPosition = theirs.localPosition;
        ours.localRotation = theirs.localRotation;
        return new TownShutter(ours, theirs);
    }

    public void Follow()
    {
        if (_ours != null && _theirs != null) _ours.localRotation = _theirs.localRotation;
    }
}
