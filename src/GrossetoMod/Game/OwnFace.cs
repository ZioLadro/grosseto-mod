using GrossetoMod.Core.Looks;
using Il2CppScheduleOne.Avatar.Player;
using Il2CppScheduleOne.PlayerScripts;
using Avatar = Il2CppScheduleOne.AvatarFramework.Avatar;

namespace GrossetoMod.Game;

/// <summary>The looks of the player at this PC. The game saves them and sends them to the others.</summary>
internal static class OwnFace
{
    private static PlayerAppearance Mine => Player.Local.CurrentAppearance;

    public static Features Now => Mine is var a
        ? new(a.FaceId ?? "", a.FacialDetailId ?? "", a.FacialDetailIntensity, a.UpperEyelidPosition, a.LowerEyelidPosition, a.EyebrowScale, a.EyebrowThickness, a.EyebrowHeight, a.EyebrowAngle, a.Weight)
        : throw new InvalidOperationException();

    public static void ShowOn(Avatar figure, Features face) => figure.Appearance.ApplyNakedAppearance(With(face).GenerateNakedAppearance());

    public static void Change(Features face) => Player.Local.SetAppearance_Server(With(face));

    /// <summary>Hair, beard, tattoos and colours stay as they are.</summary>
    private static PlayerAppearance With(Features face)
    {
        var a = Mine.Clone();
        a.FaceId = face.Mouth;
        a.FacialDetailId = face.Mark;
        a.FacialDetailIntensity = face.MarkStrength;
        a.UpperEyelidPosition = face.Upper;
        a.LowerEyelidPosition = face.Lower;
        a.EyebrowScale = face.BrowScale;
        a.EyebrowThickness = face.BrowThickness;
        a.EyebrowHeight = face.BrowHeight;
        a.EyebrowAngle = face.BrowAngle;
        a.Weight = face.Weight;
        return a;
    }
}
