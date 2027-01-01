using System.Reflection;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Debugging;
using GrossetoMod.Game;
using GrossetoMod.Modules;
using MelonLoader;
using S1API.Lifecycle;

[assembly: MelonInfo(typeof(GrossetoMod.GrossetoMelon), "GrossetoMod", GrossetoMod.BuildInfo.Version, "ZioLadro")]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: MelonAdditionalDependencies("S1API")]
[assembly: MelonPlatformDomain(MelonPlatformDomainAttribute.CompatibleDomains.IL2CPP)]

namespace GrossetoMod;

internal static class BuildInfo
{
    /// <summary>Host and clients must match. Keep in step with the csproj.</summary>
    public const string Version = "0.61.0";
}

public sealed class GrossetoMelon : MelonMod
{
    private ModConfig _config = null!;
    private ModuleHost _modules = null!;
    private Session _session = null!;
    private NavMeshProbe _probe = null!;
    private VideoPokerModule _videoPoker = null!;
    private ClientsModule _clients = null!;
    private StingModule _sting = null!;
    private PetsModule _pets = null!;
    private MapModule _map = null!;
    private HashModule _hash = null!;
    private PillsModule _pills = null!;
    private HeroinModule _heroin = null!;
    private BagsModule _bags = null!;
    private VacuumModule _vacuum = null!;
    private BatteryModule _battery = null!;
    private SmgModule _smg = null!;
    private StreetsModule _streets = null!;
    private ShopsModule _shops = null!;
    private ServicesModule _services = null!;
    private SurgeonModule _surgeon = null!;
    private PoliceModule _police = null!;
    private DealerModule _dealer = null!;
    private SupplierModule _supplier = null!;
    private BusinessModule _business = null!;
    private GangModule _gang = null!;
    private AttentionModule _attention = null!;
    private UndercoverModule _undercover = null!;
    private ExportModule _export = null!;
    private DriverModule _driver = null!;
    private bool _inGame;

