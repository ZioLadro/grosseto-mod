using GrossetoMod.Core.Graffiti;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using Il2CppScheduleOne.Graffiti;
using MelonLoader;
using S1API.Messaging;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>The drawings that people of the town ask for. The host decides, the others only know which wall it is.</summary>
internal sealed class MuralOrders : IMuralOutput
{
    /// <summary>First part of the reply buttons, by which they are told from the others.</summary>
    public const string Prefix = "mural.";
    private const float AskEvery = 5f;

    private static readonly string[] Shops = { TownShops.Grocery, TownShops.Furniture };

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly ClientsModule _clients;
    private readonly Queue<(string From, string Label)> _replies = new();
    private MuralDesk? _desk;
    private MuralNews? _told;
    /// <summary>How the wall was the last time it was judged. Null before the first look.</summary>
    private int? _seen;
    private bool _on;
    private float _nextAsk;

    public MuralOrders(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, ClientsModule clients)
    {
        (_log, _texts, _config, _session, _clients) = (log, texts, config, session, clients);
        ClientNpc.ReplyChosen += Chosen;
        ClerkNpc.ReplyChosen += (shop, label) => Chosen(MuralDesk.Clerk + shop, label);
        session.Received += Receive;
    }

    private static bool Guest => GameApi.Role == SessionRole.Client;

    /// <summary>The wall that can be painted with permission, and the colour. On every PC.</summary>
    public (PaintWall Wall, int Color)? Now => !_on ? null
        : Guest ? _told is { Wall: { } key } ? (PaintWalls.All.First(w => w.Key == key), _told.Color) : null
        : _desk?.Ordered is { } wall ? (wall, _desk.State.Order!.Color) : null;

    public void Start()
    {
        _on = true;
        _told = null;
        _seen = null;
        _nextAsk = 0f;
        _replies.Clear();
        if (Guest) return;
        _desk = new MuralDesk(MuralSave.State, _config.Murals, this, new System.Random());
        _desk.Resume(GameApi.Minute);
        _clients.IsAsked = id => _desk?.Waiting == id;
    }

    public void Stop()
    {
        _on = false;
        _desk = null;
        _clients.IsAsked = _ => false;
    }

    /// <summary>About once a second, after the walls have been looked at.</summary>
    public void Update()
    {
        if (Guest)
        {
            if (Time.unscaledTime < _nextAsk) return;
            _nextAsk = Time.unscaledTime + AskEvery;
            _session.Send(_session.HostId, MessageType.MuralAsk, Array.Empty<byte>());
            return;
        }
        if (_desk is not { } desk || TownWalls.All.Count == 0) return;
        var now = GameApi.Minute;
        while (_replies.TryDequeue(out var reply))
        {
            if (!desk.Answer(reply.From, reply.Label == Prefix + "yes", now)) continue;
            _seen = null;
            _log.Msg($"Murals: {reply.From} is told {reply.Label}, {Describe()}");
        }
        if (desk.Ordered is { } wall && TownWalls.All.TryGetValue(wall, out var surface) && surface != null && surface.CurrentEditor == null && !surface.ContainsCartelGraffiti
            && surface.DrawingStrokeCount != _seen)
        {
            // What was there when the order was taken, or when the save was opened, needs no comment.
            var tell = _seen != null && surface.DrawingStrokeCount > 0;
            _seen = surface.DrawingStrokeCount;
            var coat = Coat.Of(TownWalls.Read(surface), wall.Width, wall.Height, desk.State.Order!.Color);
            _log.Msg($"Murals: {wall.Key} is painted for {coat.Surface}%, {coat.OfColor}% of the right colour");
            desk.Judge(coat, now, tell);
        }
        if (desk.Update(now, GameApi.Rank, TownWalls.All.Values.Any(s => s != null && s.HasEverBeenMarkedByPlayer), Askers, Walls)) _log.Msg($"Murals: {Describe()}");
    }

    private IReadOnlyList<string> Askers()
    {
        var all = _clients.FreeToWrite().ToList();
        if (_config.EnabledModules.HasFlag(ModuleId.Shops)) all.AddRange(Shops.Where(s => ClerkNpc.Find(s) is { IsReady: true }).Select(s => MuralDesk.Clerk + s));
        return all;
    }

    /// <summary>The free ones and those of the gang. If there are none left, also those already painted.</summary>
    private static IReadOnlyList<(PaintWall, int)> Walls()
    {
        var all = TownWalls.All.Where(w => w.Value != null && w.Value.CurrentEditor == null).ToList();
        var free = all.Where(w => w.Value.DrawingStrokeCount == 0 || w.Value.ContainsCartelGraffiti).ToList();
        return (free.Count > 0 ? free : all).Select(w => (w.Key, MainColor(w.Key, w.Value))).ToList();
    }

    private static int MainColor(PaintWall wall, WorldSpraySurface surface)
    {
        if (surface.DrawingStrokeCount == 0) return 0;
        var lines = TownWalls.Read(surface);
        return Enumerable.Range(1, MuralDesk.Colors).MaxBy(c => Coat.Of(lines, wall.Width, wall.Height, c).OfColor);
    }

    private void Chosen(string from, string label)
    {
        if (_desk != null && label.StartsWith(Prefix)) _replies.Enqueue((from, label));
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_on) return;
        if (type == MessageType.MuralAsk && _desk != null) _session.Send(sender, MessageType.Mural, new MuralNews { Wall = Now?.Wall.Key, Color = Now?.Color ?? 0 }.Encode());
        else if (type == MessageType.Mural && Guest && sender == _session.HostId && MuralNews.TryDecode(payload, out var news)) _told = news;
    }

    void IMuralOutput.Say(string from, string textKey, object[] args, bool canAnswer)
    {
        var text = _texts.Get(Prefix + textKey, args.Select(a => a is ColorName color ? _texts.Get(color.TextKey) : a).ToArray());
        string yes = Prefix + "yes", no = Prefix + "no";
        if (ShopOf(from) is { } shop)
        {
            var clerk = ClerkNpc.Find(shop);
            clerk?.SendTextMessage(text, canAnswer ? new[] { clerk.Reply(yes, _texts.Get(yes)), clerk.Reply(no, _texts.Get(no)) } : null);
        }
        else
        {
            var client = ClientNpc.Find(from);
            client?.SendTextMessage(text, canAnswer ? new[] { client.Reply(yes, _texts.Get(yes)), client.Reply(no, _texts.Get(no)) } : null);
        }
        _log.Msg($"Murals: {from}: {textKey} [{string.Join(", ", args)}]");
    }

    void IMuralOutput.ClearAnswers(string from) =>
        (ShopOf(from) is { } shop ? ClerkNpc.Find(shop)?.ToS1() : ClientNpc.Find(from)?.ToS1())?.MSGConversation?.ClearResponses(true);

    void IMuralOutput.Pay(int dollars) => GameApi.PayFromBank(_texts.Get("mural.bank"), -dollars);

    private static string? ShopOf(string from) => from.StartsWith(MuralDesk.Clerk) ? from[MuralDesk.Clerk.Length..] : null;

    public string Describe() => _desk?.State is not { } s ? "no desk" : s.Order is not { } o ? $"no order, the next from {s.Next}, now {GameApi.Minute}"
        : $"{o.From} wants colour {o.Color} on {o.Wall} for ${o.Pay} by {o.By}, now {GameApi.Minute}, {(o.Accepted ? "accepted" : "waiting for an answer")}";
}
