using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Looks;
using GrossetoMod.Game;
using Il2CppScheduleOne.AvatarFramework;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.CharacterCustomization;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>The surgeon's price list, on the figure that the game keeps in front of its own mirrors.</summary>
internal sealed class SurgeryScreen : CatalogueScreen
{
    private const float PaySeconds = 3f;

    private static readonly Part[] Parts = Enum.GetValues<Part>();

    private readonly Func<int> _percent;
    private readonly MelonLogger.Instance _log;
    private CharacterCustomizationShop? _shop;
    private Features? _shownFace;
    private Vector3 _straight;
    private float _turn, _seen, _paidUntil;

    /// <param name="percent">Of the price list.</param>
    public SurgeryScreen(MelonLogger.Instance log, Localizer texts, Func<int> percent) : base(log, texts) => (_log, _percent) = (log, percent);

    /// <summary>False if another screen is open.</summary>
    public bool TryOpen() => Open();

    protected override float Darkness => 0.3f;
    protected override float Straight => 0.5f;
    protected override string Title => Text("surgery.title");
    protected override IReadOnlyList<string> Entries => Parts.Select(p => Text("surgery." + p)).ToList();
    protected override IReadOnlyList<string> Offers(int entry) => Surgery.For(Parts[entry]).Select(o => Text($"surgery.{o.Part}.{o.Id}")).ToList();

    protected override int? Owned(int entry)
    {
        var (face, offers) = (OwnFace.Now, Surgery.For(Parts[entry]));
        for (var i = 0; i < offers.Count; i++)
            if (Surgery.Has(face, offers[i])) return i;
        return null;
    }

    protected override int PriceOf(int entry, int offer) => Surgery.PriceOf(Surgery.For(Parts[entry])[offer], _percent());

    protected override void Show(int entry, int? offer)
    {
        var face = offer is { } o ? Surgery.Apply(OwnFace.Now, Surgery.For(Parts[entry])[o]) : OwnFace.Now;
        if (_shop == null || face == _shownFace) return;
        _shownFace = face;
        OwnFace.ShowOn(_shop.AvatarRig, face);
    }

    /// <summary>Like the game's own mirrors: whoever is operated on pays, and tells the others.</summary>
    protected override void Buy(int entry, int offer)
    {
        var (operation, price) = (Surgery.For(Parts[entry])[offer], PriceOf(entry, offer));
        // The account changes a moment later: until then it would still pay for a second operation.
        if (Time.unscaledTime >= _paidUntil && !Surgery.Has(OwnFace.Now, operation) && GameApi.BankBalance >= price)
        {
            OwnFace.Change(Surgery.Apply(OwnFace.Now, operation));
            if (price > 0)
            {
                GameApi.PayFromBank(Title, price);
                _paidUntil = Time.unscaledTime + PaySeconds;
            }
            _log.Msg($"Surgeon: {operation.Part} {operation.Id}, ${price}");
        }
        Refresh();
    }

    protected override void Begin(BarbershopUI model)
    {
        _shop = model.CharacterCustomizationShop;
        _shownFace = null;
        (_seen, _paidUntil) = (GameApi.BankBalance, 0f);
        _straight = _shop.RigContainer.localEulerAngles;
        _turn = 0f;
        _shop.AvatarRig.gameObject.SetActive(true);
        Show(0, null);
        var camera = PlayerSingleton<PlayerCamera>.Instance;
        camera.OverrideTransform(_shop.CameraPosition.position, _shop.CameraPosition.rotation, 0f);
        camera.OverrideFOV(60f, 0f);
    }

    protected override void Entered(int entry)
    {
        if (_shop == null) return;
        // The whole figure does not fit in a picture of the face.
        var (at, whole) = (_shop.CameraPosition, Parts[entry] == Part.Figure);
        PlayerSingleton<PlayerCamera>.Instance.OverrideTransform(whole ? at.position - at.forward * 0.9f + Vector3.down * 0.45f : at.position, at.rotation, 0.25f);
    }

    protected override void Turned(float value) => _turn = (value - Straight) * 359f;

    protected override void EachFrame()
    {
        if (_shop == null) return;
        if (GameApi.BankBalance is var balance && balance != _seen)
        {
            (_seen, _paidUntil) = (balance, 0f);
            Refresh();
        }
        var now = _shop.RigContainer.localEulerAngles;
        now.y = Mathf.LerpAngle(now.y, _straight.y + _turn, Time.deltaTime * 5f);
        _shop.RigContainer.localEulerAngles = now;
    }

    protected override void End()
    {
        if (_shop != null)
        {
            _shop.RigContainer.localEulerAngles = _straight;
            _shop.AvatarRig.gameObject.SetActive(false);
        }
        _shop = null;
        if (!PlayerSingleton<PlayerCamera>.InstanceExists) return;
        PlayerSingleton<PlayerCamera>.Instance.StopTransformOverride(0f);
        PlayerSingleton<PlayerCamera>.Instance.StopFOVOverride(0f);
    }
}