    public override void OnInitializeMelon()
    {
        _config = new ModConfig();
        var texts = new Localizer(ReadText(_config.Language) ?? ReadText("en")!, ReadText("en")!);
        _modules = new ModuleHost((id, phase, e) => LoggerInstance.Error($"Module {id} switched off, error in {phase}: {e}"));
        _session = new Session(LoggerInstance, texts, () => _config.EnabledModules);
        TownPlan.Start(ReadText("map")!);
        ClientBook.Open(ReadText("clients")!);
        _map = new MapModule(LoggerInstance, texts, _config, _session, ReadBytes("ads.png"));
        _modules.Register(_map);
        _videoPoker = new VideoPokerModule(LoggerInstance, texts, _config);
        _modules.Register(_videoPoker);
        // Saved laptops load right after this event, so the item must exist by then.
        GameLifecycle.OnPreLoad += () => _videoPoker.RegisterItems("pre-load");
        GameLifecycle.OnPreLoad += ClientsSave.Reset;
        GameLifecycle.OnPreLoad += StingSave.Reset;
        GameLifecycle.OnPreLoad += PetsSave.Reset;
        GameLifecycle.OnPreLoad += MarketSave.Reset;
        GameLifecycle.OnPreLoad += AutoPressSave.Reset;
        GameLifecycle.OnPreLoad += PartnerSave.Reset;
        GameLifecycle.OnPreLoad += GangSave.Reset;
        GameLifecycle.OnPreLoad += MuralSave.Reset;
        GameLifecycle.OnPreLoad += ServicesSave.Reset;
        GameLifecycle.OnPreLoad += RoomsSave.Reset;
        GameLifecycle.OnPreLoad += LitterSave.Reset;
        GameLifecycle.OnPreLoad += AttentionSave.Reset;
        GameLifecycle.OnPreLoad += StrangerSave.Reset;
        GameLifecycle.OnPreLoad += TutorialSave.Reset;
        GameLifecycle.OnPreLoad += ExportSave.Reset;
        GameLifecycle.OnPreLoad += DriverSave.Reset;
        GameLifecycle.OnPreLoad += PawnDesk.Forget;
        GameLifecycle.OnPreLoad += PaintYard.Forget;
        GameLifecycle.OnPreLoad += () => _pets.RegisterItems("pre-load");
        _clients = new ClientsModule(LoggerInstance, texts, _config, _session);
        _modules.Register(_clients, needs: ModuleId.Map);
        _sting = new StingModule(LoggerInstance, texts, _config, _session);
        _modules.Register(_sting);
        _pets = new PetsModule(LoggerInstance, texts, _config, _session, _clients, _map);
        _modules.Register(_pets);
        _hash = new HashModule(LoggerInstance, texts, _config, _session);
        _modules.Register(_hash);
        GameLifecycle.OnPreLoad += () => _hash.RegisterItems("pre-load");
        _pills = new PillsModule(LoggerInstance, texts, _config, _session, () => _modules.Running);
        _modules.Register(_pills);
        GameLifecycle.OnPreLoad += () => _pills.RegisterItems("pre-load");
        _heroin = new HeroinModule(LoggerInstance, texts, _config);
        _modules.Register(_heroin);
        DrugHighs.Use(_config.DrugHighs, _config.MdmaWalkSpeed, _config.HeroinWalkSpeed);
        GameLifecycle.OnPreLoad += () => _heroin.RegisterItems("pre-load");
        // With the module off too: what hangs and boils in a save must not be lost.
        GameLifecycle.OnPreLoad += PoppySave.Reset;
        GameLifecycle.OnPreLoad += PoppyWorks.Forget;
        GameLifecycle.OnLoadComplete += () => { if (GameApi.Role != SessionRole.Client) PoppyWorks.Restore(LoggerInstance); };
        GameLifecycle.OnSaveStart += () => { if (GameApi.Role != SessionRole.Client) PoppyWorks.Keep(); };
        _bags = new BagsModule(LoggerInstance, texts, _config);
        _modules.Register(_bags);
        GameLifecycle.OnPreLoad += BagSlots.Forget;
        GameLifecycle.OnPreLoad += () => _bags.RegisterItems("pre-load");
        _vacuum = new VacuumModule(LoggerInstance, texts, _config);
        _modules.Register(_vacuum);
        GameLifecycle.OnPreLoad += () => _vacuum.RegisterItems("pre-load");
        _battery = new BatteryModule(LoggerInstance, texts, _config, _session);
        _modules.Register(_battery);
        GameLifecycle.OnPreLoad += BatterySave.Reset;
        GameLifecycle.OnPreLoad += () => _battery.RegisterItems("pre-load");
        _smg = new SmgModule(LoggerInstance, texts, _config);
        _modules.Register(_smg);
        GameLifecycle.OnPreLoad += () => _smg.RegisterItems("pre-load");
        // The last: its shelves show what the modules above bring.
        _shops = new ShopsModule(LoggerInstance, texts, _config, _session, _clients, () => _modules.Running);
        _modules.Register(_shops, needs: ModuleId.Map);
        _services = new ServicesModule(LoggerInstance, texts, () => _modules.Running);
        _modules.Register(_services, needs: ModuleId.Map);
        _surgeon = new SurgeonModule(LoggerInstance, texts, _config);
        _modules.Register(_surgeon, needs: ModuleId.Map);
        _map.ShopOpen = shop => shop == Core.Shops.TownShops.Surgeon ? _surgeon.Open : Core.Shops.TownShops.Services.Contains(shop) ? _services.Open : _shops.Open;
        _police = new PoliceModule(LoggerInstance, texts, _config);
        _modules.Register(_police, needs: ModuleId.Map);
        _dealer = new DealerModule(LoggerInstance, texts, _config, _clients);
        _modules.Register(_dealer, needs: ModuleId.Clients);
        _supplier = new SupplierModule(LoggerInstance, texts, _config, () => _modules.Running);
        _modules.Register(_supplier, needs: ModuleId.Map);
        _business = new BusinessModule(LoggerInstance);
        _modules.Register(_business, needs: ModuleId.Map);
        var renovation = new RenovationModule(LoggerInstance);
        _modules.Register(renovation, needs: ModuleId.Map);
        _map.RenovationOpen = () => renovation.Open;
        _gang = new GangModule(LoggerInstance, texts, _config, _session, _clients);
        _modules.Register(_gang, needs: ModuleId.Map);
        _modules.Register(new GraffitiModule(LoggerInstance, texts, _config, _session, _clients), needs: ModuleId.Map);
        _attention = new AttentionModule(LoggerInstance, texts, _config, _session, _sting);
        _modules.Register(_attention, needs: ModuleId.Map | ModuleId.PoliceSting);
        StrangerNpc.DisplayName = texts.Get("stranger.name");
        _undercover = new UndercoverModule(LoggerInstance, texts, _config, _session);
        _modules.Register(_undercover, needs: ModuleId.Map | ModuleId.Police);
        _videoPoker.Attention = () => _attention.News;
        _modules.Register(new TutorialModule(LoggerInstance, texts, _config, _session, () => _modules.Running));
        _streets = new StreetsModule(LoggerInstance, _config, _session, _map);
        _modules.Register(_streets, needs: ModuleId.Map);
        _export = new ExportModule(LoggerInstance, texts, _config, _session);
        _modules.Register(_export, needs: ModuleId.Map);
        _driver = new DriverModule(LoggerInstance, texts, _config, _session);
        _modules.Register(_driver, needs: ModuleId.Map);
        GameLifecycle.OnSaveStart += _driver.Note;
        _map.BusinessesOpen = () => _business.Open;
        _map.StationOpen = () => _police.Open;
        _map.Potential = _clients.Potential;
        _probe = new NavMeshProbe(LoggerInstance, texts);
        LoggerInstance.Msg($"Ready. Modules: {_config.EnabledModules}. DebugMode: {_config.DebugMode}");
        if (_config.EnabledModules.HasFlag(ModuleId.Clients) && !_config.EnabledModules.HasFlag(ModuleId.Map))
            LoggerInstance.Msg("Module Clients stays off: the clients live in the town, and EnableMap is false");
    }

