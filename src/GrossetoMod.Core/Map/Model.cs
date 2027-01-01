using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>A thing of Hyland Point that stands in a room or on a counter of the town.</summary>
/// <param name="Source">"stored:" and an item as it lies on a shelf, "built:" and an item as it stands in a room (after the slash, only a piece of it), "scene:" and a piece of the map with the name of what it belongs to, and after another &lt; the name of what that stands in; "seen:" is the same without what the game hides, "melted:" a single piece that the game has merged with its surroundings.</param>
/// <param name="Size">Width, height and depth, measured in the game after <paramref name="Turn"/> and before <paramref name="Scale"/>.</param>
/// <param name="Turn">Degrees that bring its front forward.</param>
public sealed record Model(string Source, Vector3 Size, float Turn = 0f, float Scale = 1f)
{
    public Vector3 Space => Size * Scale;
    /// <summary>Where other things stand on it, before <see cref="Scale"/>, if something sticks out higher: the tap of a kitchen bench. 0 is its height.</summary>
    public float Table { get; init; }
    public float Top => (Table > 0f ? Table : Size.Y) * Scale;
    public Model Times(float scale) => this with { Scale = Scale * scale };
}

/// <summary>What the mod takes from the game to furnish shops and rooms. All measured in the game, version 0.4.9f5.</summary>
public static class Models
{
    /// <summary>Where things lie on a <see cref="ShopRack"/>.</summary>
    public static readonly float[] RackShelves = { 0.15f, 0.57f, 0.97f, 1.37f };

    private static Model Stored(string id, float x, float y, float z) => new("stored:" + id, new(x, y, z));
    private static Model Built(string id, float x, float y, float z, float turn = 0f) => new("built:" + id, new(x, y, z), turn);
    /// <summary>A piece of the map without what the game keeps hidden in it.</summary>
    private static Model Seen(string piece, string root, float x, float y, float z, float turn = 0f) => new($"seen:{piece}<{root}", new(x, y, z), turn);
    private static Model Scene(string piece, string root, float x, float y, float z, float turn = 0f) => new($"scene:{piece}<{root}", new(x, y, z), turn);

    public static readonly Model
        Banana = Stored("banana", 0.24f, 0.09f, 0.24f), Chili = Stored("chili", 0.15f, 0.09f, 0.16f), Donut = Stored("donut", 0.18f, 0.06f, 0.17f),
        Cuke = Stored("cuke", 0.1f, 0.18f, 0.1f), EnergyDrink = Stored("energydrink", 0.07f, 0.17f, 0.07f), FluMedicine = Stored("flumedicine", 0.08f, 0.18f, 0.08f),
        Iodine = Stored("iodine", 0.08f, 0.18f, 0.08f), Acid = Stored("acid", 0.12f, 0.27f, 0.12f), Mouthwash = Stored("mouthwash", 0.12f, 0.25f, 0.05f),
        Gasoline = Stored("gasoline", 0.11f, 0.34f, 0.25f), MotorOil = Stored("motoroil", 0.14f, 0.21f, 0.07f), Jar = Stored("jar", 0.17f, 0.24f, 0.17f),
        GoldBar = Stored("goldbar", 0.07f, 0.05f, 0.2f), Sparkling = Stored("brutdugloop", 0.12f, 0.37f, 0.12f), RedWine = Stored("chateaulapeepee", 0.13f, 0.36f, 0.13f),
        Whiskey = Stored("oldmanjimmys", 0.2f, 0.34f, 0.08f), SprayPaint = Stored("spraypaint", 0.1f, 0.24f, 0.1f), SprayBottle = Stored("spraybottle", 0.12f, 0.28f, 0.05f),
        Cleaner = Stored("graffiticleaner", 0.12f, 0.28f, 0.05f), Flashlight = Stored("flashlight", 0.07f, 0.25f, 0.07f), Trimmers = Stored("trimmers", 0.22f, 0.01f, 0.22f),
        Skateboard = Stored("skateboard", 0.58f, 0.1f, 0.58f), Soil = Stored("soil", 0.3f, 0.4f, 0.15f), Parcel = Stored("brick", 0.24f, 0.24f, 0.24f),
        LongLifeSoil = Stored("longlifesoil", 0.3f, 0.4f, 0.15f), WateringCan = Stored("wateringcan", 0.22f, 0.32f, 0.48f), Fertilizer = Stored("fertilizer", 0.1f, 0.23f, 0.1f), SpeedGrow = Stored("speedgrow", 0.1f, 0.23f, 0.1f);

