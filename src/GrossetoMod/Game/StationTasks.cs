using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>What the player does with the hands at one of our stations. The model goes back as it was at the end.</summary>
internal abstract class StationTask
{
    protected readonly Transform Model;
    protected readonly Grips Grips = new();
    private readonly List<(Transform part, Vector3 at, Quaternion turn, Vector3 scale, bool shown)> _rest = new();
    private readonly List<AudioClip> _clips = new();
    private readonly AudioSource _sound;

    protected StationTask(Transform model)
    {
        Model = model;
        _sound = new GameObject("GrossetoStationSound").AddComponent<AudioSource>();
        _sound.transform.SetParent(model, false);
        _sound.playOnAwake = false;
        _sound.spatialBlend = 0f;
    }

    public abstract string Instruction { get; }
    public abstract (Vector3 from, Vector3 to) View { get; }
    public bool Finished { get; protected set; }
    public abstract void Update();

    /// <summary>Remembers the part as it is now.</summary>
    protected Transform Part(string name)
    {
        var part = Model.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
        _rest.Add((part, part.localPosition, part.localRotation, part.localScale, part.gameObject.activeSelf));
        return part;
    }

    protected AudioClip Clip(AudioClip clip)
    {
        _clips.Add(clip);
        return clip;
    }

    protected void Play(AudioClip clip, float volume = 0.35f)
    {
        _sound.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
        _sound.PlayOneShot(clip, volume * GameApi.MasterVolume);
    }

    /// <summary>Where the mouse is on a plane of the model.</summary>
    protected Vector3? Point(Vector3 through, Vector3 normal)
    {
        var plane = new Plane(Model.TransformDirection(normal), Model.TransformPoint(through));
        var ray = Workbench.MouseRay;
        return plane.Raycast(ray, out var distance) && distance < 5f ? Model.InverseTransformPoint(ray.GetPoint(distance)) : null;
    }

    /// <summary>What the task has added to the model goes away with it.</summary>
    protected virtual void Clear() { }

    public void End()
    {
        Clear();
        if (Model != null)
        {
            Grips.Clear();
            foreach (var (part, at, turn, scale, shown) in _rest)
            {
                if (part == null) continue;
                part.localPosition = at;
                part.localRotation = turn;
                part.localScale = scale;
                part.gameObject.SetActive(shown);
            }
            if (_sound != null) Object.Destroy(_sound.gameObject);
        }
        foreach (var clip in _clips) Object.Destroy(clip);
        _clips.Clear();
    }
}

internal sealed class SieveTask : StationTask
{
    private const float FrameSpeed = 9f, EndSeconds = 0.6f;

    private readonly SieveGame _game;
    private readonly Localizer _texts;
    private readonly Transform _frame, _scraps, _powder;
    private readonly Vector3 _frameAt;
    private readonly AudioClip _swish;
    private float _grabbedAt, _target, _ending;

    public SieveTask(Transform model, Localizer texts, int swings) : base(model)
    {
        _texts = texts;
        _game = new SieveGame(swings);
        _frame = Part(StationModels.SieveFrame);
        _scraps = Part(StationModels.SieveScraps);
        _powder = Part(StationModels.SievePowder);
        _frameAt = _frame.localPosition;
        _swish = Clip(Sfx.Swish());
        _scraps.gameObject.SetActive(true);
        _powder.gameObject.SetActive(true);
        Grips.Add("frame", _frame, Vector3.zero, new Vector3(0.6f, 0.1f, 0.5f));
        Show();
    }

    public override string Instruction => _texts.Get("sieve.task");
    public override (Vector3 from, Vector3 to) View => (new Vector3(0f, 1.75f, 0.62f), new Vector3(0f, 1.05f, -0.02f));

