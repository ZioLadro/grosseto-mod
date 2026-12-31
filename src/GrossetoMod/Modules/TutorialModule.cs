using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Tutorials;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;
using Book = GrossetoMod.Core.Tutorials.Tutorials;

namespace GrossetoMod.Modules;

/// <summary>The missions that teach how to make our substances. The host decides how far they are; everybody has them in the journal.</summary>
internal sealed class TutorialModule : IGameModule
{
    private const float TickSeconds = 0.5f, AskEvery = 5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly Func<ModuleId> _running;
    private readonly TutorialFacts _facts = new();
    private static readonly Dictionary<string, TutorialPage> Pages = new();
    /// <summary>What the others carry, until the next look.</summary>
    private readonly HashSet<string> _told = new();
    private TutorialDesk? _desk;
    /// <summary>On a guest: what the host has said.</summary>
    private Dictionary<string, int>? _news;
    private float _nextTick, _nextAsk;
    private bool _started, _settled;

    public TutorialModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, Func<ModuleId> running)
    {
        (_log, _texts, _config, _session, _running) = (log, texts, config, session, running);
        session.Received += Receive;
    }

    public ModuleId Id => ModuleId.Tutorials;

    /// <summary>For the maps of the town.</summary>
    public static IEnumerable<Il2CppScheduleOne.Quests.Quest> Missions => Pages.Values.Where(page => !page.IsGone).Select(page => page.ToS1());

    private static bool Guest => GameApi.Role == SessionRole.Client;

    public void OnStart()
    {
        _started = true;
        _settled = false;
        _nextTick = _nextAsk = 0f;
        _news = null;
        _told.Clear();
        _facts.Forget();
        _desk = Guest ? null : new TutorialDesk(TutorialSave.State);
        _log.Msg($"Module Tutorials: started{(_desk == null ? ", the host counts" : $" ({Describe()})")}");
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        if (_desk == null) Ask();
        else Look();
        if ((_desk?.Shown(_running()) ?? _news) is { } shown) Show(shown);
    }

    public void OnStop()
    {
        _started = false;
        foreach (var page in Pages.Values)
            if (!page.IsGone) page.Close(false);
        Pages.Clear();
        _desk = null;
        _news = null;
        _log.Msg("Module Tutorials: stopped");
    }

    private void Look()
    {
        var running = _running();
        var wanted = _desk!.Wanted(running);
        if (wanted.Count == 0) return;
        if (!_settled && !(_settled = TutorialFacts.Settled)) return;
        var facts = TutorialFacts.Carried().Concat(TutorialFacts.Known()).Concat(_facts.NextPlace()).Concat(_told)
            .Distinct().Where(fact => wanted.Any(w => Book.Shows(w, fact))).ToList();
        _told.Clear();
        if (!_desk.Look(running, facts)) return;
        _log.Msg("Tutorials: " + Describe());
        if (_session.HasReadyPeers) _session.SendToAll(MessageType.TutorialNews, News());
    }

    private void Ask()
    {
        if (Time.unscaledTime < _nextAsk) return;
        _nextAsk = Time.unscaledTime + AskEvery;
        var wanted = Book.All.SelectMany(t => t.Start.Concat(t.Steps.SelectMany(s => s.Proof))).ToList();
        _session.Send(_session.HostId, MessageType.TutorialAsk, TutorialAsk.Of(TutorialFacts.Carried().Where(fact => wanted.Any(w => Book.Shows(w, fact)))).Encode());
    }

    private void Show(Dictionary<string, int> shown)
    {
        foreach (var tutorial in Book.All)
        {
            // The journal is emptied when the world closes.
            if (Pages.TryGetValue(tutorial.Id, out var page) && page.IsGone)
            {
                Pages.Remove(tutorial.Id);
                page = null;
            }
            if (!shown.TryGetValue(tutorial.Id, out var done))
            {
                if (page == null) continue;
                page.Close(false);
                Pages.Remove(tutorial.Id);
                continue;
            }
            var over = done >= tutorial.Steps.Length;
            if (page == null)
            {
                if (!over) Pages[tutorial.Id] = TutorialPage.Open(tutorial, done, _desk == null || !TutorialSave.State.Hidden.Contains(tutorial.Id), _config.TutorialXp(tutorial.Id), key => _texts.Get(key));
                continue;
            }
            if (over)
            {
                page.Close(true);
                Pages.Remove(tutorial.Id);
                TutorialSave.State.Hidden.Remove(tutorial.Id);
                continue;
            }
            page.Go(done);
            page.Point();
            if (_desk == null) continue;
            var hidden = TutorialSave.State.Hidden;
            if (page.Tracked) hidden.Remove(tutorial.Id);
            else if (!hidden.Contains(tutorial.Id)) hidden.Add(tutorial.Id);
        }
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_started) return;
        if (type == MessageType.TutorialAsk && _desk != null && TutorialAsk.TryDecode(payload, out var ask))
        {
            _told.UnionWith(ask.Has);
            _session.Send(sender, MessageType.TutorialNews, News());
        }
        else if (type == MessageType.TutorialNews && _desk == null && sender == _session.HostId && TutorialNews.TryDecode(payload, out var news)) _news = news.Steps;
    }

    private byte[] News() => new TutorialNews { Steps = _desk!.Shown(_running()) }.Encode();

    private string Describe() => string.Join(", ", Book.All.Select(t => TutorialSave.State.Steps.TryGetValue(t.Id, out var done) ? $"{t.Id} {done}/{t.Steps.Length}" : $"{t.Id} not begun"));
}
