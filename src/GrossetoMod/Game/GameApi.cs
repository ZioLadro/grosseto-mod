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

    public static Vector3 PlayerPosition => Player.Local.PlayerBasePosition;

    public static void TeleportPlayer(Vector3 position) =>
        PlayerSingleton<PlayerMovement>.Instance.Teleport(position, true);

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

    public static void Notify(string text)
    {
        if (Singleton<NotificationsManager>.InstanceExists)
            Singleton<NotificationsManager>.Instance.SendNotification("Grosseto", text, null, 6f, true);
    }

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

    /// <summary>Owned properties and businesses.</summary>
    public static List<Property> OwnedPlaces()
    {
        var places = new List<Property>();
        var properties = Property.OwnedProperties;
        for (var i = 0; properties != null && i < properties.Count; i++) places.Add(properties[i]);
        var businesses = Business.OwnedBusinesses;
        for (var i = 0; businesses != null && i < businesses.Count; i++) places.Add(businesses[i]);
        places.RemoveAll(p => p == null);
        return places.GroupBy(p => p.PropertyCode).Select(g => g.First()).ToList();
    }

    /// <summary>Absolute game minutes, see <see cref="GameClock"/>.</summary>
    public static int Minute => GameClock.Absolute(S1API.GameTime.TimeManager.ElapsedDays, S1API.GameTime.TimeManager.CurrentTime);

    /// <summary>What the player has put on sale in the phone's product app, or everything discovered if nothing is.</summary>
    public static List<ProductOption> ProductsOnSale()
    {
        var products = S1API.Products.ProductManager.ListedProducts;
        if (products.Length == 0) products = S1API.Products.ProductManager.DiscoveredProducts;
        return products.Select(p => new ProductOption(p.ID, p.Name, p.PrimaryDrugType.ToString(), p.MarketValue)).ToList();
    }

    public static float Cash => Money.GetCashBalance();

    /// <summary>Takes the money, or takes nothing and returns false.</summary>
    public static bool TryTakeCash(int amount)
    {
        if (amount <= 0 || Money.GetCashBalance() < amount) return false;
        Money.ChangeCashBalance(-amount, true, false);
        return true;
    }

    public static void GiveCash(int amount) => Money.ChangeCashBalance(amount, true, false);

    public static bool TryGiveItem(Il2CppScheduleOne.ItemFramework.ItemInstance item)
    {
        var inventory = PlayerSingleton<PlayerInventory>.Instance;
        if (!inventory.CanItemFitInInventory(item, 1)) return false;
        inventory.AddItemToInventory(item);
        return true;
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
