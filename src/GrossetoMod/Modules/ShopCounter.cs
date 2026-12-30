using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using Il2CppScheduleOne.Dialogue;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>One counter of the town: the clerk behind it, what one can ask, and the opening hours for whoever comes too early.</summary>
internal sealed class ShopCounter
{
    private const float UseWithin = 3.5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly string _shop, _question, _closed;
    private readonly Action _served;
    private DialogueController.DialogueChoice? _choice;
    private UsePrompt? _sign;
    private GameObject? _holder;
    private IntPtr _clerk;

    /// <param name="question">Text id of what the player says to be served.</param>
    /// <param name="closed">Text id for a closed shop.</param>
    public ShopCounter(MelonLogger.Instance log, Localizer texts, string shop, string question, string closed, Action served) =>
        (_log, _texts, _shop, _question, _closed, _served) = (log, texts, shop, question, closed, served);

    /// <summary>The clerk is there for the first time in this save.</summary>
    public Action<ClerkNpc>? Met { get; init; }

    /// <summary>What else one can ask, and when.</summary>
    public IReadOnlyList<(string Question, Action Served, Func<bool> Offered)> Also { get; init; } = Array.Empty<(string, Action, Func<bool>)>();

    private readonly List<DialogueController.DialogueChoice?> _more = new();

    /// <summary>About once a second, on every PC.</summary>
    public void Attend(bool open)
    {
        var clerk = ClerkNpc.Find(_shop);
        if (clerk is { IsReady: true })
        {
            if (_clerk != clerk.gameObject.Pointer)
            {
                _clerk = clerk.gameObject.Pointer;
                _choice = clerk.AddChoice(_texts.Get(_question), _texts.Get($"shop.{_shop}.hello"), _served);
                _more.Clear();
                foreach (var (question, served, _) in Also) _more.Add(Townsfolk.AddChoice(clerk, _texts.Get(question), served));
                Met?.Invoke(clerk);
                _log.Msg($"Shop {_shop}: {clerk.Look.Name} is there, {(_choice == null ? "but cannot talk" : "ready")}");
            }
            if (GameApi.Role != SessionRole.Client) clerk.Send(open);
        }
        if (_choice != null) _choice.Enabled = open;
        for (var i = 0; i < _more.Count; i++)
            if (_more[i] is { } more) more.Enabled = open && Also[i].Offered();
        ShowHours(open);
    }

    public void Leave()
    {
        if (_choice != null) _choice.Enabled = false;
        foreach (var more in _more)
            if (more != null) more.Enabled = false;
        if (_holder != null) UnityEngine.Object.Destroy(_holder);
    }

    /// <summary>At the counter of a closed shop: when it opens.</summary>
    private void ShowHours(bool open)
    {
        var front = ClerkNpc.FrontOf(_shop);
        var at = TownWorld.ToWorld(front.Counter);
        if (Vector3.Distance(GameApi.PlayerPosition, at) >= 12f)
        {
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            _holder = null;
            _sign = null;
            return;
        }
        if (_holder == null)
        {
            _holder = new GameObject("GrossetoMod_Closed_" + _shop);
            _holder.SetActive(false);
            _holder.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, front.Degrees, 0f));
            var box = _holder.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.4f, 1.6f, 0.3f);
            _sign = new UsePrompt(_holder, "", UseWithin, null, () => GameApi.Notify(Hours));
        }
        _sign!.SetText(Hours);
        if (_holder.activeSelf == open) _holder.SetActive(!open);
    }

    private string Hours
    {
        get
        {
            var hours = TownShops.HoursOf(_shop);
            return _texts.Get(_closed, GameClock.Format(hours.Open), GameClock.Format(hours.Close));
        }
    }
}

/// <summary>Clothes are not sent over the network, see <see cref="ClientLook.Dress"/>. Also with the module off.</summary>
internal sealed class ClerkWardrobe
{
    private readonly MelonLogger.Instance _log;
    private readonly IReadOnlyList<string> _shops;
    private readonly HashSet<string> _notDressable = new();
    private float _next;

    public ClerkWardrobe(MelonLogger.Instance log, IReadOnlyList<string> shops) => (_log, _shops) = (log, shops);

    /// <param name="working">S1API creates the clerks in any case: without their module they stay inside.</param>
    public void Dress(bool working)
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 1f;
        foreach (var shop in _shops)
        {
            if (_notDressable.Contains(shop)) continue;
            try
            {
                if (ClerkNpc.Find(shop) is not { IsReady: true } clerk) continue;
                clerk.EnsureDressed();
                if (!working && GameApi.Role != SessionRole.Client) clerk.Send(false);
            }
            catch (Exception e)
            {
                _notDressable.Add(shop);
                _log.Error($"The clerk of '{shop}' has a problem: {e}");
            }
        }
    }
}
