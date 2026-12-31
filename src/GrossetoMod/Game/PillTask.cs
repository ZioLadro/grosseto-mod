using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Pills;
using GrossetoMod.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The base into the hopper, then five strokes of the lever: each drops two pills into the tray.</summary>
internal sealed class PillTask : StationTask
{
    private const float PlateSpeed = 14f, SnapDistance = 0.13f, PourSeconds = 0.9f, EndSeconds = 1.6f, PlateGap = 0.035f, FallSpeed = 9f, PillSize = 1.7f;
    private const int PerStroke = PillFormula.PillsPerCycle / PillGame.Strokes;

    private readonly PillGame _game = new(() => UnityEngine.Random.value);
    private readonly Localizer _texts;
    private readonly PillLook _look;
    private readonly Transform _plate, _lever, _bag, _heap, _tray, _zone, _mark;
    private readonly Vector3 _plateAt, _leverAt;
    private readonly Quaternion _leverTurn;
    private readonly AudioClip _thud, _pour, _bad;
    private readonly List<(Transform pill, Vector3 to)> _pills = new();
    private Vector3 _grab;
    private bool _loaded, _wasDown;
    private float _leverValue, _pouring, _ending;

    public PillTask(Transform model, Localizer texts, PillLook look) : base(model)
    {
        (_texts, _look) = (texts, look);
        _plate = Part(StationModels.PillPlate);
        _lever = Part(StationModels.PillLever);
        _bag = Part(StationModels.PillJar);
        _heap = Part(StationModels.PillHeap);
        _zone = Part(StationModels.PillZone);
        _mark = Part(StationModels.PillMark);
        _tray = Model.GetComponentsInChildren<Transform>(true).First(t => t.name == StationModels.PillTray);
        (_plateAt, _leverAt, _leverTurn) = (_plate.localPosition, _lever.localPosition, _lever.localRotation);
        (_thud, _pour, _bad) = (Clip(Sfx.Thud()), Clip(Sfx.Swish()), Clip(Sfx.Hiss()));
        _bag.gameObject.SetActive(true);
        _bag.localPosition = StationModels.JarStart;
        Grips.Add("bag", _bag, Vector3.zero, new Vector3(0.13f, 0.14f, 0.13f));
        Grips.Add("lever", _lever, new Vector3(0f, 0f, 0.05f), new Vector3(0.36f, 0.14f, 0.36f));
        Show();
    }

    public PressResult Result => _game.Result;
    public override string Instruction => _game.Finished ? _texts.Get("pillpress." + Result)
        : _loaded ? _texts.Get("pillpress.press", _game.Done + 1, PillGame.Strokes) : _texts.Get("pillpress.load");
    public override (Vector3 from, Vector3 to) View => (new Vector3(0.02f, 1.72f, 1.2f), new Vector3(0.01f, 1.3f, 0f));

    public override void Update()
    {
        Fall();
        if (_game.Finished)
        {
            _leverValue = 0f;
            Move();
            _ending += Time.unscaledDeltaTime;
            Finished = _ending >= EndSeconds;
            return;
        }
        var taken = Grips.Update();
        if (_pouring > 0f) Pour();
        else if (!_loaded) Load(taken);
        else
        {
            Pull(taken);
            var stroke = _game.Step(Time.unscaledDeltaTime, _leverValue);
            if (stroke != Stroke.None) Struck(stroke);
        }
        Show();
        Move();
    }

    private void Load(bool taken)
    {
        var (start, end) = (StationModels.JarStart, StationModels.JarEnd);
        if (Grips.Held == "bag" && Point(start, Vector3.forward) is { } mouse)
        {
            if (taken) _grab = mouse - _bag.localPosition;
            var target = mouse - _grab;
            _bag.localPosition = new Vector3(Mathf.Clamp(target.x, -0.45f, 0.45f), Mathf.Clamp(target.y, start.y, 1.75f), start.z);
            // Seen from the front the hopper is further away: what counts is to be over it.
            if (Mathf.Abs(_bag.localPosition.x - end.x) > SnapDistance || _bag.localPosition.y < end.y - 0.08f) return;
            Grips.Disable("bag");
            _pouring = 0.0001f;
            Play(_pour);
            return;
        }
        _bag.localPosition = Vector3.MoveTowards(_bag.localPosition, new Vector3(_bag.localPosition.x, start.y, start.z), Time.unscaledDeltaTime * 1.5f);
    }

