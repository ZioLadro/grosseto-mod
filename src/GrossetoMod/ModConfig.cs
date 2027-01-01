using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Pets;
using MelonLoader;
using UnityEngine.InputSystem;

namespace GrossetoMod;

/// <summary>Settings in UserData/GrossetoMod.cfg.</summary>
internal sealed class ModConfig
{
    private readonly Dictionary<ModuleId, MelonPreferences_Entry<bool>> _modules = new();
    private readonly MelonPreferences_Entry<string> _language;
    private readonly MelonPreferences_Entry<int> _litterMost, _gullFlocks;
    private readonly MelonPreferences_Entry<bool> _flatGift, _drugHighs;
    private readonly MelonPreferences_Entry<float> _mdmaSpeed, _heroinSpeed;
    private readonly MelonPreferences_Entry<int> _renovationPercent, _surgeryPercent, _attentionPercent;
    private readonly MelonPreferences_Entry<string> _laptopWallpaper;
    private readonly MelonPreferences_Entry<bool> _debugMode;
    private readonly MelonPreferences_Entry<Key> _navMeshKey;
    private readonly MelonPreferences_Entry<Key> _laptopKey;
    private readonly MelonPreferences_Entry<Key> _giveKey;
    private readonly MelonPreferences_Entry<Key> _saveKey;
    private readonly MelonPreferences_Entry<Key> _clientKey;
    private readonly MelonPreferences_Entry<Key> _nextClientKey;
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
    private readonly MelonPreferences_Entry<Key> _hashKey;
    private readonly MelonPreferences_Entry<Key> _bagKey;
    private readonly MelonPreferences_Entry<float> _fannyPackPrice, _backpackPrice, _duffelPrice, _vacuumPrice, _vacuumReach, _smgPrice, _smgMagazinePrice, _smgDamage;
    private readonly MelonPreferences_Entry<int> _bulletHoles;
    private readonly MelonPreferences_Entry<float> _hydrantSeconds;
    private readonly MelonPreferences_Entry<int> _vacuumCapacity, _smgPerMinute;
    private readonly MelonPreferences_Entry<int> _pillCookMinutes, _heroinCookMinutes;
    private readonly MelonPreferences_Entry<int> _hashTutorialXp, _pillsTutorialXp, _heroinTutorialXp;
    private readonly MelonPreferences_Entry<float> _heroinBasePrice, _poppySeedPrice, _heroinPrice, _heroinAddiction;
    private readonly MelonPreferences_Entry<float> _pillBasePrice, _pillPressPrice, _pillPrice, _pillShare, _pillBonus;
    private readonly MelonPreferences_Entry<float> _hashPrice, _hashShare, _hashBonus, _sievePrice, _pressPrice, _autoPressPrice;
    private readonly MelonPreferences_Entry<int> _pressSeconds, _sieveSwings, _autoPressMinutes, _autoPressQueue;
    private readonly MelonPreferences_Entry<Key> _minimapKey;
    private readonly MelonPreferences_Entry<int> _minimapZoom, _minimapSize;
    private readonly MelonPreferences_Entry<bool> _minimapTurns, _minimapPeople;
    private readonly MelonPreferences_Entry<Key> _marketKey, _policeKey;
    private readonly MelonPreferences_Entry<int> _townOfficers, _curfewGuards, _curfewOfficers, _gangPatrols, _townCars, _raidLongestSeconds, _supplierLeast, _supplierMost, _herbalistLeast, _herbalistMost;
    private readonly MelonPreferences_Entry<int> _marketSurcharge, _marketNights, _marketShutMinutes, _marketPatrolMeters;
    private readonly MelonPreferences_Entry<float> _marketTip, _marketScrapPrice;
    private readonly MelonPreferences_Entry<int> _dealerUnits, _dealerFee, _dealerCut, _dealerLate;
    private readonly MelonPreferences_Entry<float> _dealerRelation;
    private readonly MelonPreferences_Entry<int> _exportRank, _exportLeast, _exportMost, _exportSeized, _exportRest;
    private readonly MelonPreferences_Entry<int> _driverRank, _driverPay, _driverNear, _driverFar;
    private readonly MelonPreferences_Entry<Key> _dealerKey, _gangKey;
    private readonly MelonPreferences_Entry<int> _gangUnits, _tributeLeast, _tributeMost, _tributeDays, _ambushLeast, _ambushMost, _manUnits, _manCash, _gangDealerUnits, _gangDealerCash;
    private readonly MelonPreferences_Entry<int> _catsSales, _bossHealth, _bossPrize, _bossXp;
    private readonly MelonPreferences_Entry<int> _writingLeast, _writingMost, _muralLeast, _muralMost, _muralPayLeast, _muralPayMost;
    private readonly MelonPreferences_Entry<int> _sphinxHours, _siameseHours, _runAwayHours;
    private readonly MelonPreferences_Entry<int> _daysBetweenRaids, _raidCashPercent, _raidGoodsPercent, _raidWarningSeconds;
    private readonly MelonPreferences_Entry<float> _flatPrice, _workshopPrice, _garagePrice, _warehousePrice, _laundryPrice, _barPrice, _carWashPrice, _laundryCapacity, _barCapacity, _carWashCapacity;
    private readonly MelonPreferences_Entry<float> _bowlPrice;
    private readonly MelonPreferences_Entry<float> _batteryHours, _batteryChargeHours, _powerbankRefillHours, _powerbankPrice;
    private readonly MelonPreferences_Entry<float> _catFoodPrice;
    private readonly MelonPreferences_Entry<float> _laptopPrice;
    private readonly MelonPreferences_Entry<int> _clientsMaxActive;
    private readonly MelonPreferences_Entry<int> _clientsMessagesPerDay;
    private readonly MelonPreferences_Entry<int> _clientsVisitsPerDay;
    private readonly MelonPreferences_Entry<int> _checkpointOfficers, _policeRadioSeconds, _strangersPercent, _undercoverPercent;
    private readonly MelonPreferences_Entry<float> _visitsOpenAt, _visitsSuspendBelow;
    private readonly MelonPreferences_Entry<Key> _unlockKey, _friendlierKey, _colderKey, _appointmentKey;

