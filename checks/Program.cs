using Meitou.Simulation.Saving;
using Meitou.Data.Save;
using DynamicFarming;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;
using System.Numerics;

var data = new FcsFile();
FcsRecord Record(string id, FcsRecordType type)
{
    var r = new FcsRecord { StringId = id, Name = id, Flags = 16, RecordType = type };
    data.Records.Add(r);
    return r;
}
Record("water", FcsRecordType.Item);
Record("grain", FcsRecordType.Item);
var crop = Record("crop", FcsRecordType.FarmData);
crop.Ints["amount"] = 4;
crop.Floats["minimum fertility"] = -1;
crop.Floats["growth time"] = 5;
crop.Floats["harvest time"] = 48;
crop.Floats["death time"] = 8;
crop.Floats["consumption rate"] = 24;
crop.Floats["harvest rate"] = 256;
crop.Floats["output per plant"] = 2;
crop.Floats["green"] = 1;
var fn = Record("grow", FcsRecordType.BuildingFunctionality);
fn.Ints["function"] = MachineData.MineFunction;
fn.Ints["stat used"] = (int)StatsEnumerated.Farming;
fn.Ints["world resource mining"] = MachineData.GroundResource;
fn.Ints["max operators"] = 1;
fn.References["consumes"] = [new("water", 10, 0, 0)];
fn.References["produces"] = [new("grain", 20, 0, 0)];
var plot = Record("field", FcsRecordType.Building);
plot.References["functionality"] = [new("grow", 0, 0, 0)];
plot.References["farm data"] = [new("crop", 0, 0, 0)];
var db = new GameDatabase();
db.Apply(data, "test.mod");
var ground = new OpenGroundWalkability((x,z) => 300);
var constants = GameConstants.Default;
var items = new ItemFactory(db, constants);
var production = new ProductionSystem(db, constants, BodyOptions.Default, items, null);
FarmingMod.Install(new HarmonyLib.Harmony("farmer.checks"));
var construction = new ConstructionSystem(db, constants, BodyOptions.Default, items, [], "team");
var jobs = new FarmingJobs(production);
var extensions = new SimulationExtensions();
extensions.JobTypes.Add(FarmingMod.Farmer, "test");
extensions.JobOffers.Add(new(FarmingMod.Farmer, ["field"], "Assign farmer", ModJobTakers.People));
using var world = new World(new WorldSettings { Seed = 17, Threads = 1, PublishSnapshots = false }, ground,
    [new PlayerSystem { Extensions = extensions }, new MovementSystem(new PathService(ground, true)), construction, production, jobs]);
world.Player.Faction = 2;
var origin = new Vector3(1000, 300, 2000);
var town = world.Buildings.AddTown(origin, 2);
var other = world.Buildings.AddTown(origin + Vector3.UnitX * 5000, 2);
Machine Plant(string id, int x, int owner = 2, int? baseId = null)
{
    var site = new BuildSite { Id = id, Record = "field", Owner = owner, Town = baseId ?? town.Number,
        Position = origin + Vector3.UnitX * x, Complete = true, Materials = [] };
    world.Buildings.Add(site);
    var machine = production.Ensure(world, site)!;
    machine.Inputs[0].Count = 5;
    return machine;
}
var first = Plant("near", 0);
Plant("foreign", 1, 3).Farm.Growth = 1;
Plant("remote", 5000, 2, other.Number).Farm.Growth = 1;
var squad = new Squad { Id = world.Squads.NextId(), TemplateId = "team", Faction = 2 };
world.Squads.Add(squad);
var arm = new BodyPartTemplate { Name = "Left Arm", StringId = "arm", Type = BodyPartType.Arm, CollapsePart = 4 };
var race = new RaceData { Name = "worker", StringId = "worker", Anatomy = [new(arm, 100, 100)] };
CharacterCold Hire()
{
    var worker = new CharacterCold { IsPlayer = true, Faction = 2, Race = race, Name = "Farmer", Stats = new(),
        Inventory = new(), Medical = MedicalState.Create(race, 50), SquadId = squad.Id };
    worker.Stats[StatsEnumerated.Farming] = 100;
    var id = world.Characters.Spawn(new CharacterHot { Position = origin, WalkSpeed = 15, MaxSpeed = 40 }, worker, 0);
    squad.Members.Add(id);
    if (squad.Leader.IsNone) squad.Leader = id;
    world.Commands.Enqueue(new AddJob([id], FarmingMod.Farmer, first.Site) { Tick = world.Tick });
    return worker;
}
var farmer = Hire();
world.RunTick();
void Check(bool condition, string label)
{
    if (!condition) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}
