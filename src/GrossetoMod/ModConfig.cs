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
    private readonly MelonPreferences_Entry<Key> _laptopKey;
    private readonly MelonPreferences_Entry<Key> _giveKey;
    private readonly MelonPreferences_Entry<Key> _saveKey;
    private readonly MelonPreferences_Entry<Key> _clientKey;
    private readonly MelonPreferences_Entry<Key> _nextClientKey;
    private readonly MelonPreferences_Entry<Key> _trapKey;
    private readonly MelonPreferences_Entry<Key> _raidKey;
    private readonly MelonPreferences_Entry<Key> _stockKey;
    private readonly MelonPreferences_Entry<Key> _petKey;
    private readonly MelonPreferences_Entry<Key> _hungerKey;
    private readonly MelonPreferences_Entry<Key> _noonKey;
    private readonly MelonPreferences_Entry<Key> _homeKey;
    private readonly MelonPreferences_Entry<Key> _townKey;
    private readonly MelonPreferences_Entry<Key> _nightKey;
    private readonly MelonPreferences_Entry<Key> _tourKey;
    private readonly MelonPreferences_Entry<Key> _measureKey;
    private readonly MelonPreferences_Entry<bool> _petsCanDie;
    private readonly MelonPreferences_Entry<float> _flatPrice;
    private readonly MelonPreferences_Entry<float> _bowlPrice;
    private readonly MelonPreferences_Entry<float> _catFoodPrice;
    private readonly MelonPreferences_Entry<int> _stingPercent;
    private readonly MelonPreferences_Entry<float> _laptopPrice;
    private readonly MelonPreferences_Entry<int> _clientsMaxActive;
    private readonly MelonPreferences_Entry<int> _clientsMessagesPerDay;

    public ModConfig()
    {
        var category = MelonPreferences.CreateCategory("GrossetoMod");
        category.SetFilePath("UserData/GrossetoMod.cfg");
        _language = category.CreateEntry("Language", "it", description: "it / en");
        foreach (var id in Enum.GetValues<ModuleId>())
            if (id != ModuleId.None) _modules[id] = category.CreateEntry("Enable" + id, true);
        _debugMode = category.CreateEntry("DebugMode", false, description: "Test commands. Use them on a copy of your save.");
        _navMeshKey = category.CreateEntry("DebugNavMeshKey", Key.F9);
        _laptopKey = category.CreateEntry("DebugLaptopKey", Key.F10, description: "Opens the laptop anywhere");
        _giveKey = category.CreateEntry("DebugGiveKey", Key.F11, description: "Gives a laptop, $1000 and $20000 in the bank");
        _saveKey = category.CreateEntry("DebugSaveKey", Key.F6, description: "Saves the game at once");
        _clientKey = category.CreateEntry("DebugClientKey", Key.F7, description: "The chosen client writes; once accepted, comes at once; while waiting, gives you the goods");
        _nextClientKey = category.CreateEntry("DebugNextClientKey", Key.F5, description: "Chooses the next client for the key above");
        _clientsMaxActive = category.CreateEntry("ClientsMaxActive", 2);
        _clientsMessagesPerDay = category.CreateEntry("ClientsMessagesPerDay", 4);
        _trapKey = category.CreateEntry("DebugTrapKey", Key.F4, description: "A police message; once accepted, the raid starts");
        _raidKey = category.CreateEntry("DebugRaidKey", Key.F3, description: "A raid on the nearest property");
        _stockKey = category.CreateEntry("DebugStockKey", Key.F2, description: "10 doses and $500 in a container of the nearest property");
        _stingPercent = category.CreateEntry("StingPercent", 10, description: "Police messages out of 100. As many again come from real clients with an unknown number");
        _petKey = category.CreateEntry("DebugPetKey", Key.PageDown, description: "Gives cat food and a bowl, and takes you to a cat");
        _hungerKey = category.CreateEntry("DebugHungerKey", Key.PageUp, description: "Six hours of hunger at once");
        _noonKey = category.CreateEntry("DebugNoonKey", Key.End, description: "Sets the clock to noon");
        _homeKey = category.CreateEntry("DebugHomeKey", Key.Home, description: "Takes you inside the first property");
        _townKey = category.CreateEntry("DebugTownKey", Key.Delete, description: "Takes you to Grosseto and back");
        _measureKey = category.CreateEntry("DebugMeasureKey", Key.F1, description: "Measures the frame rate with and without the town");
        _tourKey = category.CreateEntry("DebugTourKey", Key.Insert, description: "Goes to the next known place of the town");
        _nightKey = category.CreateEntry("DebugNightKey", Key.Backspace, description: "Sets the clock to ten in the evening");
        _petsCanDie = category.CreateEntry("PetsCanDie", true, description: "A runaway cat that nobody finds dies. If false, another family adopts it");
        _flatPrice = category.CreateEntry("FlatPrice", 15000f, description: "The flat in Grosseto. In co-op the host's price counts");
        _bowlPrice = category.CreateEntry("CatBowlPrice", 20f);
        _catFoodPrice = category.CreateEntry("CatFoodPrice", 8f);
        _laptopPrice = category.CreateEntry("LaptopPrice", 400f);
        category.SaveToFile(false);
    }

    public string Language => _language.Value;
    public bool DebugMode => _debugMode.Value;
    public Key NavMeshKey => _navMeshKey.Value;
    public Key LaptopKey => _laptopKey.Value;
    public Key GiveKey => _giveKey.Value;
    public Key SaveKey => _saveKey.Value;
    public Key ClientKey => _clientKey.Value;
    public Key NextClientKey => _nextClientKey.Value;
    public int ClientsMaxActive => _clientsMaxActive.Value;
    public int ClientsMessagesPerDay => _clientsMessagesPerDay.Value;
    public Key TrapKey => _trapKey.Value;
    public Key RaidKey => _raidKey.Value;
    public Key StockKey => _stockKey.Value;
    public int StingPercent => _stingPercent.Value;
    public Key PetKey => _petKey.Value;
    public Key HungerKey => _hungerKey.Value;
    public Key NoonKey => _noonKey.Value;
    public Key HomeKey => _homeKey.Value;
    public Key TownKey => _townKey.Value;
    public Key MeasureKey => _measureKey.Value;
    public Key NightKey => _nightKey.Value;
    public Key TourKey => _tourKey.Value;
    public bool PetsCanDie => _petsCanDie.Value;
    public float FlatPrice => Math.Max(1f, _flatPrice.Value);
    public float BowlPrice => _bowlPrice.Value;
    public float CatFoodPrice => _catFoodPrice.Value;
    public float LaptopPrice => Math.Max(1f, _laptopPrice.Value);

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
