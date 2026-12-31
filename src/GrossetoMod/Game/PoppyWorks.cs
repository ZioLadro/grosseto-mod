using GrossetoMod.Core.Pills;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.StationFramework;
using Il2CppScheduleOne.UI.Stations;
using MelonLoader;
using S1API.Internal.Abstraction;
using S1API.Saveables;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class PoppySave : Saveable
{
    private static PoppySave? _instance;

    [SaveableField("grossetomod_poppy")]
    private PoppyState _state = new();

    public PoppySave() => _instance = this;

    internal static PoppyState State
    {
        get => (_instance ??= new PoppySave())._state ??= new PoppyState();
        set => (_instance ??= new PoppySave())._state = value;
    }

    /// <summary>Before each load: a save without our file must not inherit the previous one's.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new PoppyState();
    }
}

/// <summary>
/// Pods in the drying racks and the cauldrons of the game. Both know the coca leaf by name: here they learn the pod. Tasks, times,
/// windows and employees are the game's. Always on, also with the heroin switched off: what is already at work must come out right.
/// </summary>
internal static class PoppyWorks
{
    private const string Leaf = "cocaleaf";

    private static readonly Dictionary<IntPtr, Kettle> Kettles = new();
    private static bool _restored;

    /// <summary>Whether to tell the player that pods go in too.</summary>
    public static bool Open { get; set; }

    public static void Forget()
    {
        Kettles.Clear();
        _restored = false;
    }

    /// <summary>Once the save is loaded, before others join: they are told by the game. Only the host.</summary>
    public static void Restore(MelonLogger.Instance log)
    {
        if (_restored) return;
        _restored = true;
        var state = PoppySave.State;
        var pods = 0;
        foreach (var rack in Object.FindObjectsOfType<DryingRack>())
        {
            if (!state.Racks.TryGetValue(Name(rack), out var hung) || rack.DryingOperations == null) continue;
            foreach (var one in PoppyState.Fitting(hung, rack.ItemCapacity - rack.GetTotalDryingItems()).ToList())
            {
                rack.DryingOperations.Add(new DryingOperation(HeroinId.Pod, one.Quantity, (EQuality)one.Quality, one.Time));
                pods += one.Quantity;
            }
            rack.RefreshHangingVisuals();
        }
        foreach (var cauldron in Object.FindObjectsOfType<Cauldron>())
            if (cauldron.RemainingCookTime > 0 && Of(cauldron) is { } kettle) kettle.Go(state.Cauldrons.Contains(Name(cauldron)) ? PotContent.Poppy : PotContent.Coca);
        if (pods > 0 || state.Cauldrons.Count > 0) log.Msg($"Poppy: {pods} pods back on the racks, {state.Cauldrons.Count} cauldrons at work on them");
    }

    /// <summary>When the game starts to save. Only the host.</summary>
    public static void Keep()
    {
        // Too early, nothing is back in its place: what the save says is still true.
        if (!_restored) return;
        var state = new PoppyState();
        foreach (var rack in Object.FindObjectsOfType<DryingRack>())
        {
            var hung = Hung(rack).ToList();
            if (hung.Count > 0) state.Racks[Name(rack)] = hung.Select(o => new HungPods { Quantity = o.Quantity, Quality = (int)o.StartQuality, Time = o.Time }).ToList();
        }
        foreach (var cauldron in Object.FindObjectsOfType<Cauldron>())
            if (Kettles.TryGetValue(cauldron.Pointer, out var kettle) && kettle.Work.AtWork == PotContent.Poppy) state.Cauldrons.Add(Name(cauldron));
        PoppySave.State = state;
    }

    private static string Name(Il2CppScheduleOne.EntityFramework.BuildableItem thing) => thing.GUID.ToString();

    private static IEnumerable<DryingOperation> Hung(DryingRack rack)
    {
        for (var i = 0; rack.DryingOperations != null && i < rack.DryingOperations.Count; i++)
            if (HeroinId.IsPod(rack.DryingOperations[i].ItemID)) yield return rack.DryingOperations[i];
    }

    /// <summary>Null for the one that hangs in the air while it is being placed.</summary>
    private static Kettle? Of(Cauldron cauldron)
    {
        if (Kettles.TryGetValue(cauldron.Pointer, out var known)) return known;
        if (cauldron.isGhost || cauldron.IngredientSlots == null || !Il2CppScheduleOne.Registry.ItemExists(HeroinId.PoppyBase)) return null;
        return Kettles[cauldron.Pointer] = new Kettle(cauldron);
    }

    /// <summary>One cauldron, and what of it changes with what is inside.</summary>
    private sealed class Kettle
    {
        private readonly Cauldron _cauldron;
        private readonly QualityItemDefinition _coca;
        private readonly StationItem _leaf;
        private readonly (CauldronDisplayTub Tub, Transform Leaves, Transform Pods)[] _tubs;

        public Boiling Work { get; } = new();

        public Kettle(Cauldron cauldron)
        {
            (_cauldron, _coca, _leaf) = (cauldron, cauldron.CocaineBaseDefinition, cauldron.CocaLeafPrefab);
            _tubs = new[] { cauldron.PrimaryTub, cauldron.SecondaryTub }.Select(tub =>
            {
                var pods = Object.Instantiate(tub.CocaLeafContainer.gameObject, tub.CocaLeafContainer.parent);
                pods.name = "Grosseto poppy pods";
                pods.SetActive(false);
                PoppyModels.Podify(pods);
                return (tub, tub.CocaLeafContainer, pods.transform);
            }).ToArray();
        }

