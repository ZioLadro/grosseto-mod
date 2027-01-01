using GrossetoMod.Core.Hash;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppTMPro;
using UnityEngine;
using BuildableItemDefinition = Il2CppScheduleOne.ItemFramework.BuildableItemDefinition;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The sieve and the press, put together while the game runs from the game's own stations: same meshes, same
/// materials, nothing copied to disk. Shared materials are only used as they are; where another color is needed
/// it goes on a copy. The front is towards +z, as in the game's stations.
/// </summary>
internal static class StationModels
{
    /// <summary>Moving parts, found again by name in every placed station.</summary>
    public const string SieveFrame = "GrossetoSieveFrame", SieveScraps = "GrossetoSieveScraps", SievePowder = "GrossetoSievePowder",
        PressPlate = "GrossetoPressPlate", PressLever = "GrossetoPressLever", PressDial = "GrossetoPressDial", PressPacket = "GrossetoPressPacket", PressCake = "GrossetoPressCake",
        HeatMark = "GrossetoHeatMark", PressureMark = "GrossetoPressureMark", HotPlate = "GrossetoHotPlate",
        AutoHead = "GrossetoAutoHead", AutoCake = "GrossetoAutoCake", AutoLight = "GrossetoAutoLight", AutoScreen = "GrossetoAutoScreen",
        PillPlate = "GrossetoPillPlate", PillLever = "GrossetoPillLever", PillJar = "GrossetoPillJar", PillHeap = "GrossetoPillHeap", PillTray = "GrossetoPillTray", PillZone = "GrossetoPillZone", PillMark = "GrossetoPillMark";

    /// <summary>Where things are, in the model's own space.</summary>
    public static readonly Vector3 PacketStart = new(-0.27f, 1.04f, 0.16f), PacketEnd = new(0f, 1.06f, 0.05f);
    public const float GaugeBottom = -0.02f, GaugeHeight = 0.17f, FrameSwing = 0.13f, TableTop = 0.97f;
    /// <summary>The bag of base on the table, and over the hopper of the pill press.</summary>
    public static readonly Vector3 JarStart = new(-0.36f, 1.05f, 0.3f), JarEnd = new(-0.3f, 1.55f, 0.06f);
    /// <summary>How far down the head of the automatic press goes.</summary>
    public const float AutoTravel = 0.31f;
    /// <summary>How far down the press and its lever go; read from the game's brick press.</summary>
    public static float PlateTravel { get; private set; } = 0.45f;
    public static Vector3 LeverTravel { get; private set; } = new(0f, -0.4f, 0f);
    public static Quaternion LeverTurn { get; private set; } = Quaternion.identity;

