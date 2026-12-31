using GrossetoMod.Core.Map;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The front door or gate and the lamps of a place for sale. Each PC opens its own door, so nothing travels over the network.</summary>
internal sealed class EstateDoor
{
    private const float Thickness = 0.06f, OpenDegrees = -100f, DegreesPerSecond = 260f, GateSpeed = 0.9f;
    private const float LampsWithin = 6f;
    private const float WarmPower = 1.9f, WhitePower = 1.3f, LampSpeed = 3f;
    /// <summary>What is still seen of a gate that is rolled up.</summary>
    private const float Rolled = 0.05f;

    private readonly GameObject _root;
    private readonly Transform _hinge;
    private readonly BoxCollider _leaf;
    /// <summary>As in the game's doors: while it is open for somebody else, the player stays out of what is not theirs.</summary>
    private readonly BoxCollider _keepOut;
    private readonly List<UsePrompt> _prompts = new();
    private readonly bool _rolling;
    private readonly float _lampsWithin;
    private readonly List<Light> _lamps = new();
    private readonly List<float> _powers = new();
    private readonly List<float> _on = new();
    private readonly HashSet<int> _dark = new();
    private readonly GameObject? _samples;
    private readonly List<Material> _materials = new();
    private readonly Vector3 _middle;
    private Bounds _inside;
    private float _angle, _power;
    private string _text = "";

