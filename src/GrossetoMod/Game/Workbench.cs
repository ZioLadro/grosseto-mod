using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.PlayerTasks;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Input;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The game's own surroundings of a station task: camera, instruction at the top, prompts, cursor, sounds.</summary>
internal sealed class Workbench
{
    private const float CameraSeconds = 0.25f, CameraWidth = 62f;
    private const string GameTaskPrompts = "GenericTask", OurPrompts = "GrossetoTask";

    private InputPromptsData? _prompts;
    private bool _camera, _prompting;

    public void MoveCamera(Transform model, Vector3 from, Vector3 to)
    {
        _camera = true;
        var camera = PlayerSingleton<PlayerCamera>.Instance;
        var position = model.TransformPoint(from);
        camera.OverrideTransform(position, Quaternion.LookRotation(model.TransformPoint(to) - position), CameraSeconds, false);
        camera.OverrideFOV(CameraWidth, CameraSeconds);
        Singleton<HUD>.Instance.SetCrosshairVisible(false);
    }

    public void ReturnCamera()
    {
        if (!_camera) return;
        _camera = false;
        if (PlayerSingleton<PlayerCamera>.InstanceExists)
        {
            // The camera itself gives the view back when it has arrived: until then the game refuses it.
            PlayerSingleton<PlayerCamera>.Instance.StopTransformOverride(CameraSeconds, true, true);
            PlayerSingleton<PlayerCamera>.Instance.StopFOVOverride(CameraSeconds);
        }
        if (Singleton<HUD>.InstanceExists) Singleton<HUD>.Instance.SetCrosshairVisible(true);
    }

    /// <summary>The hotbar goes away during a task, as in the game.</summary>
    public void BeginTask(string instruction)
    {
        PlayerSingleton<PlayerInventory>.Instance.SetInventoryEnabled(false);
        Instruct(instruction);
        var manager = Singleton<InputPromptsManager>.Instance;
        if (_prompts == null)
        {
            var game = manager.GetInputPromptData(GameTaskPrompts);
            if (game == null) return;
            // The game's prompts for a task, without the one for grabbing many things together.
            _prompts = Object.Instantiate(game);
            _prompts.hideFlags = HideFlags.HideAndDontSave;
            _prompts.Id = OurPrompts;
            var kept = new Il2CppSystem.Collections.Generic.List<InputPromptsDescriptorData>();
            for (var i = 0; i < game.Descriptors.Count; i++)
                if (i != 1 || game.Descriptors.Count != 3) kept.Add(game.Descriptors[i]);
            _prompts.Descriptors = kept;
        }
        manager.LoadModule(_prompts, EInputPromptPosition.BottomLeftInGame, "");
        _prompting = true;
    }

    public static void Instruct(string text) => Singleton<HUD>.Instance.ShowTopScreenText(text);

    public void EndTask()
    {
        if (Singleton<HUD>.InstanceExists) Singleton<HUD>.Instance.HideTopScreenText();
        if (_prompting && Singleton<InputPromptsManager>.InstanceExists) Singleton<InputPromptsManager>.Instance.UnloadModule(OurPrompts);
        _prompting = false;
        Cursor(CursorManager.ECursorType.Default);
        if (PlayerSingleton<PlayerInventory>.InstanceExists) PlayerSingleton<PlayerInventory>.Instance.SetInventoryEnabled(true);
    }

    public static void Cursor(CursorManager.ECursorType type)
    {
        if (Singleton<CursorManager>.InstanceExists) Singleton<CursorManager>.Instance.SetCursorAppearance(type);
    }

    public static void PlayDone() => Singleton<TaskManager>.Instance.PlayTaskCompleteSound();

    public static Ray MouseRay => PlayerSingleton<PlayerCamera>.Instance.Camera.ScreenPointToRay(GameInput.GetPointerPosition());
    /// <summary>As the game reads it: with a gamepad connected there is a second, virtual mouse.</summary>
    public static bool MouseHeld => GameInput.GetButton(GameInput.ButtonCode.PrimaryClick);
}

/// <summary>Parts that the mouse can take hold of, one at a time.</summary>
internal sealed class Grips
{
    private readonly List<(string name, BoxCollider box)> _grips = new();

    /// <summary>A button already down when the task begins takes nothing.</summary>
    private bool _wasDown = true;

    public string? Held { get; private set; }

    public void Add(string name, Transform part, Vector3 center, Vector3 size)
    {
        var box = part.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = center;
        box.size = size;
        _grips.Add((name, box));
    }

    /// <returns>True in the frame in which something is taken.</returns>
    public bool Update()
    {
        var isDown = Workbench.MouseHeld;
        var pressed = isDown && !_wasDown;
        _wasDown = isDown;
        if (Held != null)
        {
            if (!isDown) Held = null;
            else return false;
        }
        var ray = Workbench.MouseRay;
        string? over = null;
        var nearest = 5f;
        foreach (var (name, box) in _grips)
            if (box.gameObject.activeInHierarchy && box.enabled && box.Raycast(ray, out var hit, nearest))
            {
                nearest = hit.distance;
                over = name;
            }
        if (over != null && pressed) Held = over;
        Workbench.Cursor(Held != null ? CursorManager.ECursorType.Grab : over != null ? CursorManager.ECursorType.OpenHand : CursorManager.ECursorType.Default);
        return Held != null;
    }

    public void Disable(string name)
    {
        foreach (var (n, box) in _grips)
            if (n == name) box.enabled = false;
        if (Held == name) Held = null;
    }

    public void Clear()
    {
        foreach (var (_, box) in _grips)
            if (box != null) Object.Destroy(box);
        _grips.Clear();
        Held = null;
    }
}