    public static GameObject Sieve()
    {
        var root = Root("GrossetoSieveModel");
        var table = Prefab("mixingstation");
        var half = new GameObject("Table").transform;
        half.SetParent(root.transform, false);
        Copy(table, "2x1 Metal Table/2x1 metal table/Top", half, Vector3.zero);
        Copy(table, "2x1 Metal Table/2x1 metal table/Legs", half, Vector3.zero);
        // The game's table is two metres wide.
        half.localScale = new Vector3(0.5f, 1f, 1f);

        var tray = Pivot(root.transform, "Tray", new Vector3(0f, TableTop, 0f));
        var trayMesh = Copy(Prefab("chemistrystation"), "Metal Table Rack/Tray (1)/tray", tray, Vector3.zero);
        trayMesh.localPosition = new Vector3(0f, 0.02f, 0f);
        trayMesh.localRotation = Quaternion.Euler(0f, 90f, 0f) * trayMesh.localRotation;

        var wood = Plain(new Color(0.5f, 0.35f, 0.2f), 0.15f);
        var wire = Plain(new Color(0.62f, 0.64f, 0.66f), 0.5f);
        Boxes(root.transform, "Rails", wood, (new Vector3(0f, 1.035f, 0.225f), new Vector3(0.86f, 0.03f, 0.03f)), (new Vector3(0f, 1.035f, -0.225f), new Vector3(0.86f, 0.03f, 0.03f)),
            (new Vector3(0.41f, 0.995f, 0.225f), new Vector3(0.03f, 0.05f, 0.03f)), (new Vector3(-0.41f, 0.995f, 0.225f), new Vector3(0.03f, 0.05f, 0.03f)),
            (new Vector3(0.41f, 0.995f, -0.225f), new Vector3(0.03f, 0.05f, 0.03f)), (new Vector3(-0.41f, 0.995f, -0.225f), new Vector3(0.03f, 0.05f, 0.03f)));

        var frame = Pivot(root.transform, SieveFrame, new Vector3(0f, 1.085f, 0f));
        Boxes(frame, "Wood", wood, (new Vector3(0f, 0f, 0.225f), new Vector3(0.56f, 0.07f, 0.022f)), (new Vector3(0f, 0f, -0.225f), new Vector3(0.56f, 0.07f, 0.022f)),
            (new Vector3(0.27f, 0f, 0f), new Vector3(0.022f, 0.07f, 0.45f)), (new Vector3(-0.27f, 0f, 0f), new Vector3(0.022f, 0.07f, 0.45f)));
        var wires = new List<(Vector3, Vector3)>();
        for (var i = 1; i < 18; i++) wires.Add((new Vector3(-0.27f + i * 0.03f, -0.025f, 0f), new Vector3(0.003f, 0.003f, 0.44f)));
        for (var i = 1; i < 15; i++) wires.Add((new Vector3(0f, -0.025f, -0.225f + i * 0.03f), new Vector3(0.54f, 0.003f, 0.003f)));
        Boxes(frame, "Wires", wire, wires.ToArray());

        var scraps = Pivot(frame, SieveScraps, new Vector3(0f, -0.015f, 0f));
        var dry = Prefab("dryingrack");
        for (var i = 0; i < 16; i++)
        {
            var leaf = Copy(dry, "Drying rack/drying rack/Line/GameObject/CocaLeaf/Coca Leaf/Coca leaf/Leaf", scraps, Vector3.zero);
            ScrapModels.Put(leaf);
            leaf.localScale *= 0.55f;
            leaf.localRotation = Quaternion.Euler(80f + i % 3 * 10f, i * 67f, 0f) * leaf.localRotation;
            leaf.localPosition = new Vector3(-0.2f + i % 4 * 0.13f + i / 4 % 2 * 0.03f, i % 3 * 0.006f, -0.15f + i / 4 * 0.1f);
        }
        var powder = Pivot(root.transform, SievePowder, new Vector3(0f, TableTop + 0.012f, 0f));
        Loft(powder, "Heap", Plain(new Color(0.42f, 0.42f, 0.2f), 0f), new Ring(0f, 0f, 0.2f, 0.15f), new Ring(0.014f, 0f, 0.14f, 0.1f), new Ring(0.026f, 0f, 0.05f, 0.04f));
        // Only there while somebody works.
        scraps.gameObject.SetActive(false);
        powder.gameObject.SetActive(false);
        return root;
    }

    public static GameObject Press()
    {
        var root = Root("GrossetoPressModel");
        Frame(root.transform, PressPlate, PressLever);

        var steel = Plain(new Color(0.42f, 0.44f, 0.47f), 0.55f);
        Boxes(root.transform, HotPlate, steel, (new Vector3(0f, 1.015f, 0.05f), new Vector3(0.34f, 0.05f, 0.24f)));
        Panel(root.transform, steel);

        var packet = Pivot(root.transform, PressPacket, PacketStart);
        Boxes(packet, "Paper", Plain(new Color(0.8f, 0.74f, 0.6f), 0.05f), (Vector3.zero, new Vector3(0.16f, 0.035f, 0.11f)), (new Vector3(0f, 0.002f, 0f), new Vector3(0.012f, 0.037f, 0.112f)));
        var cake = Pivot(root.transform, PressCake, PacketEnd - new Vector3(0f, 0.012f, 0f));
        Boxes(cake, "Slab", Plain(new Color(0.33f, 0.2f, 0.09f), 0.25f), (Vector3.zero, new Vector3(0.18f, 0.018f, 0.12f)));
        packet.gameObject.SetActive(false);
        cake.gameObject.SetActive(false);
        return root;
    }

