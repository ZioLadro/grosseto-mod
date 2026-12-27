using GrossetoMod.Core.Map;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The front door and the lamps of the flat. Each PC opens its own door, so nothing travels over the network.</summary>
internal sealed class FlatDoor
{
    private const float Thickness = 0.06f, OpenDegrees = -100f, DegreesPerSecond = 260f;
    private const float LampsWithin = 14f;

    private readonly GameObject _root;
    private readonly Transform _hinge;
    private readonly BoxCollider _leaf;
    private readonly UsePrompt _prompt;
    private readonly List<Light> _lamps = new();
    private readonly List<Material> _materials = new();
    private readonly Vector3 _middle;
    private float _angle;
    private string _text = "";

    public FlatDoor(Flat plan, Action onUsed)
    {
        _root = new GameObject("GrossetoMod_FlatDoor");
        var front = plan.Front;
        var inwards = new Vector3(-front.Out.X, 0f, -front.Out.Z);
        _root.transform.SetPositionAndRotation(TownWorld.ToWorld(front.At(0f, Flat.Floor)), Quaternion.LookRotation(inwards, Vector3.up));
        _hinge = new GameObject("Hinge").transform;
        _hinge.SetParent(_root.transform, false);
        _hinge.localPosition = new Vector3(Flat.DoorAt - Flat.DoorWidth / 2f, 0f, 0.28f);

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
        const float width = Flat.DoorWidth - 0.02f, height = Flat.DoorHeight - 0.02f;
        var center = new Vector3(Flat.DoorWidth / 2f, height / 2f + 0.01f, 0f);
        Part(center, new Vector3(width, height, Thickness), green);
        foreach (var x in new[] { 0.3f, 0.8f })
        foreach (var (y, tall) in new[] { (0.55f, 0.75f), (1.55f, 0.95f) }) Part(new Vector3(x, y, 0f), new Vector3(0.36f, tall, Thickness + 0.03f), light);
        Part(new Vector3(1f, 1.05f, 0f), new Vector3(0.05f, 0.05f, Thickness + 0.16f), iron);

        var body = new GameObject("Leaf");
        body.transform.SetParent(_hinge, false);
        _leaf = body.AddComponent<BoxCollider>();
        _leaf.center = center;
        _leaf.size = new Vector3(width, height, Thickness);
        var label = new GameObject("Label").transform;
        label.SetParent(_hinge, false);
        label.localPosition = new Vector3(0.95f, 1.25f, 0f);
        (_prompt, _) = ReachBox.Add(_hinge, center, new Vector3(width, height, 0.24f), " ", 2.8f, label, onUsed);

        foreach (var at in plan.Lamps)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(_root.transform, false);
            lamp.transform.position = TownWorld.ToWorld(at) - Vector3.up * 0.15f;
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.86f, 0.66f);
            lamp.range = 7.5f;
            lamp.intensity = 2.2f;
            lamp.shadows = LightShadows.None;
            lamp.enabled = false;
            _lamps.Add(lamp);
        }
        _middle = TownWorld.ToWorld(plan.At(3.5f, 4.4f));
    }

    public bool Open { get; private set; }

    public void SetText(string text)
    {
        if (_text != text) _prompt.SetText(_text = text);
    }

    public void Toggle() => Open = !Open;

    public void Update(Vector3 player)
    {
        var wanted = Open ? OpenDegrees : 0f;
        var moving = Mathf.Abs(_angle - wanted) > 0.1f;
        if (moving)
        {
            _angle = Mathf.MoveTowards(_angle, wanted, DegreesPerSecond * Time.deltaTime);
            _hinge.localRotation = Quaternion.Euler(0f, _angle, 0f);
        }
        // Nobody gets pushed through a wall by the moving leaf.
        if (_leaf.isTrigger != moving) _leaf.isTrigger = moving;
        var near = (player - _middle).sqrMagnitude < LampsWithin * LampsWithin;
        foreach (var lamp in _lamps)
            if (lamp.enabled != near) lamp.enabled = near;
    }

    public void Discard()
    {
        if (_root != null) Object.Destroy(_root);
        foreach (var material in _materials)
            if (material != null) Object.Destroy(material);
        _materials.Clear();
    }
}
