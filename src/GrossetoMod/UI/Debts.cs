using GrossetoMod.Game;
using Il2CppScheduleOne.ItemFramework;
using UnityEngine;

namespace GrossetoMod.UI;

/// <summary>Things that belong to the player but do not fit in the pockets now: given back as soon as they do.</summary>
internal sealed class Debts
{
    private readonly List<ItemInstance> _owed = new();
    private float _next;

    public void Add(IEnumerable<ItemInstance> items) => _owed.AddRange(items);
    public void Forget() => _owed.Clear();

    public void Update()
    {
        if (_owed.Count == 0 || Time.unscaledTime < _next || GameApi.PlayerIncapacitated) return;
        _next = Time.unscaledTime + 2f;
        _owed.RemoveAll(GameApi.TryGiveAll);
    }
}
