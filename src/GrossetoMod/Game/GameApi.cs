using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Net;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Networking;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.UI;
using S1API.Money;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GrossetoMod.Game;

/// <summary>
/// The only door to the game's own classes (with SteamChannel for the network).
/// A game update should break this folder and nothing else.
/// </summary>
internal static class GameApi
{
    /// <summary>0 Street Rat, 5 Enforcer, 10 Kingpin.</summary>
    public static int Rank => NetworkSingleton<Il2CppScheduleOne.Levelling.LevelManager>.InstanceExists ? (int)NetworkSingleton<Il2CppScheduleOne.Levelling.LevelManager>.Instance.Rank : 0;

    /// <summary>A save is loaded and the local player exists.</summary>
    public static bool InGame =>
        Singleton<LoadManager>.InstanceExists
        && Singleton<LoadManager>.Instance.IsGameLoaded
        && PlayerSingleton<PlayerMovement>.InstanceExists
        && Player.Local != null;

    public static bool InLobby => Singleton<Lobby>.InstanceExists && Singleton<Lobby>.Instance.IsInLobby;

    public static SessionRole Role =>
        !InLobby ? SessionRole.SinglePlayer
        : Singleton<Lobby>.Instance.IsHost ? SessionRole.Host
        : SessionRole.Client;

    public static ulong LobbyId => Singleton<Lobby>.Instance.LobbyID;

    /// <summary>Raw ids: Steam ids are numbers, other platforms may use something else.</summary>
    public static List<string> LobbyMemberIds()
    {
        var result = new List<string>();
        var ids = Singleton<Lobby>.Instance.GetLobbyMemberIDs();
        if (ids == null) return result;
        for (var i = 0; i < ids.Count; i++) result.Add(ids[i]);
        return result;
    }

    public static Vector3 PlayerPosition => PositionOf(Player.Local);

    /// <summary>Who is in a car stays, for the game, where they got in.</summary>
    public static Vector3 PositionOf(Player player) => player.CurrentVehicle is { } car && car != null ? car.transform.position : player.PlayerBasePosition;

    public static void TeleportPlayer(Vector3 position) =>
        PlayerSingleton<PlayerMovement>.Instance.Teleport(position, true);

    /// <param name="degrees">0 is north, 90 is east.</param>
    public static void TeleportPlayer(Vector3 position, float degrees) =>
        PlayerSingleton<PlayerMovement>.Instance.Teleport(position, Quaternion.Euler(0f, degrees, 0f), true);

    /// <summary>Straight ahead. The game's LookAt ends up staring at the sky or at the ground after a long jump.</summary>
    public static void LevelCamera() => PlayerSingleton<PlayerCamera>.Instance.ResetRotation();

    /// <summary>When the street lamps are on.</summary>
    public static bool IsDark => NetworkSingleton<Il2CppScheduleOne.GameTime.TimeManager>.Instance.CurrentTime is >= 1830 or < 630;

    /// <summary>The navigation agent type used by the game's own NPCs.</summary>
    public static bool TryGetNpcAgentType(out int agentTypeId)
    {
        agentTypeId = 0;
        var npcs = Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry;
        if (npcs == null) return false;
        for (var i = 0; i < npcs.Count; i++)
        {
            var agent = npcs[i] == null ? null : npcs[i].GetComponentInChildren<NavMeshAgent>(true);
            if (agent == null) continue;
            agentTypeId = agent.agentTypeID;
            return true;
        }
        return false;
    }

