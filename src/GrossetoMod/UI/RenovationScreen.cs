using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.CharacterCustomization;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>The catalogue of a place: rooms instead of haircuts, seen from inside the room.</summary>
internal sealed class RenovationScreen : CatalogueScreen
{
    private const float ViewSeconds = 0.25f, Down = 12f;

    private IReadOnlyList<(Room Room, Covering Kind)> _entries = Array.Empty<(Room, Covering)>();
    private string _name = "";
    private Frame _view;
    private float _value;

    private Func<Room, Frame> _from = null!;
    private Func<Room, Covering, Finish> _now = null!;
    private Func<Room, Finish, int> _price = null!;
    private Action<Room, Finish> _show = null!, _buy = null!;

    public RenovationScreen(MelonLogger.Instance log, Localizer texts) : base(log, texts) { }

    /// <param name="from">From where a room is seen.</param>
    /// <param name="now">What a room has.</param>
    /// <param name="show">Shows it to this player only.</param>
    /// <param name="buy">Asks for it. Whatever happens, <see cref="CatalogueScreen.Refresh"/> follows.</param>
    public void Open(string title, IReadOnlyList<Room> rooms, Func<Room, Frame> from, Func<Room, Covering, Finish> now, Func<Room, Finish, int> price, Action<Room, Finish> show, Action<Room, Finish> buy)
    {
        if (IsOpen) return;
        (_name, _from, _now, _price, _show, _buy) = (title, from, now, price, show, buy);
        _entries = rooms.SelectMany(r => Enum.GetValues<Covering>().Select(k => (r, k))).ToList();
        Open();
    }

    protected override string Title => _name;
    protected override float Straight => 0.5f;
    protected override IReadOnlyList<string> Entries => _entries.Select(e => Text("room." + e.Kind, Text("room." + e.Room.Key))).ToList();
    protected override IReadOnlyList<string> Offers(int entry) => Choices(entry).Select(f => Text("finish." + f.Kind + "." + f.Id)).ToList();

    protected override int? Owned(int entry)
    {
        var now = _now(_entries[entry].Room, _entries[entry].Kind);
        var at = Choices(entry).FindIndex(f => f == now);
        return at < 0 ? null : at;
    }

    protected override int PriceOf(int entry, int offer) => _price(_entries[entry].Room, Choices(entry)[offer]);
    protected override void Show(int entry, int? offer) => _show(_entries[entry].Room, offer is { } o ? Choices(entry)[o] : _now(_entries[entry].Room, _entries[entry].Kind));
    protected override void Buy(int entry, int offer) => _buy(_entries[entry].Room, Choices(entry)[offer]);

    protected override void Begin(BarbershopUI model)
    {
        PlayerSingleton<PlayerCamera>.Instance.OverrideFOV(70f, ViewSeconds);
        _view = default;
        GoTo(_entries[0].Room);
    }

    protected override void Entered(int entry) => GoTo(_entries[entry].Room);

    /// <summary>The slider turns around, all the way.</summary>
    protected override void Turned(float value) => Look(value, 0f);

    protected override void End()
    {
        if (!PlayerSingleton<PlayerCamera>.InstanceExists) return;
        PlayerSingleton<PlayerCamera>.Instance.StopTransformOverride(ViewSeconds);
        PlayerSingleton<PlayerCamera>.Instance.StopFOVOverride(ViewSeconds);
    }

    private List<Finish> Choices(int entry) => Rooms.For(_entries[entry].Room, _entries[entry].Kind).OrderBy(f => f.Price).ToList();

    /// <summary>To the room that is being changed. Whoever has turned around in it stays so.</summary>
    private void GoTo(Room room)
    {
        var view = _from(room);
        if (view == _view && _value != Straight) return;
        _view = view;
        Face(Straight);
        Look(Straight, ViewSeconds);
    }

    private void Look(float value, float seconds)
    {
        _value = value;
        PlayerSingleton<PlayerCamera>.Instance.OverrideTransform(TownWorld.ToWorld(_view.Origin),
            Quaternion.LookRotation(new Vector3(_view.Out.X, 0f, _view.Out.Z), Vector3.up) * Quaternion.Euler(Down, (value - Straight) * 360f, 0f), seconds);
    }
}