    public ModConfig()
    {
        var category = MelonPreferences.CreateCategory("GrossetoMod");
        category.SetFilePath("UserData/GrossetoMod.cfg");
        _language = category.CreateEntry("Language", "it", description: "it / en");
        foreach (var id in Enum.GetValues<ModuleId>())
            if (id != ModuleId.None) _modules[id] = category.CreateEntry("Enable" + id, true);
        _laptopWallpaper = category.CreateEntry("LaptopWallpaper", UI.Wallpapers.Default, description: "Background of the laptop's desktop. Chosen on the laptop itself");
        _minimapKey = category.CreateEntry("MinimapKey", Key.N, description: "In Grosseto: the small map from close, wider, whole, off");
        _minimapZoom = category.CreateEntry("MinimapZoom", 1, description: "1 close, 2 wider, 3 widest, 0 no map. The key above changes it");
        _minimapSize = category.CreateEntry("MinimapSize", 280, description: "Side of the small map, from 160 to 480. The screen is 1080 high");
        _minimapTurns = category.CreateEntry("MinimapTurns", true, description: "The small map turns with you. If false, north is always up");
        _minimapPeople = category.CreateEntry("MinimapPeople", true, description: "The small map shows clients, and officers and thugs near you");
        _bagKey = category.CreateEntry("BagKey", Key.B, description: "Opens the bag you are wearing, and closes it");
        _fannyPackPrice = category.CreateEntry("FannyPackPrice", 75f, description: "2 slots");
        _backpackPrice = category.CreateEntry("BackpackPrice", 300f, description: "4 slots");
        _duffelPrice = category.CreateEntry("DuffelBagPrice", 750f, description: "6 slots");
        _batteryHours = category.CreateEntry("BatteryHours", 8f, description: "Game hours that a full phone lasts, from 1 to 48");
        _batteryChargeHours = category.CreateEntry("BatteryChargeHours", 2f, description: "Game hours to charge it in a property of yours, from 0.25 to 24");
        _powerbankRefillHours = category.CreateEntry("PowerbankRefillHours", 2f, description: "Game hours for a powerbank in your pockets to fill up again there, from 0.25 to 24");
        _powerbankPrice = category.CreateEntry("PowerbankPrice", 200f);
        _vacuumPrice = category.CreateEntry("VacuumPrice", 400f);
        _vacuumCapacity = category.CreateEntry("VacuumCapacity", 60, description: "Pieces of litter that the vacuum cleaner holds. The game's trash grabber holds 20");
        _smgPrice = category.CreateEntry("SmgPrice", 6000f, description: "Submachine gun, before what the black market adds");
        _smgMagazinePrice = category.CreateEntry("SmgMagazinePrice", 40f, description: "25 rounds");
        _smgPerMinute = category.CreateEntry("SmgRoundsPerMinute", 660, description: "From 200 to 900");
        _smgDamage = category.CreateEntry("SmgDamage", 22f, description: "Of one round. The game's pistol does 60, and people have 100");
        _vacuumReach = category.CreateEntry("VacuumReach", 3f, description: "Metres, from 1 to 6");
        _bulletHoles = category.CreateEntry("BulletHoles", 80, description: "The most that stay on the walls of Grosseto, from 0 to 300. The oldest go first");
        _hydrantSeconds = category.CreateEntry("HydrantSeconds", 90f, description: "How long a broken hydrant sprays, from 5 to 600");
        _hashTutorialXp = category.CreateEntry("HashTutorialXp", 100, description: "XP for completing the mission. The game gives 150 for the meth and 300 for the mushrooms");
        _pillsTutorialXp = category.CreateEntry("PillsTutorialXp", 150);
        _heroinTutorialXp = category.CreateEntry("HeroinTutorialXp", 300);
        _debugMode = category.CreateEntry("DebugMode", false, description: "Test commands. Use them on a copy of your save.");
        _navMeshKey = category.CreateEntry("DebugNavMeshKey", Key.F9);
        _laptopKey = category.CreateEntry("DebugLaptopKey", Key.F10, description: "Opens the laptop anywhere");
        _giveKey = category.CreateEntry("DebugGiveKey", Key.F11, description: "Gives a laptop, $1000 and $20000 in the bank");
        _saveKey = category.CreateEntry("DebugSaveKey", Key.F6, description: "Saves the game at once");
        _clientKey = category.CreateEntry("DebugClientKey", Key.F7, description: "The chosen client writes; once accepted, comes at once; while waiting, gives you the goods");
        _nextClientKey = category.CreateEntry("DebugNextClientKey", Key.F5, description: "Chooses the next client for the key above");
        _clientsMaxActive = category.CreateEntry("ClientsOpenRequests", 3, description: "Requests waiting for an answer or a meeting, visits and appointments together");
        _clientsMessagesPerDay = category.CreateEntry("ClientsDailyRequests", 8, description: "Visits and appointments together");
        _clientsVisitsPerDay = category.CreateEntry("ClientsDailyVisits", 2, description: "Visits to the player's properties");
        _visitsOpenAt = category.CreateEntry("ClientsVisitRelation", 3f, description: "From 0 to 5: from here on a client also comes to the player's door");
        _visitsSuspendBelow = category.CreateEntry("ClientsVisitSuspendRelation", 2.5f, description: "Below this the visits stop, until the relation is good again");
        _unlockKey = category.CreateEntry("DebugUnlockKey", Key.NumpadMultiply, description: "The chosen client becomes a customer");
        _friendlierKey = category.CreateEntry("DebugFriendlierKey", Key.NumpadPlus, description: "Relation with the chosen client, half a point up");
        _colderKey = category.CreateEntry("DebugColderKey", Key.NumpadMinus, description: "Relation with the chosen client, half a point down");
        _appointmentKey = category.CreateEntry("DebugAppointmentKey", Key.NumpadDivide, description: "The chosen client asks for an appointment in town");
        _raidKey = category.CreateEntry("DebugRaidKey", Key.F3, description: "A raid on the nearest property");
        _stockKey = category.CreateEntry("DebugStockKey", Key.F2, description: "10 doses and $500 in a container of the nearest property");
        _daysBetweenRaids = category.CreateEntry("DaysBetweenRaids", 4);
        _raidCashPercent = category.CreateEntry("RaidCashPercent", 50, description: "Taken from the containers of the raided property");
        _raidGoodsPercent = category.CreateEntry("RaidGoodsPercent", 70, description: "Taken from the containers of the raided property");
        _raidWarningSeconds = category.CreateEntry("RaidWarningSeconds", 30, description: "Real seconds from the sirens to the seizure");
        _petKey = category.CreateEntry("DebugPetKey", Key.PageDown, description: "Gives cat food and a bowl, and takes you to a cat");
        _hungerKey = category.CreateEntry("DebugHungerKey", Key.PageUp, description: "Six hours of hunger at once");
        _noonKey = category.CreateEntry("DebugNoonKey", Key.End, description: "Sets the clock to noon");
        _homeKey = category.CreateEntry("DebugHomeKey", Key.Home, description: "Takes you inside the first property");
        _townKey = category.CreateEntry("DebugTownKey", Key.Delete, description: "Takes you to Grosseto and back");
        _measureKey = category.CreateEntry("DebugMeasureKey", Key.F1, description: "Measures the frame rate with and without the town");
        _tourKey = category.CreateEntry("DebugTourKey", Key.Insert, description: "Goes to the next known place of the town");
        _nightKey = category.CreateEntry("DebugNightKey", Key.Backspace, description: "Sets the clock to ten in the evening");
        _catsSales = category.CreateEntry("CatsSalesPercent", 15, description: "With a cat at home every sale is worth this much more, out of 100. In co-op the host's number counts");
        _sphinxHours = category.CreateEntry("SphinxHungerHours", 24, description: "Game hours from full to empty");
        _siameseHours = category.CreateEntry("SiameseHungerHours", 36, description: "Game hours from full to empty");
        _runAwayHours = category.CreateEntry("CatRunAwayHours", 24, description: "Game hours without any food before a cat runs away");
        _flatGift = category.CreateEntry("FlatGift", true, description: "The flat in Grosseto belongs to the players from their first arrival in town. If false, it is for sale. In co-op the host decides");
        _litterMost = category.CreateEntry("LitterMost", 400, description: "Pieces of rubbish on the streets of Grosseto at the most: a fifth of them comes back every night. 0 for none. In co-op the host decides");
        _gullFlocks = category.CreateEntry("GullFlocks", 3, description: "Flocks of seagulls over Grosseto, 0 to 4");
        _flatPrice = category.CreateEntry("FlatPrice", 15000f, description: "The flat in Grosseto. In co-op the host's price counts");
        _workshopPrice = category.CreateEntry("WorkshopPrice", 25000f, description: "The workshop in Strada Corsini");
        _garagePrice = category.CreateEntry("GaragePrice", 45000f, description: "The garage in Via Colombo, with a loading dock");
        _warehousePrice = category.CreateEntry("WarehousePrice", 80000f, description: "The warehouse in Via Mazzini, with two loading docks");
        _laundryPrice = category.CreateEntry("LaundryPrice", 8000f, description: "The laundry in Strada Vinzaglio");
        _laundryCapacity = category.CreateEntry("LaundryCapacity", 4000f, description: "How much cash it launders at a time, in a day. In co-op the host's number counts");
        _barPrice = category.CreateEntry("BarPrice", 15000f, description: "The bar in Via Mazzini");
        _barCapacity = category.CreateEntry("BarCapacity", 6500f);
        _carWashPrice = category.CreateEntry("CarWashPrice", 30000f, description: "The car wash in Strada Colombo");
        _carWashCapacity = category.CreateEntry("CarWashCapacity", 9500f);
        _renovationPercent = category.CreateEntry("RenovationPercent", 100, description: "Price of new walls, floors and lamps: 100 is $200 to $2000 a room. In co-op the host's number counts");
        _attentionPercent = category.CreateEntry("AttentionPercent", 100, description: "How fast the places in Grosseto draw the attention of the police: 100 is normal, 0 is never. In co-op the host's number counts");
        _surgeryPercent = category.CreateEntry("SurgeryPercent", 100, description: "Price of the surgeon: 100 is $500 to $2500 an operation");
        _bowlPrice = category.CreateEntry("CatBowlPrice", 20f);
        _catFoodPrice = category.CreateEntry("CatFoodPrice", 8f);
        _laptopPrice = category.CreateEntry("LaptopPrice", 400f);
        _hashKey = category.CreateEntry("DebugHashKey", Key.F8, description: "Gives weed scraps and hash, a better quality at each press. From the weed in hand, or OG Kush");
        _hashShare = category.CreateEntry("ClientsHashShare", 0.7f, description: "How many orders of the clients of Grosseto are for hash, 0 to 1, when you sell both hash and something else");
        _hashBonus = category.CreateEntry("ClientsHashBonus", 0.15f, description: "How much more than its value the clients of Grosseto pay for hash: 0.15 is 15% more");
        _hashPrice = category.CreateEntry("HashPriceMultiplier", 2f, description: "Value of a piece of hash compared with its weed. Kinds already made keep their price");
        _pillBasePrice = category.CreateEntry("PillBasePrice", 45f, description: "One dose of the base for pills, before the surcharge of the black market. Five make ten pills. The low and the high grade follow it");
        _pillCookMinutes = category.CreateEntry("PillCookMinutes", 480, description: "Game minutes for ten pills at the chemistry station, for a chemist too. In co-op the same number for everybody");
        _heroinBasePrice = category.CreateEntry("HeroinBasePrice", 400f, description: "Value of one dose of the old base for heroin, no longer on sale: it counts only for those who still have some");
        _poppySeedPrice = category.CreateEntry("PoppySeedPrice", 180f, description: "One poppy seed from Speziala. A plant gives twelve pods, twenty pods make ten pieces");
        _heroinPrice = category.CreateEntry("HeroinValue", 160f, description: "Value of a piece of heroin before its effects are counted. In co-op the same number for everybody");
        _heroinAddiction = category.CreateEntry("HeroinAddictiveness", 0.9f, description: "0 to 1. Of the game's own, meth has the most: 0.6");
        _heroinCookMinutes = category.CreateEntry("HeroinCookMinutes", 600, description: "Game minutes at the chemistry station. In co-op the same number for everybody");
        _pillPressPrice = category.CreateEntry("PillPressPrice", 1200f);
        _drugHighs = category.CreateEntry("DrugHighs", true, description: "Hash, MDMA and heroin change how one sees and moves, as the drugs of the game do");
        _mdmaSpeed = category.CreateEntry("MdmaWalkSpeed", 1.1f, description: "How fast the player walks on MDMA, 1 is as usual. 0.4 to 1.6");
        _heroinSpeed = category.CreateEntry("HeroinWalkSpeed", 0.85f, description: "The same on heroin");
        _pillPrice = category.CreateEntry("PillValue", 60f, description: "Value of a pill before its effects are counted. Kinds already made keep their price");
        _pillShare = category.CreateEntry("ClientsPillShare", 0.5f, description: "How many orders of the clients who take pills are for pills, 0 to 1, when you also sell something else");
        _pillBonus = category.CreateEntry("ClientsPillBonus", 0.1f, description: "How much more those clients pay for their favorite color, and again for their favorite stamp: 0.1 is 10% more");
        _sievePrice = category.CreateEntry("SievePrice", 150f);
        _pressPrice = category.CreateEntry("ManualPressPrice", 800f);
        _pressSeconds = category.CreateEntry("ManualPressSeconds", 12, description: "How long heat and pressure must be held in the green");
        _sieveSwings = category.CreateEntry("SieveSwings", 10, description: "Swings of the sieve for one use");
        _autoPressPrice = category.CreateEntry("AutoPressPrice", 3000f);
        _autoPressMinutes = category.CreateEntry("AutoPressMinutes", 60, description: "Game minutes for one cycle of the automatic press. In co-op the host's value counts");
        _autoPressQueue = category.CreateEntry("AutoPressQueue", 8, description: "Cycles that the automatic press can hold");
        _marketKey = category.CreateEntry("DebugMarketKey", Key.Numpad0, description: "The black market opens at once for six hours, and you are there");
        _marketSurcharge = category.CreateEntry("MarketSurchargePercent", 25, description: "How much more than in Hyland Point everything costs at the black market. In co-op keep the host's value");
        _marketNights = category.CreateEntry("MarketNights", 3, description: "Nights before the black market changes its goods");
        _marketShutMinutes = category.CreateEntry("MarketShutMinutes", 60, description: "Game minutes that a patrol keeps the black market shut");
        _marketPatrolMeters = category.CreateEntry("MarketPatrolMeters", 25, description: "How near a patrol must come");
        _marketTip = category.CreateEntry("MarketTipRelation", 2f, description: "From 0 to 5: from here on Blackmouth tells you about the black market");
        _policeKey = category.CreateEntry("DebugPoliceKey", Key.NumpadPeriod, description: "Writes what the officers of Grosseto are doing and takes you to their station");
        _townCars = category.CreateEntry("TownCars", 2, description: "Police cars around the walls of Grosseto, from 0 to 2. The first also goes to the raids. In co-op the host decides");
        _raidLongestSeconds = category.CreateEntry("RaidLongestSeconds", 120, description: "In Grosseto the police really have to get there: real seconds after which the seizure starts anyway");
        _curfewGuards = category.CreateEntry("CurfewGuards", 2, description: "Officers who guard the gates of Grosseto under curfew, from 0 to 2: one gate stays free, another every night. In co-op the host decides");
        _checkpointOfficers = category.CreateEntry("CheckpointOfficers", 2, description: "Officers at the checkpoint of Grosseto, from 8 to 20 at one gate, another every day. From 0 to 2: 0 is no checkpoint. In co-op keep the host's value");
        _curfewOfficers = category.CreateEntry("CurfewOfficers", 6, description: "More officers on foot in Grosseto, in pairs, only under curfew. From 0 to 6. In co-op the host decides");
        _policeRadioSeconds = category.CreateEntry("PoliceRadioSeconds", 10, description: "Real seconds of chase in Grosseto before an officer calls two more by radio. 0 is never");
        _strangersPercent = category.CreateEntry("StrangersPercent", 75, description: "Days out of 100 on which a stranger asks for goods in Grosseto");
        _undercoverPercent = category.CreateEntry("UndercoverPercent", 40, description: "Strangers out of 100 who are officers in plain clothes");
        _supplierLeast = category.CreateEntry("SupplierLeastCredit", 150, description: "Dollars of goods that Fattore gives on credit to who has just met him");
        _supplierMost = category.CreateEntry("SupplierMostCredit", 1000, description: "The same at the best relationship");
        _herbalistLeast = category.CreateEntry("HerbalistLeastCredit", 400, description: "Dollars of goods that Speziala gives on credit to who has just met her");
        _herbalistMost = category.CreateEntry("HerbalistMostCredit", 3000, description: "The same at the best relationship");
        _townOfficers = category.CreateEntry("TownOfficers", 4, description: "Officers on foot in Grosseto, from 0 to 4. In co-op the host decides");
        _marketScrapPrice = category.CreateEntry("MarketScrapPrice", 4f, description: "Price of low quality weed scraps, before the surcharge");
        _dealerUnits = category.CreateEntry("DealerUnits", 40, description: "Units to sell to Dude before he offers to work for you");
        _dealerRelation = category.CreateEntry("DealerRelation", 5f, description: "From 0 to 5: the relation Dude asks for as well");
        _dealerFee = category.CreateEntry("DealerFee", 2000, description: "What you pay Dude to hire him, in cash");
        _dealerCut = category.CreateEntry("DealerCutPercent", 20, description: "What Dude keeps of every sale");
        _dealerLate = category.CreateEntry("DealerLateMinutes", 45, description: "Dude takes it easy: game minutes he lets go by before he leaves for a delivery. He hardly ever misses one because of this");
        _dealerKey = category.CreateEntry("DebugDealerKey", Key.Numpad1, description: "Dude has everything he asks for before he works for you");
        _gangUnits = category.CreateEntry("GangUnits", 60, description: "Units sold in Grosseto before the Maremmani write to you. In co-op the host decides about the gang");
        _tributeLeast = category.CreateEntry("GangTributeLeast", 10, description: "Units that the Maremmani want every week from a beginner");
        _tributeMost = category.CreateEntry("GangTributeMost", 40, description: "The same at the highest rank");
        _tributeDays = category.CreateEntry("GangTributeDays", 7, description: "Days from one tribute to the next");
        _ambushLeast = category.CreateEntry("GangAmbushLeastHours", 12, description: "In a war, the fewest game hours between two ambushes");
        _ambushMost = category.CreateEntry("GangAmbushMostHours", 48, description: "The most, when the gang is almost finished");
        _gangPatrols = category.CreateEntry("GangPatrols", 4, description: "In a war, groups of two or three Maremmani on the walls at the same time, from 0 to 4");
        _manUnits = category.CreateEntry("GangPocketUnits", 12, description: "Units of product on each of the Maremmani at five in the afternoon. They sell them until four in the morning");
        _manCash = category.CreateEntry("GangPocketCash", 400, description: "Dollars on each of them at four in the morning");
        _gangDealerUnits = category.CreateEntry("GangDealerUnits", 30, description: "The same units on their dealer");
        _gangDealerCash = category.CreateEntry("GangDealerCash", 1500, description: "The same dollars on their dealer");
        _writingLeast = category.CreateEntry("GangWritingLeastHours", 24, description: "In a war, the fewest game hours between two writings on the walls");
        _writingMost = category.CreateEntry("GangWritingMostHours", 48, description: "The most");
        _muralLeast = category.CreateEntry("MuralLeastDays", 2, description: "The fewest game days between two drawings that people of Grosseto ask you for. In co-op the host decides");
        _muralMost = category.CreateEntry("MuralMostDays", 4, description: "The most");
        _muralPayLeast = category.CreateEntry("MuralPayLeast", 150, description: "What they pay a beginner for a drawing");
        _muralPayMost = category.CreateEntry("MuralPayMost", 600, description: "The same at the highest rank");
        _driverRank = category.CreateEntry("DriverRank", 3, description: "The rank from which the driver writes, from 0 (Street Rat) to 10 (Kingpin). In co-op the host decides about the driver");
        _driverPay = category.CreateEntry("DriverPay", 200, description: "What he takes from the bank for every day on which he works, in dollars");
        _driverNear = category.CreateEntry("DriverNearMinutes", 60, description: "Game minutes for a trip inside one town");
        _driverFar = category.CreateEntry("DriverFarMinutes", 180, description: "Game minutes between Grosseto and Hyland Point");
        _exportRank = category.CreateEntry("ExportRank", 3, description: "The rank from which the port asks for loads, from 0 (Street Rat) to 10 (Kingpin). In co-op the host decides about the port");
        _exportLeast = category.CreateEntry("ExportValueLeast", 4000, description: "What a load for the port is worth at that rank, in dollars. 70 to 85% of it is paid, by quality");
        _exportMost = category.CreateEntry("ExportValueMost", 12000, description: "The same at the highest rank");
        _exportSeized = category.CreateEntry("ExportSeizedPercent", 10, description: "How often a load is seized, out of 100. Up to 15 more with the attention of the police. 0 for never");
        _exportRest = category.CreateEntry("ExportRestDays", 3, description: "The fewest game days from the end of a load to the next request");
        _bossHealth = category.CreateEntry("GangBossHealth", 300, description: "How much Show Bib can take in the last mission. Everybody else has 100");
        _bossPrize = category.CreateEntry("GangBossPrize", 5000, description: "Dollars that he leaves in the box when he is beaten");
        _bossXp = category.CreateEntry("GangBossXp", 500, description: "XP for beating him");
        _gangKey = category.CreateEntry("DebugGangKey", Key.Numpad2, description: "The Maremmani take the next step: the message, the tribute or an ambush");
        category.SaveToFile(false);
    }