    public override void Update()
    {
        if (_game.Finished)
        {
            _ending += Time.unscaledDeltaTime;
            Finished = _ending >= EndSeconds;
            return;
        }
        var taken = Grips.Update();
        if (Grips.Held != null && Point(_frameAt, Vector3.up) is { } mouse)
        {
            if (taken) _grabbedAt = mouse.x - _frame.localPosition.x;
            _target = Mathf.Clamp(mouse.x - _grabbedAt, -StationModels.FrameSwing, StationModels.FrameSwing);
        }
        var x = Mathf.Lerp(_frame.localPosition.x, _target, 1f - Mathf.Exp(-FrameSpeed * Time.unscaledDeltaTime));
        _frame.localPosition = new Vector3(x, _frameAt.y, _frameAt.z);
        if (!_game.Move(x / StationModels.FrameSwing)) return;
        Play(_swish);
        Show();
        if (_game.Finished) Workbench.PlayDone();
    }

    private void Show()
    {
        // The leaves get fewer above while the heap grows below.
        for (var i = 0; i < _scraps.childCount; i++) _scraps.GetChild(i).gameObject.SetActive(i >= _game.Progress * _scraps.childCount);
        _powder.localScale = Vector3.one * Mathf.Max(0.05f, Mathf.Sqrt(_game.Progress));
    }
}

internal sealed class PressTask : StationTask
{
    private const float PlateSpeed = 8f, SnapDistance = 0.11f, EndSeconds = 1.6f, DialTurn = 270f, DialSweep = 0.22f, PlateGap = 0.035f;

    private readonly PressGame _game;
    private readonly Localizer _texts;
    private readonly Transform _plate, _lever, _dial, _packet, _cake, _heat, _pressure;
    private readonly Vector3 _plateAt, _leverAt;
    private readonly Quaternion _leverTurn, _dialTurn;
    private readonly AudioClip _thud, _done;
    private readonly int _quality;
    private Vector3 _grab;
    private bool _loaded, _wasDown;
    private float _dialValue, _dialFrom, _leverValue, _ending;

    public PressTask(Transform model, Localizer texts, int seconds, int quality) : base(model)
    {
        _texts = texts;
        _quality = quality;
        _game = new PressGame(seconds, UnityEngine.Random.Range(0f, 6.28f));
        _plate = Part(StationModels.PressPlate);
        _lever = Part(StationModels.PressLever);
        _dial = Part(StationModels.PressDial);
        _packet = Part(StationModels.PressPacket);
        _cake = Part(StationModels.PressCake);
        _heat = Part(StationModels.HeatMark);
        _pressure = Part(StationModels.PressureMark);
        (_plateAt, _leverAt, _leverTurn, _dialTurn) = (_plate.localPosition, _lever.localPosition, _lever.localRotation, _dial.localRotation);
        (_thud, _done) = (Clip(Sfx.Thud()), Clip(Sfx.Hiss()));
        _packet.gameObject.SetActive(true);
        _packet.localPosition = StationModels.PacketStart;
        _cake.gameObject.SetActive(false);
        Grips.Add("packet", _packet, Vector3.zero, new Vector3(0.2f, 0.08f, 0.15f));
        Grips.Add("dial", _dial, Vector3.zero, Vector3.one * 0.12f);
        Grips.Add("lever", _lever, new Vector3(0f, 0f, 0.05f), new Vector3(0.36f, 0.14f, 0.36f));
    }

    public PressResult Result => _game.Result;
    public override string Instruction => _game.Finished
        ? _texts.Get(Result == PressResult.Perfect && _quality == 0 ? "press.PerfectLow" : "press." + Result)
        : _texts.Get(_loaded ? "press.hold" : "press.load");
    public override (Vector3 from, Vector3 to) View => (new Vector3(0.05f, 1.62f, 1.15f), new Vector3(0.03f, 1.32f, 0f));

    public override void Update()
    {
        if (_game.Finished)
        {
            _leverValue = 0f;
            Move();
            _ending += Time.unscaledDeltaTime;
            Finished = _ending >= EndSeconds;
            return;
        }
        var taken = Grips.Update();
        if (!_loaded) Load(taken);
        else
        {
            Turn(taken);
            Pull(taken);
            _game.Step(Time.unscaledDeltaTime, _dialValue, _leverValue);
            Mark(_heat, _game.Heat);
            Mark(_pressure, _game.Pressure);
            if (_game.Finished) Finish();
        }
        Move();
    }