    /// <summary>The same frame with a hopper, a block with the dies, and a tray for the pills in front.</summary>
    public static GameObject PillPress()
    {
        var root = Root("GrossetoPillPressModel");
        Frame(root.transform, PillPlate, PillLever);
        var steel = Plain(new Color(0.42f, 0.44f, 0.47f), 0.55f);
        var dark = Plain(new Color(0.12f, 0.13f, 0.14f), 0.4f);
        Boxes(root.transform, "Block", steel, (new Vector3(0f, 1.015f, 0.03f), new Vector3(0.36f, 0.05f, 0.2f)));
        Boxes(root.transform, "Dies", dark, Enumerable.Range(0, 10).Select(i => (new Vector3(-0.13f + i % 5 * 0.065f, 1.0405f, -0.005f + i / 5 * 0.07f), new Vector3(0.03f, 0.002f, 0.03f))).ToArray());

        // The hopper stands beside the plate and feeds the block through a pipe.
        var hopper = Pivot(root.transform, "Hopper", new Vector3(JarEnd.x, 1.2f, JarEnd.z));
        Loft(hopper, "Funnel", steel, new Ring(0f, 0f, 0.025f, 0.025f), new Ring(0.06f, 0f, 0.03f, 0.03f), new Ring(0.2f, 0f, 0.1f, 0.1f), new Ring(0.22f, 0f, 0.1f, 0.1f));
        Loft(hopper, "Mouth", dark, new Ring(0.2195f, 0f, 0.088f, 0.088f), new Ring(0.221f, 0f, 0.088f, 0.088f));
        Boxes(hopper, "Pipe", steel, (new Vector3(0f, -0.09f, 0f), new Vector3(0.04f, 0.2f, 0.04f)), (new Vector3(0.07f, -0.17f, 0f), new Vector3(0.16f, 0.035f, 0.035f)));
        Loft(Pivot(hopper, PillHeap, new Vector3(0f, 0.2205f, 0f)), "Heap", Plain(new Color(0.95f, 0.9f, 0.92f), 0f), new Ring(0f, 0f, 0.086f, 0.086f), new Ring(0.014f, 0f, 0.05f, 0.05f), new Ring(0.02f, 0f, 0.015f, 0.015f));

        var tray = Pivot(root.transform, PillTray, new Vector3(0f, 1f, 0.27f));
        Boxes(tray, "Tray", steel, (new Vector3(0f, 0f, 0f), new Vector3(0.36f, 0.008f, 0.16f)), (new Vector3(0f, 0.012f, 0.08f), new Vector3(0.36f, 0.03f, 0.008f)), (new Vector3(0f, 0.012f, -0.08f), new Vector3(0.36f, 0.03f, 0.008f)),
            (new Vector3(0.18f, 0.012f, 0f), new Vector3(0.008f, 0.03f, 0.168f)), (new Vector3(-0.18f, 0.012f, 0f), new Vector3(0.008f, 0.03f, 0.168f)));

        var panel = Pivot(root.transform, "Panel", new Vector3(0.3f, 1.2f, 0.02f));
        Boxes(panel, "Box", steel, (new Vector3(0f, 0.06f, 0f), new Vector3(0.14f, 0.28f, 0.08f)), (new Vector3(0f, -0.13f, 0f), new Vector3(0.05f, 0.12f, 0.05f)));
        Boxes(panel, "Face", dark, (new Vector3(0f, 0.065f, 0.041f), new Vector3(0.12f, 0.25f, 0.006f)));
        Boxes(panel, "Slot", Glow(new Color(0.03f, 0.03f, 0.035f)), (new Vector3(0f, GaugeBottom + GaugeHeight / 2f, 0.046f), new Vector3(0.06f, GaugeHeight + 0.01f, 0.004f)));
        // One high: the task gives it its height.
        Boxes(Pivot(panel, PillZone, new Vector3(0f, GaugeBottom, 0.047f)), "Green", Glow(new Color(0.16f, 0.6f, 0.25f)), (new Vector3(0f, 0.5f, 0f), new Vector3(0.056f, 1f, 0.004f)));
        Boxes(Pivot(panel, PillMark, new Vector3(0f, GaugeBottom, 0.05f)), "Bar", Glow(new Color(0.45f, 0.75f, 1f)), (Vector3.zero, new Vector3(0.074f, 0.008f, 0.004f)));
        root.GetComponentsInChildren<Transform>(true).First(t => t.name == PillZone).localScale = new Vector3(1f, GaugeHeight * 0.2f, 1f);

        var bag = Pivot(root.transform, PillJar, JarStart);
        Loft(bag, "Tub", Plain(new Color(0.93f, 0.94f, 0.95f), 0.4f), new Ring(-0.055f, 0f, 0.045f, 0.045f), new Ring(0.035f, 0f, 0.045f, 0.045f), new Ring(0.045f, 0f, 0.038f, 0.038f));
        Loft(bag, "Label", Plain(new Color(0.85f, 0.3f, 0.45f), 0.3f), new Ring(-0.03f, 0f, 0.0465f, 0.0465f), new Ring(0.015f, 0f, 0.0465f, 0.0465f));
        root.GetComponentsInChildren<Transform>(true).First(t => t.name == PillHeap).gameObject.SetActive(false);
        bag.gameObject.SetActive(false);
        return root;
    }