    /// <summary>
    /// All the ways in which the game's people walk. An officer who runs after somebody and a client who runs away
    /// change kind on the way, and each kind has its own navigation. So have the employees, whom the game's list leaves out.
    /// </summary>
    public static List<(string Name, int Id)> WalkerTypes()
    {
        var found = new List<(string, int)>();
        foreach (var name in Enum.GetNames<Il2CppScheduleOne.NPCs.NPCMovement.EAgentType>().Append("Employee"))
            for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                if (NavMesh.GetSettingsNameFromID(id).Replace(" ", "") != name || found.Any(f => f.Item2 == id)) continue;
                found.Add((name, id));
            }
        if (found.Count == 0 && TryGetNpcAgentType(out var usual)) found.Add(("everybody", usual));
        return found;
    }

    /// <summary>The game cuts its notifications to one short line: longer texts are repeated in full in its hint box.</summary>
    public static void Notify(string text)
    {
        if (Singleton<NotificationsManager>.InstanceExists)
            Singleton<NotificationsManager>.Instance.SendNotification("Grosseto", text, null, 6f, true);
        if (text.Length > NotificationLetters && Singleton<HintDisplay>.InstanceExists)
            Singleton<HintDisplay>.Instance.ShowOrQueueHint(text, HintSeconds, "");
    }

    private const int NotificationLetters = 22;
    private const float HintSeconds = 7f;

    public static bool KeyPressed(Key key)
    {
        var keyboard = Keyboard.current;
        return key != Key.None && keyboard != null && !GameInput.IsTyping && keyboard[key].wasPressedThisFrame;
    }

    /// <summary>Objects placed in the owned properties and businesses, as (item id, object).</summary>
    public static IEnumerable<(string id, GameObject item)> PlacedItems()
    {
        foreach (var place in OwnedPlaces())
        {
            var items = place.BuildableItems;
            for (var i = 0; items != null && i < items.Count; i++)
            {
                var item = items[i];
                if (item != null && item.ItemInstance != null) yield return (item.ItemInstance.ID, item.gameObject);
            }
        }
    }

    /// <summary>Placed objects of one kind, as (their own id, property code, object). The id is the same on every PC and in the save.</summary>
    public static List<(string id, string placeCode, GameObject item)> PlacedWithId(string itemId)
    {
        var result = new List<(string, string, GameObject)>();
        foreach (var place in OwnedPlaces())
        {
            var items = place.BuildableItems;
            for (var i = 0; items != null && i < items.Count; i++)
                if (items[i] != null && !items[i].IsDestroyed && items[i].ItemInstance != null && items[i].ItemInstance.ID == itemId)
                    result.Add((items[i].GUID.ToString(), place.PropertyCode, items[i].gameObject));
        }
        return result;
    }

    /// <summary>The Steam id, as the game writes it.</summary>
    public static string PlayerId => Player.Local.PlayerCode ?? "";

    public static bool AnyPlayer(Func<Vector3, bool> where)
    {
        var players = Player.PlayerList;
        for (var i = 0; players != null && i < players.Count; i++)
            if (players[i] != null && where(GameApi.PositionOf(players[i]))) return true;
        return false;
    }

    /// <summary>The nearest one who is on his feet.</summary>
    public static Player? PlayerNear(Vector3 at, float within)
    {
        Player? nearest = null;
        for (var i = 0; i < Player.PlayerList.Count; i++)
            if (Player.PlayerList[i] is { } player && player != null && player.Health.IsAlive && Vector3.Distance(GameApi.PositionOf(player), at) is var away && away < within) (nearest, within) = (player, away);
        return nearest;
    }

    public static Player? PlayerWithId(string id)
    {
        if (Player.Local != null && Player.Local.PlayerCode == id) return Player.Local;
        var players = Player.PlayerList;
        for (var i = 0; players != null && i < players.Count; i++)
            if (players[i] != null && players[i].PlayerCode == id) return players[i];
        return null;
    }

    public static void IgnorePlayer(Collider collider) =>
        Physics.IgnoreCollision(collider, PlayerSingleton<PlayerMovement>.Instance.Controller);

    public static void LookAt(Vector3 point) => PlayerSingleton<PlayerCamera>.Instance.LookAt(point);

    /// <summary>For the log: what the player's crosshair would meet on the way to a point, nearest first.</summary>
    public static string InTheWay(Vector3 point)
    {
        var from = PlayerSingleton<PlayerCamera>.Instance.transform.position;
        var mask = Singleton<Il2CppScheduleOne.Interaction.InteractionManager>.Instance.InteractionMask.value;
        var hits = Physics.RaycastAll(from, (point - from).normalized, 5f, mask, QueryTriggerInteraction.Collide);
        return string.Join("; ", hits.OrderBy(h => h.distance).Select(h => $"{h.collider.name} under {h.collider.transform.root.name}, layer {h.collider.gameObject.layer}, trigger {h.collider.isTrigger}, at {h.distance:0.00}"));
    }

    /// <summary>While true, the game's shortcuts ignore the keyboard.</summary>
    public static void SetTyping(bool typing) => GameInput.IsTyping = typing;

    public static int CountItem(string id) => (int)PlayerSingleton<PlayerInventory>.Instance.GetAmountOfItem(id);

    /// <summary>Takes one from the player's pockets.</summary>
    public static bool TryTakeItem(string id)
    {
        if (CountItem(id) == 0) return false;
        PlayerSingleton<PlayerInventory>.Instance.RemoveAmountOfItem(id, 1);
        return true;
    }

    /// <summary>Owned properties and businesses that can be reached.</summary>
    public static List<Property> OwnedPlaces()
    {
        var places = new List<Property>();
        var properties = Property.OwnedProperties;
        for (var i = 0; properties != null && i < properties.Count; i++) places.Add(properties[i]);
        var businesses = Business.OwnedBusinesses;
        for (var i = 0; businesses != null && i < businesses.Count; i++) places.Add(businesses[i]);
        places.RemoveAll(p => p == null || EstateProperty.OutOfReach && EstateProperty.IsOurs(p.PropertyCode));
        return places.GroupBy(p => p.PropertyCode).Select(g => g.First()).ToList();
    }

    /// <summary>Absolute game minutes, see <see cref="GameClock"/>.</summary>
    public static int Minute => GameClock.Absolute(S1API.GameTime.TimeManager.ElapsedDays, S1API.GameTime.TimeManager.CurrentTime);

    /// <summary>What the player has put on sale in the phone's product app, or everything discovered if nothing is.</summary>
    public static List<(string Id, string Name)> ProductsOnSale()
    {
        var products = S1API.Products.ProductManager.ListedProducts;
        if (products.Length == 0) products = S1API.Products.ProductManager.DiscoveredProducts;
        return products.Select(p => (p.ID, p.Name)).ToList();
    }

    /// <summary>Sums of money in the green of the game.</summary>
    /// <param name="bright">In dialogues. Messages have a darker one, for their light background.</param>
    public static string Green(string text, bool bright = false) => System.Text.RegularExpressions.Regex.Replace(text, @"\$\d+", m =>
        bright ? Il2CppScheduleOne.Money.MoneyManager.ApplyMoneyTextColor(m.Value) : Il2CppScheduleOne.Money.MoneyManager.ApplyMoneyTextColorDarker(m.Value));

    /// <summary>What the player asks for one unit.</summary>
    public static float ListedPrice(string productId) => Il2CppScheduleOne.Registry.GetItem(productId)?.TryCast<Il2CppScheduleOne.Product.ProductDefinition>() is { } product
        ? NetworkSingleton<Il2CppScheduleOne.Product.ProductManager>.Instance.GetPrice(product) : 0f;

    /// <summary>What the game says one unit is worth, whatever the player asks for it.</summary>
    public static float MarketValue(string productId) => Il2CppScheduleOne.Registry.GetItem(productId)?.TryCast<Il2CppScheduleOne.Product.ProductDefinition>()?.MarketValue ?? 0f;

    public static float Cash => Money.GetCashBalance();

    /// <summary>The bank account, shared by all the players.</summary>
    public static float BankBalance => Money.GetOnlineBalance();

    /// <param name="amount">Negative to give money back.</param>
    public static void PayFromBank(string what, float amount) => Money.CreateOnlineTransaction(what, -amount, 1f, "");

    /// <summary>Takes the money, or takes nothing and returns false.</summary>
    public static bool TryTakeCash(int amount)
    {
        if (amount <= 0 || Money.GetCashBalance() < amount) return false;
        Money.ChangeCashBalance(-amount, true, false);
        return true;
    }

    public static void GiveCash(int amount) => Money.ChangeCashBalance(amount, true, false);

    /// <summary>The variety of weed the player is holding, or null.</summary>
    public static string? WeedInHand() =>
        PlayerSingleton<PlayerInventory>.Instance.EquippedItem?.Definition?.TryCast<Il2CppScheduleOne.Product.WeedDefinition>()?.ID;

    public static bool TryGiveItem(Il2CppScheduleOne.ItemFramework.ItemInstance item)
    {
        var inventory = PlayerSingleton<PlayerInventory>.Instance;
        if (!inventory.CanItemFitInInventory(item, 1)) return false;
        inventory.AddItemToInventory(item);
        return true;
    }

    /// <summary>
    /// For an item of ours that has just been registered. Otherwise Unity throws it away between two saves when nobody
    /// owns one, and the next save loses the ones it contains.
    /// </summary>
    public static void KeepLoaded(string itemId)
    {
        var item = Il2CppScheduleOne.Registry.GetItem(itemId);
        if (item != null) item.hideFlags |= HideFlags.DontUnloadUnusedAsset;
    }

    /// <summary>All of it, or nothing.</summary>
    public static bool TryGiveAll(Il2CppScheduleOne.ItemFramework.ItemInstance item)
    {
        var inventory = PlayerSingleton<PlayerInventory>.Instance;
        if (!inventory.CanItemFitInInventory(item, item.Quantity)) return false;
        inventory.AddItemToInventory(item);
        return true;
    }

    private static IEnumerable<HotbarSlot> Pockets()
    {
        var slots = PlayerSingleton<PlayerInventory>.Instance.hotbarSlots;
        for (var i = 0; i < slots.Count; i++) yield return slots[i];
    }

    public static int EmptyPockets => Pockets().Count(s => s.ItemInstance == null);

    /// <summary>There is room on top of the same things.</summary>
    public static bool FitsWithoutNewSlot(Il2CppScheduleOne.ItemFramework.ItemInstance item, int quantity) =>
        Pockets().Where(s => s.ItemInstance != null && s.ItemInstance.CanStackWith(item, false)).Sum(s => s.ItemInstance.StackLimit - s.Quantity) >= quantity;

    /// <summary>From 0 to 4.</summary>
    public static int QualityOf(Il2CppScheduleOne.ItemFramework.ItemInstance item) =>
        (int)(item.TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>()?.Quality ?? Il2CppScheduleOne.ItemFramework.EQuality.Standard);

    public static void AcceptOnly(Il2CppScheduleOne.ItemFramework.ItemSlot slot, params string[] ids)
    {
        var list = new Il2CppSystem.Collections.Generic.List<string>();
        foreach (var id in ids) list.Add(id);
        slot.AddFilter(new Il2CppScheduleOne.ItemFramework.ItemFilter_ID(list));
    }

    /// <summary>Any variety of weed, the players' mixes included, out of its packaging.</summary>
    public static void AcceptLooseWeed(Il2CppScheduleOne.ItemFramework.ItemSlot slot)
    {
        var products = NetworkSingleton<Il2CppScheduleOne.Product.ProductManager>.Instance.AllProducts;
        var weed = new List<string>();
        for (var i = 0; i < products.Count; i++)
            if (products[i].TryCast<Il2CppScheduleOne.Product.WeedDefinition>() != null) weed.Add(products[i].ID);
        AcceptOnly(slot, weed.ToArray());
        slot.AddFilter(new Il2CppScheduleOne.ItemFramework.ItemFilter_UnpackagedProduct());
    }

    /// <summary>Dead, arrested, unconscious or asleep: our screens must close.</summary>
    public static bool PlayerIncapacitated
    {
        get
        {
            var player = Player.Local;
            return !player.Health.IsAlive || player.IsArrested || player.IsUnconscious || player.IsSleeping;
        }
    }

    public static float MasterVolume =>
        Singleton<AudioManager>.InstanceExists ? Singleton<AudioManager>.Instance.MasterVolume : 1f;

    public static string Clock => S1API.GameTime.TimeManager.GetFormatted12HourTime();
}