    private void Load(bool taken)
    {
        if (Grips.Held == "packet" && Point(new Vector3(0f, StationModels.PacketEnd.y + 0.05f, 0f), Vector3.up) is { } mouse)
        {
            if (taken) _grab = mouse - _packet.localPosition;
            var target = mouse - _grab;
            _packet.localPosition = new Vector3(Mathf.Clamp(target.x, -0.4f, 0.4f), StationModels.PacketEnd.y + 0.04f, Mathf.Clamp(target.z, -0.1f, 0.35f));
            return;
        }
        var end = StationModels.PacketEnd;
        var away = _packet.localPosition - end;
        away.y = 0f;
        if (away.magnitude > SnapDistance)
        {
            // Dropped elsewhere: it falls on the table.
            _packet.localPosition = Vector3.MoveTowards(_packet.localPosition, new Vector3(_packet.localPosition.x, StationModels.PacketStart.y, _packet.localPosition.z), Time.unscaledDeltaTime);
            return;
        }
        _packet.localPosition = end;
        _loaded = true;
        Grips.Disable("packet");
        Play(_thud, 0.2f);
    }

    private void Turn(bool taken)
    {
        if (Grips.Held != "dial" || Point(_dial.localPosition, Vector3.forward) is not { } mouse) return;
        // As on the burner of the chemistry station: sideways.
        if (taken) _dialFrom = _dialValue + Side(mouse) / DialSweep;
        _dialValue = Mathf.Clamp01(_dialFrom - Side(mouse) / DialSweep);
        _dial.localRotation = Quaternion.AngleAxis(-DialTurn * _dialValue, Vector3.forward) * _dialTurn;

        // Seen from the front, the model's +x is on the left.
        static float Side(Vector3 point) => point.x;
    }

    private void Pull(bool taken)
    {
        if (Grips.Held != "lever" || Point(_leverAt, Vector3.forward) is not { } mouse)
        {
            _leverValue = Mathf.MoveTowards(_leverValue, 0f, Time.unscaledDeltaTime * 3f);
            return;
        }
        var travel = Mathf.Max(0.15f, Mathf.Abs(StationModels.LeverTravel.y));
        if (taken) _grab = new Vector3(0f, mouse.y + _leverValue * travel, 0f);
        _leverValue = Mathf.Clamp01((_grab.y - mouse.y) / travel);
    }

    private void Move()
    {
        var follow = 1f - Mathf.Exp(-PlateSpeed * Time.unscaledDeltaTime);
        // The plate stays down as long as there is pressure.
        var down = Mathf.Max(_leverValue, _loaded && !_game.Finished ? Mathf.Clamp01(_game.Pressure * 4f) : 0f);
        _plate.localPosition = Vector3.Lerp(_plate.localPosition, _plateAt + Vector3.down * (down * (StationModels.PlateTravel - PlateGap)), follow);
        _lever.localPosition = Vector3.Lerp(_lever.localPosition, _leverAt + StationModels.LeverTravel * _leverValue, follow);
        _lever.localRotation = Quaternion.Slerp(_leverTurn, StationModels.LeverTurn * _leverTurn, _leverValue);
        var isDown = down > 0.9f;
        if (isDown && !_wasDown) Play(_thud);
        _wasDown = isDown;
        if (_loaded) _packet.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.55f, down), 1f);
    }

    private void Finish()
    {
        _packet.gameObject.SetActive(false);
        _cake.gameObject.SetActive(true);
        Grips.Disable("lever");
        Grips.Disable("dial");
        Workbench.Instruct(Instruction);
        if (Result == PressResult.Poor) Play(_done);
        else Workbench.PlayDone();
    }

    private static void Mark(Transform mark, float value)
    {
        var at = mark.localPosition;
        mark.localPosition = new Vector3(at.x, StationModels.GaugeBottom + value * StationModels.GaugeHeight, at.z);
    }
}
