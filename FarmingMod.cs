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

namespace DynamicFarming;

public sealed class FarmingMod : IMod
{
    internal const TaskType Farmer = (TaskType)27431;

    public void Initialize(ModContext context)
    {
        var farms = context.Data.OfType(FcsRecordType.Building)
            .Where(b => b.GetReferences("farm data").Count > 0 && MachineData.From(context.Data, b)?.Farm != null)
            .Select(b => b.StringId).ToArray();
        context.AddJobType(Farmer, "Agricultor", _ => "Granjas de la base");
        if (farms.Length > 0)
            context.AddJobOffer(new(Farmer, farms, "Asignar agricultor", ModJobTakers.People));
        context.AddSystem("farmer", ctx => new FarmingJobs(ctx.Find<ProductionSystem>()),
            SystemAnchor.AfterPart(StandardParts.Production));
        context.Log($"Dynamic Farming: {farms.Length} farm types.");
    }
}

internal sealed class FarmingJobs(ProductionSystem? production) : ITickSystem, IChooserOwner, IJobSource
{
    public void Register(ChooserRegistry chooser) => chooser.Jobs(FarmingMod.Farmer, this);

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
            || (uint)k >= worker.Jobs.Count || worker.Jobs[k] is not { Type: FarmingMod.Farmer, Site: { } home }
            || world.Buildings.Find(home) is not { } anchor || anchor.Owner != worker.Faction
            || worker.Medical is { Incapacitated: true } || !worker.CarriedBy.IsNone || !worker.Carrying.IsNone
            || CharacterFacts.GettingUp(worker, world.Tick) || !PermaJobs.SwitchLets(world, worker, FarmingMod.Farmer)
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