    /// <summary>The body, the plate and the lever of the game's brick press.</summary>
    private static void Frame(Transform root, string plateName, string leverName)
    {
        var prefab = Prefab("brickpress");
        const string Parts = "Brick press/brick press/";
        Copy(prefab, Parts + "Main", root, Vector3.zero);

        var game = prefab.GetComponent<BrickPress>();
        var plateFrom = prefab.InverseTransformPoint(game.PressTransform_Raised.position);
        PlateTravel = plateFrom.y - prefab.InverseTransformPoint(game.PressTransform_Lowered.position).y;
        var lever = game.Handle;
        LeverTravel = prefab.InverseTransformPoint(lever.LoweredTransform.position) - prefab.InverseTransformPoint(lever.RaisedTransform.position);
        LeverTurn = lever.LoweredTransform.rotation * Quaternion.Inverse(lever.RaisedTransform.rotation);

        var plate = Pivot(root, plateName, plateFrom);
        Copy(prefab, Parts + "Press", plate, plateFrom, prefab.InverseTransformPoint(game.PressTransform.position) - plateFrom);
        Copy(prefab, Parts + "Press/Spring", plate, plateFrom, prefab.InverseTransformPoint(game.PressTransform.position) - plateFrom);
        var leverAt = prefab.InverseTransformPoint(lever.RaisedTransform.position);
        Copy(prefab, Parts + "HandleContainer/Handle (1)", Pivot(root, leverName, leverAt), leverAt);
    }