Check(farmer.Jobs.Count == 1, "accept job through AddJob");
Check(jobs.Pick(world, 0, 0) == null, "ignore growing, foreign and other-town crops");
var next = Plant("new", 35);
next.Farm.Growth = 1;
Check(jobs.Pick(world, 0, 0) == "new", "discover new ripe plot");
first.Farm.Growth = 1;
Check(jobs.Pick(world, 0, 0) == "near", "break ties by distance");
next.Farm.Death = 0.1f;
Check(jobs.Pick(world, 0, 0) == "new", "prioritize crop at risk");
var second = Hire();
world.RunTicks(25);
Check(new HashSet<string>{farmer.OperateSite,second.OperateSite}.SetEquals(["near","new"]), "split workers by capacity");
world.RunTicks(500);
Check(next.Output.Count > 0 && first.Output.Count > 0, "harvest both crops");
world.Commands.Enqueue(new RemoveJob(squad.Members[1], 0) { Tick = world.Tick });
world.RunTicks(5);
Check(second.Jobs.Count == 0, "remove job");
var left = Plant("third", 10);
var right = Plant("fourth", 65);
left.Farm.Growth = right.Farm.Growth = 1;
world.RunTicks(3200);
Check(left.Output.Count > 0 && right.Output.Count > 0, "single worker switches plots");
var dry = Plant("dry", 10);
dry.Inputs[0].Count = 0;
farmer.Inventory.Add(items.Create("water", 1)!);
world.RunTicks(150);
Check(dry.Inputs[0].Level > 0 && !dry.HasEmptyInputs, "water a dry field");
Check(jobs.Pick(world, 0, 0) == null, "yield when done");
world.Commands.Enqueue(new AddJob([squad.Leader], Meitou.Data.Gameplay.Ai.TaskType.OperateMachinery, "remote") { Tick = world.Tick });
world.RunTicks(45);
Check(farmer.OperateSite == "remote", "fall through to a lower-priority manual job");
CharacterCold RoundTrip()
{
    var ai = new FcsRecord();
    PermaJobSave.Write(ai, farmer, world.Buildings, new Dictionary<string, FcsRecord>(), modJobs: extensions.JobTypes);
    var loaded = new CharacterCold();
    PermaJobSave.Read(ai, null, loaded, world.Buildings, new SaveGame(new SaveFile { Records = { new FcsRecord { RecordType = FcsRecordType.Camera } } }).BuildHandles(),
        new Dictionary<FcsRecord, string>(), new HashSet<string>(), extensions.JobTypes);
    return loaded;
}
var loaded = RoundTrip();
Check(loaded.Jobs.Count == 2 && loaded.Jobs[0].Type == FarmingMod.Farmer && loaded.Jobs[0].Site == first.Site
    && loaded.Jobs[1].Site == "remote", "save and reload the job, anchor and queue order");

void Dismantle(string id)
{
    world.Commands.Enqueue(new ConfirmDismantle(id) { Tick = world.Tick });
    world.RunTick();
    Check(world.Buildings.Find(id) == null, "dismantle " + id);
}
Dismantle(first.Site);
Check(farmer.Jobs[0].Site == left.Site && farmer.Jobs[1].Site == "remote",
    "move to nearest friendly farm in the same town without changing priorities");
Dismantle(left.Site);
Check(farmer.Jobs[0].Site == dry.Site, "repeat automatic reassignment");
next.Farm.Growth = 1;
world.RunTicks(45);
Check(farmer.OperateSite == next.Site, "continue farming after dismantling");
Check(world.Buildings.Towns.Count == 2, "keep the test outposts separate");
world.Buildings.Add(new BuildSite { Id = "shed", Record = "shed", Owner = 2, Town = town.Number,
    Position = origin, Complete = true, Materials = [] });
Dismantle(dry.Site);
Check(farmer.Jobs[0].Site == next.Site, "prefer another farm over a closer shed");
Dismantle(next.Site);
Dismantle(right.Site);
Check(farmer.Jobs[0].Site == "shed" && jobs.Pick(world, 0, 0) == null, "wait in the original base with no farms");
var waiting = RoundTrip();
Check(waiting.Jobs[0].Site == "shed" && waiting.Jobs[1].Site == "remote", "persist the outpost while farms are absent");
var rebuilt = Plant("rebuilt", 30);
rebuilt.Farm.Growth = 1;
world.RunTicks(60);
Check(farmer.OperateSite == rebuilt.Site, "resume when a new farm is built");