    public int CheckpointOfficers => Math.Clamp(_checkpointOfficers.Value, 0, 2);
    public int PoliceRadioSeconds => Math.Max(0, _policeRadioSeconds.Value);
    public int StrangersPercent => Math.Clamp(_strangersPercent.Value, 0, 100);
    public int UndercoverPercent => Math.Clamp(_undercoverPercent.Value, 0, 100);
    public string Language => _language.Value;
    public bool DebugMode => _debugMode.Value;
    public Key MinimapKey => _minimapKey.Value;
    public string LaptopWallpaper { get => _laptopWallpaper.Value; set => _laptopWallpaper.Value = value; }
    public int MinimapZoom { get => _minimapZoom.Value; set => _minimapZoom.Value = value; }
    public float MinimapSize => Math.Clamp(_minimapSize.Value, 160, 480);
    public bool MinimapTurns => _minimapTurns.Value;
    public bool MinimapPeople => _minimapPeople.Value;
    public Key BagKey => _bagKey.Value;
    public float PriceOf(Core.Gear.Bag bag) => Math.Max(1f, bag.Slots switch { 2 => _fannyPackPrice.Value, 4 => _backpackPrice.Value, _ => _duffelPrice.Value });
    public int BulletHoles => Math.Clamp(_bulletHoles.Value, 0, 300);
    public float HydrantSeconds => Math.Clamp(_hydrantSeconds.Value, 5f, 600f);

