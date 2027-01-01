using System.Globalization;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Phone;
using GrossetoMod.Game;
using GrossetoMod.UI;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.Map;
using Il2CppScheduleOne.UI.Phone.Messages;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The phone runs out. At home it charges, elsewhere a powerbank does it. When it is off its apps do not open, except on a laptop;
/// the torch and the character's page are not the phone's. Each player has their own, and the host saves them all.
/// </summary>
internal sealed class BatteryModule : IGameModule
{
    private const float AskEvery = 5f, TellEvery = 10f, HoldSeconds = 1.2f;

    private static BatteryModule? _running;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly Session _session;
    private readonly BatteryRules _rules;
    private readonly PowerbankItem _item;
    private readonly PhoneFace _face;
    /// <summary>Null for a guest whom the host has not answered yet.</summary>
    private Battery? _battery;
    private double _rest;
    private float _next, _held;
    private bool _let = true;

    public BatteryModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session)
    {
        (_log, _texts, _session, _rules) = (log, texts, session, config.Battery);
        _item = new PowerbankItem(log, texts, config.PowerbankPrice);
        _face = new PhoneFace(texts.Get("battery.off.hint"));
        session.Received += Receive;
    }

    public ModuleId Id => ModuleId.Battery;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>The apps are also on the laptop, which has no battery.</summary>
    private static bool Off => _running?._battery is { Dead: true } && !PhoneApps.OnLaptop;

    public void RegisterItems(string moment) => _item.Register(moment);

    public void OnStart()
    {
        _item.Register("late, saved powerbanks may be missing");
        _item.AddToShops();
        _running = this;
        (_rest, _next, _held, _let) = (0, 0f, 0f, true);
        _battery = Guest ? null : new Battery(_rules, BatterySave.State.Of(BatteryState.Host));
        _log.Msg($"Module Battery: started, {Describe()}");
    }

    public void OnUpdate()
    {
        PhoneApps.Settle();
        if (_battery is not { } battery)
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + AskEvery;
            _session.Send(_session.HostId, MessageType.BatteryAsk, new BatteryNews().Encode());
            return;
        }
        var home = Player.Local.CurrentProperty is { IsOwned: true };
        var (passed, warning) = battery.Advance(GameApi.Minute, home);
        if (home && passed > 0) PowerbankItem.Refill(Powerbank.Gain(_rules, passed, ref _rest));
        if (warning is { } limit) Warn(limit);
        Powerbanks(battery);
        if (Off && Phone.ActiveApp != null) PlayerSingleton<Phone>.Instance.RequestCloseApp();
        _face.Show(battery);
        if (!Guest) BatterySave.State.Charges[BatteryState.Host] = battery.Charge;
        else if (Time.unscaledTime >= _next)
        {
            _next = Time.unscaledTime + TellEvery;
            _session.Send(_session.HostId, MessageType.BatteryAsk, new BatteryNews { Charge = battery.Charge }.Encode());
        }
    }

    public void OnStop()
    {
        _running = null;
        _battery = null;
        _item.Prompt(false);
        _face.Discard();
        _log.Msg("Module Battery: stopped");
    }

    public string Describe() => _battery is { } b ? string.Create(CultureInfo.InvariantCulture, $"charge {b.Charge:0.000}{(b.Charging ? " charging" : "")}{(b.Dead ? " off" : "")}") : "the host knows the charge";

    /// <summary>Like consuming something: the button is held down while the circle fills.</summary>
    private void Powerbanks(Battery battery)
    {
        var bank = PowerbankItem.InHand;
        _item.Prompt(bank != null);
        var pressed = bank != null && PlayerSingleton<PlayerCamera>.Instance.ActiveUIElementCount == 0 && !GameApi.PlayerIncapacitated
            && !Singleton<PauseMenu>.Instance.IsPaused && GameInput.GetButton(GameInput.ButtonCode.PrimaryClick);
        if (!pressed)
        {
            (_held, _let) = (0f, true);
            return;
        }
        // Once for each press.
        if (!_let) return;
        if (_held == 0f && (bank!.Value <= 0 || battery.Percent >= 100))
        {
            _let = false;
            Notify(_texts.Get(bank.Value <= 0 ? "powerbank.empty" : "battery.full"));
            return;
        }
        _held += Time.deltaTime;
        Singleton<HUD>.Instance.ShowRadialIndicator(_held / HoldSeconds);
        if (_held < HoldSeconds) return;
        (_held, _let) = (0f, false);
        bank!.SetValue(battery.Plug(bank.Value));
        Notify(_texts.Get("battery.level", battery.Percent));
        _log.Msg($"Battery: {Describe()}, {bank.Value} left in the powerbank");
    }

    private void Warn(double limit)
    {
        Notify(limit > 0 ? _texts.Get("battery.low", (int)Math.Round(limit * 100)) : _texts.Get("battery.off"));
        _log.Msg($"Battery: {Describe()}");
    }

    private void Notify(string text)
    {
        if (Singleton<NotificationsManager>.InstanceExists) Singleton<NotificationsManager>.Instance.SendNotification(_texts.Get("battery.title"), text, PhoneFace.Notice, 5f, true);
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (_running != this || type is not (MessageType.BatteryAsk or MessageType.Battery) || !BatteryNews.TryDecode(payload, out var news)) return;
        if (type == MessageType.Battery)
        {
            if (Guest && _battery == null && sender == _session.HostId && news.Charge is { } mine) _battery = new Battery(_rules, mine);
        }
        else if (!Guest)
        {
            var who = sender.ToString(CultureInfo.InvariantCulture);
            if (news.Charge is { } theirs) BatterySave.State.Charges[who] = theirs;
            else _session.Send(sender, MessageType.Battery, new BatteryNews { Charge = BatterySave.State.Of(who) }.Encode());
        }
    }

    // The three apps with a key of their own. The phone still comes up, black.

    [HarmonyPatch(typeof(MapApp), nameof(MapApp.SetOpen))]
    private static class MapPatch
    {
        private static bool Prefix(bool open) => !open || !Off;
    }

    [HarmonyPatch(typeof(JournalApp), nameof(JournalApp.SetOpen))]
    private static class JournalPatch
    {
        private static bool Prefix(bool open) => !open || !Off;
    }

    [HarmonyPatch(typeof(MessagesApp), nameof(MessagesApp.SetOpen))]
    private static class MessagesPatch
    {
        private static bool Prefix(bool open) => !open || !Off;
    }

    /// <summary>Here are only the numbers that open the icons.</summary>
    [HarmonyPatch(typeof(HomeScreen), nameof(HomeScreen.Update))]
    private static class NumbersPatch
    {
        private static bool Prefix() => !Off;
    }
}
