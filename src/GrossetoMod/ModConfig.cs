using GrossetoMod.Core.Modules;
using MelonLoader;
using UnityEngine.InputSystem;

namespace GrossetoMod;

/// <summary>Settings in UserData/GrossetoMod.cfg.</summary>
internal sealed class ModConfig
{
    private readonly Dictionary<ModuleId, MelonPreferences_Entry<bool>> _modules = new();
    private readonly MelonPreferences_Entry<string> _language;
    private readonly MelonPreferences_Entry<bool> _debugMode;
    private readonly MelonPreferences_Entry<Key> _navMeshKey;

    public ModConfig()
    {
        var category = MelonPreferences.CreateCategory("GrossetoMod");
        category.SetFilePath("UserData/GrossetoMod.cfg");
        _language = category.CreateEntry("Language", "it", description: "it / en");
        foreach (var id in Enum.GetValues<ModuleId>())
            if (id != ModuleId.None) _modules[id] = category.CreateEntry("Enable" + id, true);
        _debugMode = category.CreateEntry("DebugMode", false, description: "Test commands. Use them on a copy of your save.");
        _navMeshKey = category.CreateEntry("DebugNavMeshKey", Key.F9);
        category.SaveToFile(false);
    }

    public string Language => _language.Value;
    public bool DebugMode => _debugMode.Value;
    public Key NavMeshKey => _navMeshKey.Value;

    public ModuleId EnabledModules
    {
        get
        {
            var mask = ModuleId.None;
            foreach (var (id, entry) in _modules)
                if (entry.Value) mask |= id;
            return mask;
        }
    }
}