    public float PowerbankPrice => Math.Max(1f, _powerbankPrice.Value);
    public Core.Phone.BatteryRules Battery => new((int)(Math.Clamp(_batteryHours.Value, 1f, 48f) * 60f), (int)(Math.Clamp(_batteryChargeHours.Value, 0.25f, 24f) * 60f), (int)(Math.Clamp(_powerbankRefillHours.Value, 0.25f, 24f) * 60f));
    public float VacuumPrice => Math.Max(1f, _vacuumPrice.Value);
    public Core.Gear.Suction Vacuum => new(Math.Clamp(_vacuumCapacity.Value, 1, 500), Math.Clamp(_vacuumReach.Value, 1f, 6f), 25f);
    public int TutorialXp(string tutorial) => Math.Max(0, tutorial switch { "hash" => _hashTutorialXp.Value, "pills" => _pillsTutorialXp.Value, _ => _heroinTutorialXp.Value });
    public float SmgPrice => Math.Max(1f, _smgPrice.Value);
    public float SmgMagazinePrice => Math.Max(1f, _smgMagazinePrice.Value);
    public Core.Gear.BurstGun Smg => new(Math.Clamp(_smgPerMinute.Value, 200, 900), Math.Clamp(_smgDamage.Value, 1f, 200f));
    public Key NavMeshKey => _navMeshKey.Value;
    public Key LaptopKey => _laptopKey.Value;
    public Key GiveKey => _giveKey.Value;
    public Key SaveKey => _saveKey.Value;
    public Key ClientKey => _clientKey.Value;
    public Key NextClientKey => _nextClientKey.Value;
    public int ClientsMaxActive => _clientsMaxActive.Value;
    public int ClientsMessagesPerDay => _clientsMessagesPerDay.Value;
    public int ClientsVisitsPerDay => _clientsVisitsPerDay.Value;
    public Core.Clients.HomeVisits HomeVisits => new(_visitsOpenAt.Value, Math.Min(_visitsOpenAt.Value, _visitsSuspendBelow.Value));
    public Key UnlockKey => _unlockKey.Value;
    public Key FriendlierKey => _friendlierKey.Value;
    public Key ColderKey => _colderKey.Value;
    public Key AppointmentKey => _appointmentKey.Value;
    public Key RaidKey => _raidKey.Value;
    public Key StockKey => _stockKey.Value;
    public int DaysBetweenRaids => Math.Max(0, _daysBetweenRaids.Value);
    public double RaidCashShare => Math.Clamp(_raidCashPercent.Value, 0, 100) / 100.0;
    public double RaidGoodsShare => Math.Clamp(_raidGoodsPercent.Value, 0, 100) / 100.0;
    public int RaidWarningSeconds => Math.Clamp(_raidWarningSeconds.Value, 5, 300);
    public PetRules Pets => new(Math.Max(1, _sphinxHours.Value), Math.Max(1, _siameseHours.Value), Math.Max(1, _runAwayHours.Value));
    public Key PetKey => _petKey.Value;
    public Key HungerKey => _hungerKey.Value;
    public Key NoonKey => _noonKey.Value;
    public Key HomeKey => _homeKey.Value;
    public Key TownKey => _townKey.Value;
    public Key MeasureKey => _measureKey.Value;
    public Key NightKey => _nightKey.Value;
    public Key TourKey => _tourKey.Value;
    public Key HashKey => _hashKey.Value;
    public Core.Clients.HashTaste HashTaste => new(Math.Clamp(_hashShare.Value, 0f, 1f), Math.Clamp(_hashBonus.Value, 0f, 5f));
    public Core.Clients.PillTaste PillTaste => new(Math.Clamp(_pillShare.Value, 0f, 1f), Math.Clamp(_pillBonus.Value, 0f, 2f));
    public float PillBasePrice => Math.Max(1f, _pillBasePrice.Value);
    public int PillCookMinutes => Math.Clamp(_pillCookMinutes.Value, 1, 10_000);
    public float HeroinBasePrice => Math.Max(1f, _heroinBasePrice.Value);
    public float PoppySeedPrice => Math.Clamp(_poppySeedPrice.Value, 1f, 10_000f);
    public float HeroinValue => Math.Clamp(_heroinPrice.Value, 1f, 500f);
    public float HeroinAddictiveness => Math.Clamp(_heroinAddiction.Value, 0f, 1f);
    public int HeroinCookMinutes => Math.Clamp(_heroinCookMinutes.Value, 1, 10_000);
    public float PillPressPrice => Math.Max(1f, _pillPressPrice.Value);
    public float PillValue => Math.Clamp(_pillPrice.Value, 1f, 500f);
    public double HashPriceMultiplier => Math.Clamp(_hashPrice.Value, 0.1f, 20f);
    public float SievePrice => Math.Max(1f, _sievePrice.Value);
    public float PressPrice => Math.Max(1f, _pressPrice.Value);
    public float AutoPressPrice => Math.Max(1f, _autoPressPrice.Value);
    public int AutoPressMinutes => Math.Clamp(_autoPressMinutes.Value, 1, 1440);
    public int AutoPressQueue => Math.Clamp(_autoPressQueue.Value, 1, 100);
    public int PressSeconds => Math.Clamp(_pressSeconds.Value, 3, 60);
    public int SieveSwings => Math.Clamp(_sieveSwings.Value, 2, 60);
    public Key MarketKey => _marketKey.Value;
    public Key PoliceKey => _policeKey.Value;
    public int TownCars => Math.Clamp(_townCars.Value, 0, Core.Police.CarPlan.Most);
    public int RaidLongestSeconds => Math.Clamp(_raidLongestSeconds.Value, 5, 600);
    public int CurfewGuards => Math.Clamp(_curfewGuards.Value, 0, Core.Police.CurfewPlan.Guards);
    public int CurfewOfficers => Math.Clamp(_curfewOfficers.Value, 0, Core.Police.PatrolPlan.NightMost);
    public int GangPatrols => Math.Clamp(_gangPatrols.Value, 0, Core.Gang.GangPlan.Patrols);
    public int TownOfficers => Math.Clamp(_townOfficers.Value, 0, Core.Police.PatrolPlan.Most);
    public Core.Shops.MarketRules Market => new(Math.Clamp(_marketSurcharge.Value, 0, 1000) / 100.0, Math.Clamp(_marketNights.Value, 1, 100), Math.Clamp(_marketShutMinutes.Value, 1, 1440));
    public float MarketPatrolMeters => Math.Clamp(_marketPatrolMeters.Value, 1, 200);
    public float MarketTipRelation => _marketTip.Value;
    public bool DrugHighs => _drugHighs.Value;
    public float MdmaWalkSpeed => _mdmaSpeed.Value;
    public float HeroinWalkSpeed => _heroinSpeed.Value;
    public float MarketScrapPrice => Math.Max(1f, _marketScrapPrice.Value);
    public Key DealerKey => _dealerKey.Value;
    public Key GangKey => _gangKey.Value;
    public Core.Gang.GangRules Gang
    {
        get
        {
            int least = Math.Clamp(_tributeLeast.Value, 5, 500), hours = Math.Clamp(_ambushLeast.Value, 1, 1000);
            return new(Math.Max(0, _gangUnits.Value), least, Math.Clamp(_tributeMost.Value, least, 500), Math.Clamp(_tributeDays.Value, 4, 100), hours, Math.Clamp(_ambushMost.Value, hours, 1000),
                Math.Clamp(_bossHealth.Value, 50, 5000), Math.Clamp(_bossPrize.Value, 0, 1000000), Math.Clamp(_bossXp.Value, 0, 100000),
                Math.Clamp(_writingLeast.Value, 1, 1000), Math.Clamp(_writingMost.Value, Math.Clamp(_writingLeast.Value, 1, 1000), 1000),
                Math.Clamp(_manUnits.Value, 0, 60), Math.Clamp(_manCash.Value, 0, 100000), Math.Clamp(_gangDealerUnits.Value, 0, 80), Math.Clamp(_gangDealerCash.Value, 0, 100000));
        }
    }
    public Core.Driver.DriverRules Driver => new(Math.Clamp(_driverRank.Value, 0, 10), Math.Clamp(_driverPay.Value, 0, 100000), Math.Clamp(_driverNear.Value, 1, 1440), Math.Clamp(_driverFar.Value, 1, 2880));
    public Core.Export.ExportRules Export
    {
        get
        {
            var least = Math.Clamp(_exportLeast.Value, 500, 1000000);
            return new(Math.Clamp(_exportRank.Value, 0, 10), least, Math.Clamp(_exportMost.Value, least, 1000000), Math.Clamp(_exportSeized.Value, 0, 100), Math.Clamp(_exportRest.Value, 0, 100));
        }
    }
    public Core.Graffiti.MuralRules Murals
    {
        get
        {
            int days = Math.Clamp(_muralLeast.Value, 1, 100), pay = Math.Clamp(_muralPayLeast.Value, 0, 100000);
            return new(days, Math.Clamp(_muralMost.Value, days, 100), pay, Math.Clamp(_muralPayMost.Value, pay, 100000));
        }
    }
    public Core.Clients.Partnership Partner => new(Math.Max(0, _dealerUnits.Value), Math.Clamp(_dealerRelation.Value, 0f, 5f), Math.Max(1, _dealerFee.Value), Math.Clamp(_dealerLate.Value, 0, 1440));
    public (float Least, float Most) SupplierCredit => Credit(_supplierLeast.Value, _supplierMost.Value);
    public (float Least, float Most) HerbalistCredit => Credit(_herbalistLeast.Value, _herbalistMost.Value);