        public void Go(PotContent? known = null)
        {
            Work.Start(known);
            Fit();
        }

        public void Done()
        {
            Work.Finish();
            Fit();
        }

        public void Look()
        {
            PotContent? first = null;
            foreach (var slot in _cauldron.IngredientSlots)
                if (first == null && slot.ItemInstance is { } inside && slot.Quantity > 0) first = HeroinId.IsPod(inside.ID) ? PotContent.Poppy : PotContent.Coca;
            Work.Load(first);
            Fit();
            // One kind at a time: the game would count them together.
            foreach (var slot in _cauldron.IngredientSlots)
                for (var i = 0; i < slot.HardFilters.Count; i++)
                {
                    if (slot.HardFilters[i].TryCast<ItemFilter_ID>() is not { } filter) continue;
                    filter.IDs.Clear();
                    if (first != PotContent.Poppy) filter.IDs.Add(Leaf);
                    if (first != PotContent.Coca) filter.IDs.Add(HeroinId.Pod);
                }
        }

        private void Fit()
        {
            _cauldron.CocaineBaseDefinition = Work.Makes == PotContent.Poppy ? Il2CppScheduleOne.Registry.GetItem(HeroinId.PoppyBase).Cast<QualityItemDefinition>() : _coca;
            var poppy = Work.Loaded == PotContent.Poppy;
            _cauldron.CocaLeafPrefab = poppy ? PoppyModels.ForTheCauldron(_leaf) : _leaf;
            foreach (var (tub, leaves, pods) in _tubs)
            {
                var (shown, other) = poppy ? (pods, leaves) : (leaves, pods);
                if (tub.CocaLeafContainer == shown) continue;
                tub.CocaLeafContainer = shown;
                other.gameObject.SetActive(false);
            }
        }
    }

    [HarmonyPatch(typeof(Cauldron))]
    private static class CauldronPatch
    {
        [HarmonyPatch(nameof(Cauldron.Awake)), HarmonyPostfix]
        private static void Made(Cauldron __instance) => Of(__instance)?.Look();

        /// <summary>The game runs it whenever something goes in or out, on every PC.</summary>
        [HarmonyPatch(nameof(Cauldron.UpdateIngredientVisuals)), HarmonyPrefix]
        private static void Changed(Cauldron __instance) => Of(__instance)?.Look();

        [HarmonyPatch(nameof(Cauldron.RpcLogic___StartCookOperation_4210838825)), HarmonyPostfix]
        private static void Started(Cauldron __instance) => Of(__instance)?.Go();

        [HarmonyPatch(nameof(Cauldron.RpcLogic___FinishCookOperation_2166136261)), HarmonyPostfix]
        private static void Finished(Cauldron __instance) => Of(__instance)?.Done();
    }

    [HarmonyPatch(typeof(CauldronInterface), nameof(CauldronInterface.UpdateUI))]
    private static class WindowPatch
    {
        /// <summary>The name of the ingredient, written under its slots.</summary>
        private static Il2CppTMPro.TextMeshProUGUI? Under;

        private static void Postfix(CauldronInterface __instance)
        {
            if (__instance.Cauldron is not { } cauldron || cauldron == null || Of(cauldron) is not { } kettle) return;
            var (leaf, pod) = (Il2CppScheduleOne.Registry.GetItem(Leaf).Name, Il2CppScheduleOne.Registry.GetItem(HeroinId.Pod).Name);
            var empty = true;
            foreach (var slot in cauldron.IngredientSlots) empty &= slot.Quantity == 0;
            var wanted = empty ? Open ? $"{leaf} / {pod}" : leaf : kettle.Work.Loaded == PotContent.Poppy ? pod : leaf;
            if (Under == null)
                foreach (var label in __instance.GetComponentsInChildren<Il2CppTMPro.TextMeshProUGUI>(true))
                    if (label != __instance.InstructionLabel && label.text == leaf) Under = label;
            if (Under != null && Under.text != wanted) Under.text = wanted;
            if (wanted != leaf && cauldron.GetState() == Cauldron.EState.MissingIngredients) __instance.InstructionLabel.text = __instance.InstructionLabel.text.Replace(leaf, wanted);
        }
    }

    /// <summary>Asked by the rack for what may be put in, and by the botanists for what to carry to it.</summary>
    [HarmonyPatch(typeof(ItemFilter_Dryable), nameof(ItemFilter_Dryable.IsItemDryable))]
    private static class DryPatch
    {
        private static void Postfix(ItemInstance instance, ref bool __result)
        {
            if (!__result && instance != null && HeroinId.IsPod(instance.ID) && instance.TryCast<QualityItemInstance>() is { } pod) __result = pod.Quality < EQuality.Heavenly;
        }
    }

    /// <summary>Without the mod the game would stop at a rack that dries something unknown: ours are kept in our own file.</summary>
    [HarmonyPatch(typeof(DryingRack), nameof(DryingRack.GetBaseData))]
    private static class RackPatch
    {
        private static void Postfix(BuildableItemData __result)
        {
            if (__result?.TryCast<DryingRackData>() is not { DryingOperations: { } all } data) return;
            var others = all.Where(o => o != null && !HeroinId.IsPod(o.ItemID)).ToArray();
            if (others.Length != all.Length) data.DryingOperations = new Il2CppReferenceArray<DryingOperation>(others);
        }
    }
}