    private void Pour()
    {
        _pouring += Time.unscaledDeltaTime / PourSeconds;
        var follow = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
        _bag.localPosition = Vector3.Lerp(_bag.localPosition, StationModels.JarEnd + new Vector3(-0.07f, 0.02f, 0f), follow);
        _bag.localRotation = Quaternion.Slerp(_bag.localRotation, Quaternion.Euler(0f, 0f, -125f), follow);
        _heap.gameObject.SetActive(_pouring > 0.4f);
        if (_pouring < 1f) return;
        _pouring = 0f;
        _loaded = true;
        _bag.gameObject.SetActive(false);
    }

    private void Pull(bool taken)
    {
        if (Grips.Held != "lever" || Point(_leverAt, Vector3.forward) is not { } mouse)
        {
            _leverValue = Mathf.MoveTowards(_leverValue, 0f, Time.unscaledDeltaTime * 8f);
            return;
        }
        var travel = Mathf.Max(0.15f, Mathf.Abs(StationModels.LeverTravel.y));
        if (taken) _grab = new Vector3(0f, mouse.y + _leverValue * travel, 0f);
        _leverValue = Mathf.Clamp01((_grab.y - mouse.y) / travel);
    }

    private void Struck(Stroke stroke)
    {
        if (stroke == Stroke.Good) Play(_thud, 0.5f);
        else Play(_bad, 0.25f);
        for (var i = 0; i < PerStroke; i++)
        {
            var number = _pills.Count;
            var pill = Object.Instantiate(PillModels.Piece(_look), _tray, false).transform;
            pill.localScale = Vector3.one * PillSize;
            // Spoiled ones end up crooked.
            pill.localRotation = Quaternion.Euler(stroke == Stroke.Good ? 0f : 22f, 180f + UnityEngine.Random.Range(-25f, 25f), 0f);
            pill.localPosition = new Vector3(-0.13f + number % 5 * 0.065f, 0.05f, -0.2f);
            _pills.Add((pill, new Vector3(-0.13f + number % 5 * 0.065f, stroke == Stroke.Good ? 0.005f : 0.011f, -0.03f + number / 5 * 0.06f)));
        }
        _heap.localScale = Vector3.one * Mathf.Max(0.05f, 1f - (float)_game.Done / PillGame.Strokes);
        if (!_game.Finished) return;
        Grips.Disable("lever");
        _heap.gameObject.SetActive(false);
        if (Result != PressResult.Poor) Workbench.PlayDone();
    }

    private void Fall()
    {
        var follow = 1f - Mathf.Exp(-FallSpeed * Time.unscaledDeltaTime);
        foreach (var (pill, to) in _pills) pill.localPosition = Vector3.Lerp(pill.localPosition, to, follow);
    }

    private void Show()
    {
        var (low, high) = _game.Zone;
        var zone = _zone.localPosition;
        _zone.localPosition = new Vector3(zone.x, StationModels.GaugeBottom + low * StationModels.GaugeHeight, zone.z);
        _zone.localScale = new Vector3(1f, (high - low) * StationModels.GaugeHeight, 1f);
        var mark = _mark.localPosition;
        _mark.localPosition = new Vector3(mark.x, StationModels.GaugeBottom + _game.Pressure * StationModels.GaugeHeight, mark.z);
    }

    private void Move()
    {
        var follow = 1f - Mathf.Exp(-PlateSpeed * Time.unscaledDeltaTime);
        _plate.localPosition = Vector3.Lerp(_plate.localPosition, _plateAt + Vector3.down * (_leverValue * (StationModels.PlateTravel - PlateGap)), follow);
        _lever.localPosition = Vector3.Lerp(_lever.localPosition, _leverAt + StationModels.LeverTravel * _leverValue, follow);
        _lever.localRotation = Quaternion.Slerp(_leverTurn, StationModels.LeverTurn * _leverTurn, _leverValue);
        var isDown = _leverValue > 0.9f;
        if (isDown && !_wasDown) Play(_thud, 0.2f);
        _wasDown = isDown;
    }

    protected override void Clear()
    {
        foreach (var (pill, _) in _pills)
            if (pill != null) Object.Destroy(pill.gameObject);
        _pills.Clear();
    }
}
