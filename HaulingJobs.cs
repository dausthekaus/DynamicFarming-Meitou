using System.Numerics;
using System.Runtime.CompilerServices;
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

internal sealed class HaulingJobs(ProductionSystem? production) : IJobSource
{
    internal static bool Station(MachineData data) => data.Farm != null || Automatic(data) || Dedicated(data);
    static bool Ready(Machine m) => m.Output is { Count: > 0 } output && (m.Farm != null
        ? output.Recipe.Capacity > 0 && 4L * output.Count >= 3L * output.Recipe.Capacity
        : Automatic(m.Data) && output.Full);
    static bool Automatic(MachineData data) => data.IsAutomatic && data.IsProducer && data.Output != null;
    static bool Dedicated(MachineData data) => data.IsStorageBuilding && data.StorageLimit.Count > 0;

    // Native check for the item filter, available grid space and backpack capacity.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Offers")]
    static extern bool Offers(ProductionSystem system, Machine source, Machine store, Inventory inventory);

    internal readonly record struct Trip(string Source, string Destination);

    static bool Working(CharacterCold worker, int k) =>
        worker.Running is { Source: TaskSource.Job, Implicit: false, Row: TaskType.OperateStorage } task
        && task.Job == k && worker.HaulTo != null;

    public DecisionCheck CanRun(World world, int slot, int k)
    {
        var worker = world.Characters.Cold(slot)!;
        // The source is no longer full once the worker has picked up the load.
        if (Working(worker, k) && worker.HaulSite == worker.HaulTo
            && world.Buildings.Find(worker.HaulTo!) is { Complete: true } store && store.Owner == worker.Faction)
            return DecisionCheck.Runs;
        if (Pick(world, slot, k) is not { } trip) return DecisionCheck.No("No output ready for storage");
        return Working(worker, k) && worker.HaulTo == trip.Destination && worker.HaulSite == trip.Source
            ? DecisionCheck.Runs : DecisionCheck.Run;
    }

    public void Start(World world, int slot, int k)
    {
        if (Pick(world, slot, k) is not { } trip) return;
        var worker = world.Characters.Cold(slot)!;
        var request = new TaskRequest(CharacterTask.Haul, TaskType.OperateStorage, TaskSource.Job)
            { Job = k, Site = trip.Destination };
        if (TaskStart.Start(world, slot, request) != StartResult.Started) return;
        // Native storage jobs also consider loose items and partial outputs. Pin
        // the pickup leg only. Meitou handles walking, pickup and deposit.
        if (worker.HaulSite == worker.HaulTo && worker.HaulItem == null) return;
        worker.HaulItem = null;
        worker.HaulSite = trip.Source;
    }

    public void Stop(World world, int slot, int k)
    {
        if (Working(world.Characters.Cold(slot)!, k)) TaskStart.End(world, slot, TaskEnd.Done);
    }

    static HashSet<string> Claimed(World world, int slot)
    {
        HashSet<string> sources = new(StringComparer.Ordinal);
        for (int i = 0; i < world.Characters.HighWater; i++)
            if (i != slot && world.Characters.Cold(i) is { HaulTo: not null } other
                && other.HaulSite is { } site && site != other.HaulTo) sources.Add(site);
        return sources;
    }

    internal Trip? Pick(World world, int slot, int k)
    {
        if (production == null || world.Characters.Cold(slot) is not { IsPlayer: true, Inventory: { } bag } worker
            || (uint)k >= worker.Jobs.Count || worker.Jobs[k] is not { Type: DynamicTasksMod.Hauler, Site: { } home }
            || world.Buildings.Find(home) is not { } anchor || anchor.Owner != worker.Faction
            || worker.Medical is { Incapacitated: true } || !worker.CarriedBy.IsNone || !worker.Carrying.IsNone
            || CharacterFacts.GettingUp(worker, world.Tick) || !ConstructionSystem.HasWorkingArm(worker)
            || !PermaJobs.SwitchLets(world, worker, DynamicTasksMod.Hauler)
            || !TaskStart.Eligible(world, worker, TaskType.OperateStorage)) return null;

        var at = world.Characters.Next[slot].Position;
        if (Vector3.DistanceSquared(at, anchor.Position) >= ProductionSystem.JobRangeSq) return null;
        int town = TownLookup.KeyOf(world, anchor);
        bool Local(BuildSite site) => site.Complete && !site.Dismantling && site.Owner == worker.Faction
            && TownLookup.KeyOf(world, site) == town
            && Vector3.DistanceSquared(site.Position, anchor.Position) < ProductionSystem.JobRangeSq
            && Vector3.DistanceSquared(site.Position, at) < ProductionSystem.JobRangeSq;

        // Gather local storage and reservations once, only if there is a qualifying output.
        List<(Machine Machine, BuildSite Site)> Stores()
        {
            List<(Machine, BuildSite)> result = [];
            foreach (var store in world.Machines.All)
                if (store.Storage != null && !store.Closed && Dedicated(store.Data)
                    && world.Buildings.Find(store.Site) is { } site && Local(site)) result.Add((store, site));
            return result;
        }

        List<(Machine Machine, BuildSite Site)>? stores = null;
        HashSet<string>? claimed = null;
        bool running = Working(worker, k);
        Trip? best = null;
        float shortest = float.MaxValue;
        foreach (var source in world.Machines.All)
        {
            if (source.Output is not { } output || !Ready(source)
                || world.Buildings.Find(source.Site) is not { } from || !Local(from)) continue;
            float walk = Vector3.Distance(at, from.Position);
            bool current = running && worker.HaulSite == from.Id;
            if ((!current && walk >= shortest) || (claimed ??= Claimed(world, slot)).Contains(from.Id)) continue;
            foreach (var (store, to) in stores ??= Stores())
            {
                if (!store.Data.StorageLimit.Contains(output.Recipe.Item)) continue;
                float leg = Vector3.Distance(from.Position, to.Position);
                bool keep = current && worker.HaulTo == to.Id;
                if (leg * leg >= ConstructionSystem.SourceRangeSquared || (!keep && walk + leg >= shortest)
                    || !Offers(production, source, store, bag)) continue;
                if (keep) return new Trip(from.Id, to.Id);
                best = new Trip(from.Id, to.Id);
                shortest = walk + leg;
            }
        }
        return best;
    }
}
