using HarmonyLib;
using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Construction;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;

namespace DynamicTasks;

public sealed class DynamicTasksMod : IMod
{
    internal const TaskType Supplier = (TaskType)27433;
    internal const TaskType Hauler = (TaskType)27432;
    internal const TaskType Farmer = (TaskType)27431;

    internal static void Install(Harmony harmony)
    {
        ProductionCalls.Bind();
        SupplyJobs.Install(harmony);
        harmony.Patch(AccessTools.Method(typeof(ConstructionSystem), "Remove", [typeof(World), typeof(BuildSite)]),
            prefix: new HarmonyMethod(typeof(FarmingJobs), nameof(FarmingJobs.BeforeRemoval)));

    }

    public void Initialize(ModContext context)
    {
        var farms = context.Data.OfType(FcsRecordType.Building)
            .Where(b => b.GetReferences("farm data").Count > 0 && MachineData.From(context.Data, b)?.Farm != null)
            .Select(b => b.StringId).ToArray();
        var stations = context.Data.OfType(FcsRecordType.Building)
            .Where(b => MachineData.From(context.Data, b) is { } data && HaulingJobs.Station(data))
            .Select(b => b.StringId).ToArray();
        var targets = context.Data.OfType(FcsRecordType.Building)
            .Where(b => MachineData.From(context.Data, b) is { } data && SupplyJobs.Station(data))
            .Select(b => b.StringId).ToArray();
        Install(context.Harmony);
        context.AddJobType(Supplier, "Supplier", _ => "Machine inputs");
        if (targets.Length > 0)
            context.AddJobOffer(new(Supplier, targets, "Assign supplier", ModJobTakers.People));
        context.AddJobType(Hauler, "Hauler", _ => "Farms and automatic machines");
        if (stations.Length > 0)
            context.AddJobOffer(new(Hauler, stations, "Assign hauler", ModJobTakers.People));
        context.AddJobType(Farmer, "Farmer", _ => "Outpost farms");
        if (farms.Length > 0)
            context.AddJobOffer(new(Farmer, farms, "Assign farmer", ModJobTakers.People));
        context.AddSystem("farmer", ctx => new FarmingJobs(ctx.Find<ProductionSystem>()),
            SystemAnchor.AfterPart(StandardParts.Production));
        context.Log($"Dynamic Tasks: {farms.Length} farm types, {stations.Length} hauling station types, {targets.Length} supply targets.");
    }
}

internal sealed class FarmingJobs(ProductionSystem? production) : ITickSystem, IChooserOwner, IJobSource
{
    public void Register(ChooserRegistry chooser)
    {
        chooser.Jobs(DynamicTasksMod.Farmer, this);
        chooser.Jobs(DynamicTasksMod.Supplier, new SupplyJobs(production));
        chooser.Jobs(DynamicTasksMod.Hauler, new HaulingJobs(production));
    }

    // Construction can remove the town itself after removing its last building.
    // Resolve membership while the original site and town are still registered.
    internal static void BeforeRemoval(World world, BuildSite site)
    {
        string? farm = null, haul = null, supply = null;
        var characters = world.Characters;
        for (int slot = 0; slot < characters.HighWater; slot++)
        {
            if (characters.Cold(slot) is not { IsPlayer: true } worker || worker.Faction != site.Owner) continue;
            for (int k = 0; k < worker.Jobs.Count; k++)
            {
                var job = worker.Jobs[k];
                if (job.Site != site.Id) continue;
                var replacement = job.Type switch
                {
                    DynamicTasksMod.Farmer => farm ??= Replacement(world, site, job.Type),
                    DynamicTasksMod.Hauler => haul ??= Replacement(world, site, job.Type),
                    DynamicTasksMod.Supplier => supply ??= Replacement(world, site, job.Type),
                    _ => null
                };
                if (replacement == null) continue;
                worker.Jobs[k] = job with { Site = replacement };
                DecisionSystem.Request(worker);
            }
        }
    }