    /// <summary>The advanced mixing station with a press in place of its bowl.</summary>
    public static GameObject AutoPress()
    {
        var root = Root("GrossetoAutoPressModel");
        var prefab = Prefab("mixingstationmk2");
        const string Parts = "Mixing Station/Mixing station/";
        foreach (var part in new[] { "Main", "Pole", "Pole.001", "ButtonCase", "ButtonCase/Button", "ButtonCase.001", "ButtonCase.001/Button.001", "ButtonCase.002", "ButtonCase.002/Button.002" })
            Copy(prefab, Parts + part, root.transform, Vector3.zero);

        var steel = Plain(new Color(0.42f, 0.44f, 0.47f), 0.55f);
        // Over the hole of the bowl.
        Boxes(root.transform, "Bed", steel, (new Vector3(-0.11f, 1.27f, -0.08f), new Vector3(0.56f, 0.08f, 0.56f)), (new Vector3(-0.11f, 1.325f, -0.13f), new Vector3(0.42f, 0.03f, 0.38f)),
            (new Vector3(-0.11f, 0.75f, -0.13f), new Vector3(0.24f, 0.98f, 0.24f)));
        var headAt = prefab.InverseTransformPoint((prefab.Find(Parts + "Head") ?? throw new InvalidOperationException("the mixing station has no head")).position);
        var head = Pivot(root.transform, AutoHead, headAt);
        Copy(prefab, Parts + "Head", head, headAt);
        Copy(prefab, Parts + "Head/Lid", head, headAt);
        Copy(prefab, Parts + "Head/Light", Pivot(head, AutoLight, Vector3.zero), headAt);
        Boxes(head, "Plate", steel, (new Vector3(-0.11f, 1.69f, -0.13f) - headAt, new Vector3(0.38f, 0.05f, 0.34f)), (new Vector3(-0.11f, 1.75f, -0.13f) - headAt, new Vector3(0.12f, 0.1f, 0.12f)));

        var cake = Pivot(root.transform, AutoCake, new Vector3(-0.11f, 1.347f, -0.13f));
        Boxes(cake, "Slabs", Plain(new Color(0.33f, 0.2f, 0.09f), 0.25f), (new Vector3(-0.09f, 0f, 0f), new Vector3(0.14f, 0.014f, 0.22f)), (new Vector3(0.09f, 0f, 0f), new Vector3(0.14f, 0.014f, 0.22f)));
        cake.gameObject.SetActive(false);

        var source = prefab.Find(Parts + "Main/Canvas") ?? throw new InvalidOperationException("the mixing station has no screen");
        var screen = Pivot(root.transform, AutoScreen, prefab.InverseTransformPoint(source.position));
        screen.localRotation = Quaternion.Inverse(prefab.rotation) * source.rotation;
        screen.localScale = source.lossyScale;
        var canvas = Object.Instantiate(source.gameObject, screen, false).transform;
        canvas.localPosition = Vector3.zero;
        canvas.localRotation = Quaternion.identity;
        canvas.localScale = Vector3.one;
        Object.DestroyImmediate(canvas.Find("Output").gameObject);
        // Two lines in the middle, in place of the mixed product.
        var progress = canvas.Find("Progress").GetComponent<TMP_Text>();
        var place = progress.rectTransform;
        var middle = new Vector2(0.5f, 0.5f);
        (place.anchorMin, place.anchorMax, place.pivot) = (middle, middle, middle);
        place.anchoredPosition = new Vector2(0f, -progress.fontSize * 0.4f);
        progress.enableAutoSizing = false;
        progress.fontSize *= 1.35f;
        progress.alignment = TextAlignmentOptions.Center;
        progress.enableWordWrapping = false;
        progress.overflowMode = TextOverflowModes.Overflow;
        foreach (var translation in canvas.GetComponentsInChildren<UnityEngine.Localization.Components.LocalizeStringEvent>(true)) Object.DestroyImmediate(translation);
        return root;
    }

    /// <summary>The game's own two materials of the lamp.</summary>
    public static void SetLight(Renderer lamp, bool on)
    {
        var light = Prefab("mixingstationmk2").Find("Mixing Station/Mixing station/Head/Light").GetComponent<Il2CppScheduleOne.Misc.ToggleableLight>();
        var materials = lamp.sharedMaterials;
        materials[light.MaterialIndex] = on ? light.lightOnMat : light.lightOffMat;
        lamp.sharedMaterials = materials;
    }

    private static void Panel(Transform root, Material steel)
    {
        var panel = Pivot(root, "Panel", new Vector3(0.3f, 1.16f, 0.02f));
        panel.localRotation = Quaternion.Euler(0f, 0f, 0f);
        Boxes(panel, "Box", steel, (Vector3.zero, new Vector3(0.22f, 0.36f, 0.08f)));
        Boxes(panel, "Face", Plain(new Color(0.1f, 0.11f, 0.12f), 0.3f), (new Vector3(0f, 0.04f, 0.041f), new Vector3(0.2f, 0.25f, 0.006f)));
        Gauge(panel, HeatMark, -0.05f, PressGame.HeatLow, PressGame.HeatHigh, new Color(0.95f, 0.5f, 0.2f));
        Gauge(panel, PressureMark, 0.05f, PressGame.PressureLow, PressGame.PressureHigh, new Color(0.45f, 0.75f, 1f));
        var at = panel.localPosition + new Vector3(0f, -0.125f, 0.055f);
        var chemistry = Prefab("chemistrystation");
        var knob = Copy(chemistry, "Metal Table Rack/Bunsen Burner/bunsen burner/Handle", Pivot(root, PressDial, at), Vector3.zero);
        knob.localPosition = Vector3.zero;
        knob.localScale *= 1.25f;
    }