    public static readonly Model
        Computer = Built("launderingstation/oldcomputer", 0.8f, 0.51f, 0.69f, 90f), Television = Built("TV/TV", 1.3f, 0.93f, 0.3f), GrandfatherClock = Built("grandfatherclock/Grandfather clock", 0.66f, 2.55f, 0.41f),
        GasBottle = Built("chemistrystation/Gas Bottle", 0.49f, 0.56f, 0.49f), HazardBin = Built("chemistrystation/Hazards Rectangular Bin", 0.3f, 0.65f, 0.69f), Drum = Built("garbagethrone/liquid drum", 0.6f, 0.9f, 0.6f),
        WoodCrate = Built("garbagethrone/wood crate", 0.7f, 0.7f, 0.7f), WallClock = Built("wallclock", 0.39f, 0.39f, 0.04f), Jukebox = Built("jukebox", 0.93f, 1.81f, 0.82f), PlasticPot = Built("plasticpot", 0.61f, 0.52f, 0.61f), MoisturePot = Built("moisturepreservingpot", 0.61f, 0.52f, 0.61f), GrowLight = Built("halogengrowlight", 0.5f, 0.38f, 0.4f), BeachDay = Built("artworkbeachday", 1.81f, 1.31f, 0.08f), Millie = Built("artworkmillie", 1.31f, 1.81f, 0.08f);

    public static readonly Model
        WashingMachine = Scene("Body", "washingmachine", 1.02f, 1.2f, 1.05f, 90f), WaitingBench = Scene("SeatLeg", "Laundromat Chair", 2f, 1.04f, 0.6f), Shirt = Scene("Shirt", "Shirt", 0.02f, 0.52f, 0.63f),
        BarberChair = Scene("Barber chair", "Barber chair", 0.65f, 1.04f, 0.84f, 90f), Armchair = Scene("Armchair", "Armchair", 1.02f, 0.85f, 0.88f), KitchenBench = Scene("Sink", "Bench", 2.44f, 0.89f, 0.64f, 180f) with { Table = 0.76f },
        KitchenCabinets = Scene("Cabinets", "Cabinets", 1.5f, 0.7f, 0.62f, 90f), Tap = Scene("Pipe", "tap", 0.29f, 1.05f, 0.4f), HangingLight = Scene("Main", "industrialhanginglight", 0.79f, 1.65f, 0.79f), Fan = Scene("Fan", "CeilingFan", 2.2f, 0.33f, 2.2f), Radio = Scene("SM_Item_Radio_01", "SM_Item_Radio_01", 0.27f, 0.29f, 0.1f),
        ShopRack = Scene("shop rack", "Shop Rack", 2f, 1.75f, 0.46f), Cap = Scene("Cap_LOD0", "Cap_LOD0", 0.28f, 0.15f, 0.39f), Mug = Scene("Mug", "mug", 0.18f, 0.14f, 0.13f),
        PigeonHoles = Scene("Office_Wallcabinet", "Office_Wallcabinet", 1.53f, 1.53f, 0.24f), Wheel = Scene("Tire", "muscle car wheel", 1.01f, 1.02f, 0.25f), TableLamp = Scene("Lamp_LOD0", "Lamp", 0.43f, 0.71f, 0.4f), IceBucket = Scene("IceBucket", "IceBucket", 0.18f, 0.17f, 0.17f), Cup = Scene("Cup", "Cup", 0.08f, 0.12f, 0.08f),
        Curtain = Scene("Curtain single", "Curtain single", 0.37f, 1.36f, 0.06f), LightSwitch = Scene("Cube.001", "modularswitch", 0.2f, 0.2f, 0.07f),
        Container = new("melted:ShippingContainer<ShippingContainer<Shred shack<Shred Shack", new(8.05f, 3.37f, 3.2f), 90f), ContainerRoom = Seen("Interior", "Interior<Shred shack", 7.5f, 3.06f, 2.92f, 90f),
        BoardCatalog = Seen("Paper", "Catalog", 1.8f, 1.57f, 0.2f),
        Pallet = Scene("BaseBoards", "Pallet Prop", 1.56f, 0.2f, 1.56f);
}