    static string? Replacement(World world, BuildSite old, TaskType type)
    {
        var town = TownLookup.KeyOf(world, old);
        string? best = null;
        // Any surviving building can keep the town association across saves
        // while the player rebuilds the last farm.
        (int, float) rank = (int.MaxValue, 0);
        foreach (var candidate in world.Buildings.All)
        {
            if (candidate.Id == old.Id || candidate.Owner != old.Owner || candidate.Dismantling
                || candidate.WallParent != null || TownLookup.KeyOf(world, candidate) != town) continue;
            float distance = Vector3.DistanceSquared(old.Position, candidate.Position);
            if (distance >= ProductionSystem.JobRangeSq) continue;
            var machine = world.Machines.Find(candidate.Id);
            bool relevant = machine != null && (type switch
            {
                DynamicTasksMod.Supplier => SupplyJobs.Station(machine.Data),
                DynamicTasksMod.Hauler => HaulingJobs.Station(machine.Data),
                _ => machine.Farm != null
            });
            var score = (candidate.Complete ? relevant ? 0 : 1 : 2, distance);
            if (score.CompareTo(rank) < 0) (rank, best) = (score, candidate.Id);
        }
        return best;
    }

    // Use the same staffing, supply, power and storage rules as a manual farm job.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OperateBlocked")]
    static extern JobStuck? Blocked(ProductionSystem system, World world, int slot, BuildSite site,
        string id, Machine machine, CharacterCold worker, HaulReach? reach);

    static bool Working(CharacterCold worker, int k) =>
        worker.Running is { Source: TaskSource.Job, Implicit: false, Row: TaskType.OperateMachinery } task
        && task.Job == k && worker.OperateSite != null;

    public DecisionCheck CanRun(World world, int slot, int k)
    {
        var site = Pick(world, slot, k);
        if (site == null) return DecisionCheck.No("No available farm");
        var worker = world.Characters.Cold(slot)!;
        return Working(worker, k) && worker.OperateSite == site ? DecisionCheck.Runs : DecisionCheck.Run;
    }

    public void Start(World world, int slot, int k)
    {
        if (Pick(world, slot, k) is not { } site) return;
        TaskStart.Start(world, slot, new TaskRequest(CharacterTask.Operate, TaskType.OperateMachinery, TaskSource.Job)
            { Job = k, Site = site });
    }

    public void Stop(World world, int slot, int k)
    {
        if (Working(world.Characters.Cold(slot)!, k)) TaskStart.End(world, slot, TaskEnd.Done);
    }

    internal string? Pick(World world, int slot, int k)
    {
        if (production == null || world.Characters.Cold(slot) is not { IsPlayer: true } worker
            || (uint)k >= worker.Jobs.Count || worker.Jobs[k] is not { Type: DynamicTasksMod.Farmer, Site: { } home }
            || world.Buildings.Find(home) is not { } anchor || anchor.Owner != worker.Faction
            || worker.Medical is { Incapacitated: true } || !worker.CarriedBy.IsNone || !worker.Carrying.IsNone
            || CharacterFacts.GettingUp(worker, world.Tick) || !PermaJobs.SwitchLets(world, worker, DynamicTasksMod.Farmer)
            || !TaskStart.Eligible(world, worker, TaskType.OperateMachinery)) return null;

        var at = world.Characters.Next[slot].Position;
        if (Vector3.DistanceSquared(at, anchor.Position) >= ProductionSystem.JobRangeSq) return null;
        var town = TownLookup.KeyOf(world, anchor);
        var current = Working(worker, k) ? worker.OperateSite : null;
        string? best = null;
        (int, float, float) rank = (int.MaxValue, 0, 0);
        foreach (var m in world.Machines.All)
        {
            if (m.Farm is not { } f || world.Buildings.Find(m.Site) is not { Complete: true } site
                || site.Owner != worker.Faction || TownLookup.KeyOf(world, site) != town) continue;
            float distance = Vector3.DistanceSquared(at, site.Position);
            if (distance >= ProductionSystem.JobRangeSq ||
                Vector3.DistanceSquared(anchor.Position, site.Position) >= ProductionSystem.JobRangeSq) continue;
            bool dead = f.Death >= m.Data.Farm!.DeathThreshold;
            bool ripe = !dead && f.Growth >= 1;
            if (!dead && !ripe && !m.HasEmptyInputs) continue;
            if (Blocked(production, world, slot, site, site.Id, m, worker, null) != null) continue;
            // Finish a trip before switching. Registry order breaks exact ties deterministically.
            if (site.Id == current) return current;
            var score = (ripe ? 0 : dead ? 2 : 1, ripe ? -f.Death / m.Data.Farm.DeathThreshold : 0, distance);
            if (score.CompareTo(rank) < 0) (rank, best) = (score, site.Id);
        }
        return best;
    }
}