    private static void Gauge(Transform panel, string mark, float x, float low, float high, Color color)
    {
        const float Front = 0.046f;
        float Y(float value) => GaugeBottom + value * GaugeHeight;
        Boxes(panel, "Slot", Glow(new Color(0.03f, 0.03f, 0.035f)), (new Vector3(x, Y(0.5f), Front), new Vector3(0.05f, GaugeHeight + 0.01f, 0.004f)));
        Boxes(panel, "Green", Glow(new Color(0.16f, 0.6f, 0.25f)), (new Vector3(x, Y((low + high) / 2f), Front + 0.001f), new Vector3(0.046f, (high - low) * GaugeHeight, 0.004f)));
        Boxes(Pivot(panel, mark, new Vector3(x, Y(0f), Front + 0.004f)), "Bar", Glow(color), (Vector3.zero, new Vector3(0.062f, 0.008f, 0.004f)));
    }

    private static GameObject Root(string name)
    {
        var root = new GameObject(name);
        Object.DontDestroyOnLoad(root);
        root.SetActive(false);
        return root;
    }

    private static Transform Pivot(Transform parent, string name, Vector3 at)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(parent, false);
        pivot.localPosition = at;
        return pivot;
    }

    private static Transform Prefab(string item) =>
        Il2CppScheduleOne.Registry.GetItem(item)?.TryCast<BuildableItemDefinition>()?.BuiltItem?.transform ?? throw new InvalidOperationException($"the game has no {item}");

    /// <summary>One visible piece of a game object, in the same place as in its prefab.</summary>
    /// <param name="origin">Where the parent is, in the prefab's space.</param>
    /// <param name="moved">How much to take away, for parts that the prefab does not show at rest.</param>
    private static Transform Copy(Transform prefab, string path, Transform parent, Vector3 origin, Vector3 moved = default)
    {
        var source = prefab.Find(path) ?? throw new InvalidOperationException($"{prefab.name} has no {path}");
        var copy = new GameObject(source.name).transform;
        copy.SetParent(parent, false);
        copy.localPosition = prefab.InverseTransformPoint(source.position) - origin - moved;
        copy.localRotation = Quaternion.Inverse(prefab.rotation) * source.rotation;
        copy.localScale = source.lossyScale;
        copy.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
        return copy;
    }

    private static Material Plain(Color color, float smoothness)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        return material;
    }

    /// <summary>For the gauges: readable in the dark too.</summary>
    private static Material Glow(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor("_BaseColor", color);
        return material;
    }

    private static void Loft(Transform parent, string name, Material material, params Ring[] rings)
    {
        var part = Pivot(parent, name, Vector3.zero);
        // Lofts run along z: turned upright.
        part.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        part.gameObject.AddComponent<MeshFilter>().sharedMesh = LoftMesh.Build(rings);
        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    /// <summary>Many boxes in one mesh.</summary>
    private static void Boxes(Transform parent, string name, Material material, params (Vector3 center, Vector3 size)[] boxes)
    {
        var corners = new List<Vector3>();
        foreach (var (center, size) in boxes)
            for (var axis = 0; axis < 3; axis++)
                foreach (var sign in new[] { -1f, 1f })
                {
                    Vector3 n = default, u = default, v = default;
                    n[axis] = sign;
                    u[(axis + 1) % 3] = 1f;
                    v[(axis + 2) % 3] = sign;
                    Vector3 At(float a, float b) => center + Vector3.Scale(n + u * a + v * b, size * 0.5f);
                    corners.AddRange(new[] { At(-1f, -1f), At(1f, -1f), At(1f, 1f), At(-1f, -1f), At(1f, 1f), At(-1f, 1f) });
                }
        var mesh = new Mesh { name = name };
        mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        mesh.triangles = new Il2CppStructArray<int>(Enumerable.Range(0, corners.Count).ToArray());
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var part = Pivot(parent, name, Vector3.zero).gameObject;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
    }
}