    /// <param name="catalogue">What the board with the samples says, and what happens when it is used.</param>
    public EstateDoor(IEstate plan, Action onUsed, string catalogue, Action onSamples)
    {
        _root = new GameObject("GrossetoMod_Door_" + plan.Deed.Code);
        var front = plan.Front;
        var inwards = new Vector3(-front.Out.X, 0f, -front.Out.Z);
        _root.transform.SetPositionAndRotation(TownWorld.ToWorld(front.At(0f, Flat.Floor)), Quaternion.LookRotation(inwards, Vector3.up));
        _hinge = new GameObject("Hinge").transform;
        _hinge.SetParent(_root.transform, false);
        // A gate hangs from the top, a door on one side.
        _rolling = plan.Rolling;
        _hinge.localPosition = new Vector3(plan.Door.X - plan.Door.Y / 2f, _rolling ? plan.Door.Z : 0f, 0.28f);

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("the game's shader is missing");
        Material Colour(uint rgb)
        {
            var material = new Material(shader) { name = "GrossetoDoor" };
            material.SetColor("_BaseColor", new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f) * 0.74f);
            material.SetFloat("_Smoothness", 0.1f);
            _materials.Add(material);
            return material;
        }
        Material green = Colour(Paint.GreenShutter), light = Colour(Paint.Shade(Paint.GreenShutter, 1.25f)), iron = Colour(Paint.Iron);
        void Part(Vector3 at, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(_hinge, false);
            part.transform.localPosition = at;
            part.transform.localScale = size;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        float width = plan.Door.Y - 0.02f, height = plan.Door.Z - 0.02f;
        var center = new Vector3(plan.Door.Y / 2f, (_rolling ? -1f : 1f) * (height / 2f + 0.01f), 0f);
        if (_rolling)
        {
            var steel = Colour(0x7A8288);
            Part(center, new Vector3(width, height, Thickness), steel);
            for (var y = 0.12f; y < height; y += 0.24f) Part(new Vector3(center.x, -y, 0f), new Vector3(width, 0.05f, Thickness + 0.03f), iron);
        }
        else
        {
            Part(center, new Vector3(width, height, Thickness), green);
            foreach (var x in new[] { 0.3f, 0.8f })
            foreach (var (y, tall) in new[] { (0.55f, 0.75f), (1.55f, 0.95f) }) Part(new Vector3(x, y, 0f), new Vector3(0.36f, tall, Thickness + 0.03f), light);
            Part(new Vector3(1f, 1.05f, 0f), new Vector3(0.05f, 0.05f, Thickness + 0.16f), iron);
        }

        var body = new GameObject("Leaf");
        body.transform.SetParent(_hinge, false);
        _leaf = body.AddComponent<BoxCollider>();
        _leaf.center = center;
        _leaf.size = new Vector3(width, height, Thickness);
        var blocker = new GameObject("PlayerBlocker");
        blocker.transform.SetParent(_root.transform, false);
        _keepOut = blocker.AddComponent<BoxCollider>();
        _keepOut.center = new Vector3(plan.Door.X, plan.Door.Z / 2f, 0.28f);
        _keepOut.size = new Vector3(plan.Door.Y, plan.Door.Z, Thickness);
        _keepOut.enabled = false;
        var label = new GameObject("Label").transform;
        label.SetParent(_hinge, false);
        label.localPosition = _rolling ? new Vector3(center.x, 1.4f - plan.Door.Z, 0f) : new Vector3(0.95f, 1.25f, 0f);
        _prompts.Add(ReachBox.Add(_hinge, center, new Vector3(width, height, 0.24f), " ", _rolling ? 4f : 2.8f, label, onUsed).Item1);
        // Nobody reaches a gate that is rolled up: a switch on both sides of the wall.
        if (_rolling)
            foreach (var z in new[] { -0.07f, 0.42f })
            {
                var knob = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(knob.GetComponent<Collider>());
                knob.transform.SetParent(_root.transform, false);
                knob.transform.localPosition = new Vector3(plan.Door.X + plan.Door.Y / 2f + 0.42f, 1.3f, z);
                knob.transform.localScale = new Vector3(0.2f, 0.3f, 0.12f);
                knob.GetComponent<MeshRenderer>().sharedMaterial = light;
                var at = new GameObject("Switch").transform;
                at.SetParent(_root.transform, false);
                at.localPosition = knob.transform.localPosition;
                _prompts.Add(ReachBox.Add(_root.transform, at.localPosition, new Vector3(0.3f, 0.4f, 0.24f), " ", 2.8f, at, onUsed).Item1);
            }

        foreach (var at in plan.Lamps)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(_root.transform, false);
            lamp.transform.position = TownWorld.ToWorld(at) - Vector3.up * 0.15f;
            lamp.type = LightType.Point;
            lamp.range = plan.LampRange;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            _lamps.Add(lamp);
            _powers.Add(0f);
            _on.Add(1f);
            SetLamp(_lamps.Count - 1, plan.White, 1f);
        }
        if (plan.Samples is { } board)
        {
            _samples = new GameObject("Samples");
            _samples.transform.SetParent(_root.transform, false);
            _samples.transform.SetPositionAndRotation(TownWorld.ToWorld(board.Origin), Quaternion.LookRotation(new Vector3(board.Out.X, 0f, board.Out.Z), Vector3.up));
            ReachBox.Add(_samples.transform, Vector3.zero, new Vector3(Estates.SamplesWide * 2f, Estates.SamplesHigh * 2f, 0.12f), catalogue, 2.8f, null, onSamples);
            _samples.SetActive(false);
        }
        _middle = TownWorld.ToWorld(plan.Middle);
        _inside.SetMinMax(new Vector3(plan.Left, -1f, 0f), new Vector3(plan.Right, plan.Height + 0.5f, plan.Depth));
        _lampsWithin = LampsWithin + Mathf.Max(plan.Right - plan.Left, plan.Depth);
    }

    /// <summary>What the players chose. See also <see cref="Update"/>.</summary>
    public bool Open { get; private set; }

    public void SetText(string text)
    {
        if (_text == text) return;
        _text = text;
        foreach (var prompt in _prompts) prompt.SetText(text);
    }

    public void Toggle() => Open = !Open;

    /// <summary>Whether the board with the samples can be used.</summary>
    public void OfferSamples(bool offered)
    {
        if (_samples != null && _samples.activeSelf != offered) _samples.SetActive(offered);
    }

    /// <param name="index">In the order of <see cref="IEstate.Lamps"/>.</param>
    /// <param name="part">Of the usual power.</param>
    public void SetLamp(int index, bool white, float part)
    {
        _lamps[index].color = white ? new Color(0.95f, 0.98f, 1f) : new Color(1f, 0.86f, 0.66f);
        _powers[index] = (white ? WhitePower : WarmPower) * part;
    }

    public int LampCount => _lamps.Count;

    /// <summary>What the switch on the wall says.</summary>
    public void Light(int index, bool on)
    {
        if (on) _dark.Remove(index);
        else _dark.Add(index);
    }

    /// <param name="passing">Somebody is on the way in or out: it opens and closes by itself.</param>
    /// <param name="welcome">Whether the player may go in.</param>
    public void Update(Vector3 player, bool passing, bool welcome)
    {
        var wanted = !Open && !passing ? 0f : _rolling ? 1f - Rolled : OpenDegrees;
        // Before the leaf gives way.
        var shut = !welcome && (_angle != 0f || wanted != 0f);
        if (_keepOut.enabled != shut) _keepOut.enabled = shut;
        var moving = Mathf.Abs(_angle - wanted) > (_rolling ? 0.002f : 0.1f);
        if (moving)
        {
            _angle = Mathf.MoveTowards(_angle, wanted, (_rolling ? GateSpeed : DegreesPerSecond) * Time.deltaTime);
            if (_rolling) _hinge.localScale = new Vector3(1f, 1f - _angle, 1f);
            else _hinge.localRotation = Quaternion.Euler(0f, _angle, 0f);
        }
        // Nobody gets pushed through a wall by the moving leaf.
        if (_leaf.isTrigger != moving) _leaf.isTrigger = moving;
        // The lamps have no shadows and would shine on the street through the walls: they are only lit for whoever can look in.
        var near = (player - _middle).sqrMagnitude < _lampsWithin * _lampsWithin && (_angle != 0f || _inside.Contains(_root.transform.InverseTransformPoint(player)));
        _power = Mathf.MoveTowards(_power, near ? 1f : 0f, LampSpeed * Time.deltaTime);
        for (var i = 0; i < _lamps.Count; i++)
        {
            _on[i] = Mathf.MoveTowards(_on[i], _dark.Contains(i) ? 0f : 1f, 8f * Time.deltaTime);
            var (lamp, power) = (_lamps[i], _power * _powers[i] * _on[i]);
            var on = power > 0f;
            if (lamp.enabled != on) lamp.enabled = on;
            if (on && lamp.intensity != power) lamp.intensity = power;
        }
    }

    public void Discard()
    {
        if (_root != null) Object.Destroy(_root);
        foreach (var material in _materials)
            if (material != null) Object.Destroy(material);
        _materials.Clear();
    }
}