    public override void OnSceneWasInitialized(int buildIndex, string sceneName)
    {
        // Before the save is read, and before the others' furniture arrives: both look for the flat's floor.
        // Also with the modules off, or the next save would lose the flat and the clients.
        if (sceneName == "Main") _map.PrepareWorld();
    }

    public override void OnUpdate()
    {
        _session.Update();

        var inGame = GameApi.InGame;
        if (inGame != _inGame)
        {
            _inGame = inGame;
            if (inGame) LoggerInstance.Msg($"Save loaded, role: {GameApi.Role}");
            else LeaveGame();
        }
        if (!inGame) return;

        _modules.Apply(_session.AllowedModules(_config.EnabledModules));
        _modules.Update();
        _clients.KeepHiddenWhileOff();
        _dealer.KeepHiddenWhileOff();
        _clients.Dress();
        _shops.Dress();
        _services.Dress();
        _surgeon.Dress();
        _supplier.Dress();
        _gang.Dress();
        _undercover.Dress();
        _export.Dress();
        _driver.Dress();
        ItemPhotos.Update();
        DrugHighs.Update();

        if (!_config.DebugMode) return;
        if (GameApi.KeyPressed(_config.NavMeshKey)) _probe.Toggle();
        if (GameApi.KeyPressed(_config.LaptopKey)) _videoPoker.OpenLaptop();
        if (GameApi.KeyPressed(_config.GiveKey)) _videoPoker.DebugGive();
        if (GameApi.KeyPressed(_config.SaveKey)) LoggerInstance.Msg($"Debug save requested: {ClientsSave.RequestGameSave()}");
        if (GameApi.KeyPressed(_config.ClientKey)) _clients.DebugRequest();
        if (GameApi.KeyPressed(_config.NextClientKey)) _clients.DebugNextClient();
        if (GameApi.KeyPressed(_config.RaidKey)) _sting.DebugRaid();
        if (GameApi.KeyPressed(_config.StockKey)) _sting.DebugStock();
        if (GameApi.KeyPressed(_config.PetKey)) _pets.DebugVisit();
        if (GameApi.KeyPressed(_config.HungerKey)) _pets.DebugHunger();
        if (GameApi.KeyPressed(_config.HomeKey)) _pets.DebugGoHome();
        if (GameApi.KeyPressed(_config.NoonKey)) S1API.GameTime.TimeManager.SetTime(1200);
        if (GameApi.KeyPressed(_config.DealerKey)) _dealer.DebugReady();
        if (GameApi.KeyPressed(_config.GangKey)) _gang.DebugPush();
        if (GameApi.KeyPressed(_config.TownKey)) _map.DebugTravel();
        if (GameApi.KeyPressed(_config.TourKey)) _map.DebugTour();
        if (GameApi.KeyPressed(_config.MeasureKey)) _map.DebugMeasure();
        if (GameApi.KeyPressed(_config.NightKey)) S1API.GameTime.TimeManager.SetTime(2200);
        if (GameApi.KeyPressed(_config.UnlockKey)) _clients.DebugUnlock();
        if (GameApi.KeyPressed(_config.FriendlierKey)) _clients.DebugRelation(0.5f);
        if (GameApi.KeyPressed(_config.ColderKey)) _clients.DebugRelation(-0.5f);
        if (GameApi.KeyPressed(_config.AppointmentKey)) _clients.DebugAppointment();
        if (GameApi.KeyPressed(_config.HashKey)) _hash.DebugGive();
        if (GameApi.KeyPressed(_config.MarketKey))
        {
            _shops.DebugMarket();
            _map.DebugGo("shop " + Core.Shops.TownShops.Market);
        }
        if (GameApi.KeyPressed(_config.PoliceKey))
        {
            LoggerInstance.Msg("Police: " + _police.Describe());
            _map.DebugGo(Core.Map.PoliceHouse.PlaceName);
        }
        _probe.Update();
    }

    private void LeaveGame()
    {
        _probe.Discard();
        _modules.Shutdown();
        _videoPoker.ForgetPlacedItems();
        _pets.ForgetPlacedItems();
        _hash.ForgetPlacedItems();
        _pills.ForgetPlacedItems();
        StationRecipes.Forget();
        _map.ForgetWorld();
        _dealer.Forget();
        _supplier.Forget();
    }

    private static byte[] ReadBytes(string file)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(file) ?? throw new InvalidOperationException($"{file} is missing from the DLL");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static string? ReadText(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".json");
        if (stream == null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
