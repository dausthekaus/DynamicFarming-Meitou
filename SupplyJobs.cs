using System.Numerics;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Production;

namespace DynamicTasks;

internal sealed class SupplyJobs(ProductionSystem? production) : IJobSource
{
    internal static bool Station(MachineData data) => data.Farm == null
        && (data.IsProducer || data.IsCrafting) && data.Inputs.Count > 0;

    internal readonly record struct Trip(string Target, string Item, string? Source);

    static bool Supplying(CharacterCold cold) =>
        cold.Running is { Source: TaskSource.Job, Implicit: false, Row: TaskType.OperateStorage, Job: >= 0 } task
        && task.Job < cold.Jobs.Count && cold.Jobs[task.Job].Type == DynamicTasksMod.Supplier;

    // A normal storage job can take whatever the entire town wants and empty
    // the target's output. Suppliers take just this input and leave output alone.
    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(ProductionSystem), "FetchTownWants"),
            prefix: new HarmonyMethod(typeof(SupplyJobs), nameof(Pickup)));
        harmony.Patch(AccessTools.Method(typeof(ProductionSystem), "StartHaul"),
            prefix: new HarmonyMethod(typeof(SupplyJobs), nameof(Deliver)));
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "FetchAt")]
    static extern void Fetch(ProductionSystem system, World world, Machine machine, Machine store, string want, Inventory inv);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "Carried")]
    static extern IEnumerable<ItemInstance> Carried(ProductionSystem? _, Inventory inv, string record);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "DepositInputs")]
    static extern void Deposit(ProductionSystem? _, Inventory inv, Machine machine, List<ItemInstance> items);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "CarriesLoose")]
    static extern bool Carries(ProductionSystem? _, Inventory inv, string item);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "CanFit")]
    static extern bool Fits(ProductionSystem system, Inventory inv, string record);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "Held")]
    static extern bool Held(ProductionSystem? _, World world, Machine machine, string? item);

    static bool Pickup(ProductionSystem __instance, World world, CharacterCold cold, Machine machine,
        Machine store, string want, Inventory inv)
    {
        if (!Supplying(cold)) return true;
        if (Eligible(machine) && machine.Inputs.Any(i => Needs(i) && i.Item == want) && !store.Closed &&
            !Held(null, world, machine, machine.Output?.Recipe.Item) &&
            world.Buildings.Find(store.Site) is { Complete: true, Dismantling: false } source &&
            source.Owner == cold.Faction && world.Buildings.Find(machine.Site) is { Complete: true, Dismantling: false } target &&
            target.Owner == cold.Faction && TownLookup.KeyOf(world, source) == TownLookup.KeyOf(world, target))
            Fetch(__instance, world, machine, store, want, inv);
        return false;
    }

    static bool Deliver(World world, CharacterCold cold, Machine m, ref bool __result)
    {
        if (!Supplying(cold)) return true;
        __result = false;
        if (!Eligible(m) || Held(null, world, m, m.Output?.Recipe.Item) || cold.Inventory is not { } inv) return false;

        // Recheck the active recipe at arrival. Limit each deposit to one
        // material even if the worker had other ingredients in their bag.
        InputSlot? selected = null;
        foreach (var input in m.Inputs)
            if (Needs(input) && Carries(null, inv, input.Item)
                && (selected == null || Fraction(input) < Fraction(selected))) selected = input;
        if (selected != null)
        {
            Deposit(null, inv, m, Carried(null, inv, selected.Item).ToList());
            world.Machines.Touch();
        }
        return false;
    }

    static bool Needs(InputSlot input) =>
        input is { Rate: > 0, FillRoom: > 0, Invalid: false, Idle: false };

    static float Fraction(InputSlot input) => (input.Count + input.Level) / input.Recipe.Capacity;

    static bool Eligible(Machine m) => Station(m.Data) && !m.Broken && m.Health > 0
        && Array.Exists(m.Inputs, Needs)
        && m.Craft is not { NextCraft: null };

    public DecisionCheck CanRun(World world, int slot, int k)
    {
        if (Pick(world, slot, k) is not { } trip) return DecisionCheck.No("No machine needs available materials");
        var c = world.Characters.Cold(slot)!;
        return Supplying(c) && c.Running!.Job == k && c.OperateSite == trip.Target
            && c.HaulSite == trip.Source && (trip.Source == null || c.HaulFetch == trip.Item)
            ? DecisionCheck.Runs : DecisionCheck.Run;
    }

    public void Start(World world, int slot, int k)
    {
        if (Pick(world, slot, k) is not { } trip) return;
        var request = new TaskRequest(CharacterTask.Operate, TaskType.OperateStorage, TaskSource.Job)
            { Job = k, Site = trip.Target };
        if (TaskStart.Start(world, slot, request) != StartResult.Started) return;
        var c = world.Characters.Cold(slot)!;
        c.HaulSite = trip.Source;
        c.HaulFetch = trip.Source == null ? null : trip.Item;
    }

    public void Stop(World world, int slot, int k)
    {
        var c = world.Characters.Cold(slot)!;
        if (Supplying(c) && c.Running!.Job == k) TaskStart.End(world, slot, TaskEnd.Done);
    }

    internal Trip? Pick(World world, int slot, int k)
    {
        if (production == null || world.Characters.Cold(slot) is not { IsPlayer: true, Inventory: { } bag } c
            || (uint)k >= c.Jobs.Count || c.Jobs[k] is not { Type: DynamicTasksMod.Supplier, Site: { } home }
            || world.Buildings.Find(home) is not { } anchor || anchor.Owner != c.Faction
            || c.Medical is { Incapacitated: true } || !c.CarriedBy.IsNone || !c.Carrying.IsNone
            || CharacterFacts.GettingUp(c, world.Tick) || !ConstructionSystem.HasWorkingArm(c)
            || !PermaJobs.SwitchLets(world, c, DynamicTasksMod.Supplier)
            || !TaskStart.Eligible(world, c, TaskType.OperateStorage)) return null;

        var at = world.Characters.Next[slot].Position;
        if (Vector3.DistanceSquared(at, anchor.Position) >= ProductionSystem.JobRangeSq) return null;
        int town = TownLookup.KeyOf(world, anchor);
        bool Local(BuildSite site) => site.Complete && !site.Dismantling && site.Owner == c.Faction
            && TownLookup.KeyOf(world, site) == town
            && Vector3.DistanceSquared(site.Position, anchor.Position) < ProductionSystem.JobRangeSq
            && Vector3.DistanceSquared(at, site.Position) < ProductionSystem.JobRangeSq;

        HashSet<string> taken = [];
        for (int i = 0; i < world.Characters.HighWater; i++)
            if (i != slot && world.Characters.Cold(i) is { OperateSite: { } id } other && Supplying(other))
                taken.Add(id);

        // Index the local sources just once per decision, even when many
        // refineries need the same material. Never retain stock across ticks.
        Dictionary<string, List<(BuildSite Site, StoragePriority Priority)>> Sources()
        {
            Dictionary<string, List<(BuildSite, StoragePriority)>> index = new(StringComparer.Ordinal);
            void Add(string record, BuildSite site, StoragePriority priority)
            {
                if (priority == StoragePriority.Forbidden) return;
                if (!index.TryGetValue(record, out var entries)) index[record] = entries = [];
                if (entries.Count == 0 || entries[^1].Item1 != site) entries.Add((site, priority));
            }
            foreach (var bin in world.Machines.All)
            {
                if (bin.Closed || !(bin.Data.IsStorageBuilding || bin.Output is { Count: > 0 })
                    || world.Buildings.Find(bin.Site) is not { } site || !Local(site)) continue;
                if (bin.Data.IsStorageBuilding && bin.Storage is { } grid)
                {
                    foreach (var stack in grid.Items)
                        if (stack.Section == "main" && stack.Quantity > 0)
                            Add(stack.Record, site, world.StorageRank(world.Characters.IdOf(slot), bin.Site, StorageUse.Take, stack.Record));
                }
                else if (bin.Output is { Count: > 0 } output)
                    Add(output.Recipe.Item, site, StoragePriority.Normal);
            }
            return index;
        }

        Dictionary<string, List<(BuildSite Site, StoragePriority Priority)>>? sources = null;
        var current = Supplying(c) && c.Running!.Job == k ? c.OperateSite : null;
        Trip? best = null;
        (int, int, float, float) rank = (int.MaxValue, 0, 0, 0);
        foreach (var machine in world.Machines.All)
        {
            if (!Eligible(machine) || taken.Contains(machine.Site)
                || world.Buildings.Find(machine.Site) is not { } target || !Local(target)
                || Held(null, world, machine, machine.Output?.Recipe.Item)) continue;
            foreach (var input in machine.Inputs)
            {
                if (!Needs(input)) continue;
                string item = input.Item;
                bool carried = Carries(null, bag, item);
                string? source = null;
                float length = Vector3.Distance(at, target.Position);
                if (!carried)
                {
                    if (machine.Output is { Full: true } || !Fits(production, bag, item)) continue;
                    if (!(sources ??= Sources()).TryGetValue(item, out var choices)) continue;
                    length = float.MaxValue;
                    var priority = StoragePriority.Forbidden;
                    foreach (var (from, preference) in choices)
                    {
                        if (from.Id == target.Id || preference < priority) continue;
                        float leg = Vector3.Distance(from.Position, target.Position);
                        float trip = Vector3.Distance(at, from.Position) + leg;
                        if (leg * leg > ConstructionSystem.SourceRangeSquared || (preference == priority && trip >= length)) continue;
                        (source, length, priority) = (from.Id, trip, preference);
                    }
                    if (source == null) continue;
                }
                var route = new Trip(target.Id, item, source);
                // Keep a valid pickup or delivery in progress. After deposit the
                // machine competes with all others again, including its other inputs.
                if (target.Id == current && (carried || (c.HaulFetch == item && c.HaulSite == source))) return route;
                var score = (Machine.IsEmptyInput(input) ? 0 : 1, carried ? 0 : 1, Fraction(input), length);
                if (score.CompareTo(rank) < 0) (rank, best) = (score, route);
            }
        }
        return best;
    }
}