    private static (float, float) Credit(int least, int most) => (Math.Clamp(least, 0, 100000), Math.Clamp(most, Math.Clamp(least, 1, 100000), 100000));
    public float PartnerCut => Math.Clamp(_dealerCut.Value, 0, 100) / 100f;
    public int CatsSalesPercent => Math.Clamp(_catsSales.Value, 0, Core.Pets.Luck.Most);
    public int AttentionPercent => Math.Clamp(_attentionPercent.Value, 0, 500);
    public int SurgeryPercent => Math.Clamp(_surgeryPercent.Value, 0, Core.Looks.Surgery.MostPercent);
    public int RenovationPercent => Math.Clamp(_renovationPercent.Value, 0, Core.Homes.Rooms.MostPercent);
    /// <param name="code">See <see cref="Core.Map.Deed"/>.</param>
    public bool FlatGift => _flatGift.Value;
    public int LitterMost => Math.Clamp(_litterMost.Value, 0, 600);
    public int GullFlocks => Math.Clamp(_gullFlocks.Value, 0, Game.TownGulls.Most);
    public float PriceOf(string code) => Math.Max(1f, code switch
    {
        "grossetomod_workshop" => _workshopPrice.Value,
        "grossetomod_garage" => _garagePrice.Value,
        "grossetomod_warehouse" => _warehousePrice.Value,
        "grossetomod_laundry" => _laundryPrice.Value,
        "grossetomod_bar" => _barPrice.Value,
        "grossetomod_carwash" => _carWashPrice.Value,
        _ => _flatPrice.Value,
    });
    public float CapacityOf(Core.Map.Trade trade) => Math.Clamp(trade switch
    {
        Core.Map.Trade.Laundry => _laundryCapacity.Value,
        Core.Map.Trade.Bar => _barCapacity.Value,
        Core.Map.Trade.CarWash => _carWashCapacity.Value,
        _ => 0f,
    }, 0f, 1_000_000f);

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
