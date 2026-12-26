using GrossetoMod.Core.Clients;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;

namespace GrossetoMod.Game;

/// <summary>The packaged doses of one product the player is carrying, read once.</summary>
internal sealed class ProductStock
{
    private readonly List<ItemSlot> _slots = new();
    private readonly List<PackageStack> _stacks = new();
    private readonly List<string> _names = new();
    private readonly string _productId;

    public ProductStock(string productId)
    {
        _productId = productId;
        var slots = PlayerSingleton<PlayerInventory>.Instance.GetAllInventorySlots();
        for (var i = 0; i < slots.Count; i++)
        {
            var product = Product(slots[i]);
            if (product == null || slots[i].IsLocked || slots[i].IsRemovalLocked) continue;
            _slots.Add(slots[i]);
            _stacks.Add(new PackageStack(product.AppliedPackaging.Quantity, slots[i].Quantity, (int)product.Quality));
            _names.Add(product.AppliedPackaging.Name);
        }
    }

    /// <summary>Debug: puts single packaged doses in the inventory.</summary>
    public static bool TryGive(string productId, int quantity, int quality) =>
        Create(productId, quantity, quality) is { } product && GameApi.TryGiveItem(product);

    /// <summary>Debug: single packaged doses, or null for an unknown product.</summary>
    public static ProductItemInstance? Create(string productId, int quantity, int quality)
    {
        var definition = Il2CppScheduleOne.Registry.GetItem(productId)?.TryCast<ProductDefinition>();
        var packaging = definition?.ValidPackaging.FirstOrDefault(p => p != null && p.Quantity == 1);
        var product = definition?.GetDefaultInstance(quantity)?.TryCast<ProductItemInstance>();
        if (packaging == null || product == null) return null;
        product.SetQuality((EQuality)quality);
        product.SetPackaging(packaging);
        return product;
    }

    public int[]? Plan(int needed, int minQuality) => HandoverPlan.Find(_stacks, needed, minQuality);

    public string Describe(int[] plan) =>
        string.Join(", ", Enumerable.Range(0, plan.Length).Where(i => plan[i] > 0).Select(i => $"{plan[i]} x {_names[i]}"));

    /// <summary>Removes the packages, or nothing if the inventory has changed since. Returns the lowest quality taken.</summary>
    public bool TryTake(int[] plan, out int quality)
    {
        quality = int.MaxValue;
        for (var i = 0; i < plan.Length; i++)
        {
            if (plan[i] == 0) continue;
            var product = Product(_slots[i]);
            if (product == null || _slots[i].Quantity < plan[i] || (int)product.Quality != _stacks[i].Quality
                || product.AppliedPackaging.Quantity != _stacks[i].Units) return false;
            quality = Math.Min(quality, _stacks[i].Quality);
        }
        for (var i = 0; i < plan.Length; i++)
            if (plan[i] > 0) _slots[i].ChangeQuantity(-plan[i], false);
        return true;
    }

    private ProductItemInstance? Product(ItemSlot slot)
    {
        var product = slot?.ItemInstance?.TryCast<ProductItemInstance>();
        return product != null && product.ID == _productId && product.AppliedPackaging != null ? product : null;
    }
}
