using Meitou.Simulation.Saving;
using Meitou.Data.Save;
using DynamicTasks;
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
var wellFn = Record("pump", FcsRecordType.BuildingFunctionality);
wellFn.Ints["function"] = MachineData.MineFunction;
wellFn.Ints["max operators"] = 0;
wellFn.Floats["production mult"] = 0.00001f;
wellFn.References["produces"] = [new("water", 5, 0, 0)];
var well = Record("well", FcsRecordType.Building);
well.References["functionality"] = [new("pump", 0, 0, 0)];
var manual = Record("manual", FcsRecordType.Building);
manual.Ints["max operators"] = 1;
manual.References["functionality"] = [new("pump", 0, 0, 0)];
Record("store", FcsRecordType.BuildingFunctionality).Ints["function"] = MachineData.ResourceStorageFunction;
foreach (var (id, limit) in new[] { ("tank", "water"), ("silo", "grain"), ("bin", "ore"), ("flour-bin", "flour") })
{
    var box = Record(id, FcsRecordType.Building);
    box.References["functionality"] = [new("store", 0, 0, 0)];
    box.Bools["has inventory"] = true;
    box.Ints["storage size width"] = box.Ints["storage size height"] = 4;
    box.Floats["stackable bonus mult"] = 10;
    box.References["limit inventory"] = [new(limit, 0, 0, 0)];
}
Record("ore", FcsRecordType.Item);
Record("metal", FcsRecordType.Item);
var mine = Record("mine-fn", FcsRecordType.BuildingFunctionality);
mine.Ints["function"] = MachineData.MineFunction;
mine.Ints["max operators"] = 1;
mine.References["produces"] = [new("ore", 20, 0, 0)];
Record("mine", FcsRecordType.Building).References["functionality"] = [new("mine-fn", 0, 0, 0)];
foreach (var name in new[] { "automatic", "bench", "mixed" })
{
    var function = Record(name + "-fn", FcsRecordType.BuildingFunctionality);
    function.Ints["function"] = MachineData.RefineryFunction;
    function.Ints["max operators"] = name == "automatic" ? 0 : 1;
    function.Floats["production mult"] = 0.00001f;
    function.References["consumes"] = [new("ore", 5, 100, 0)];
    if (name == "mixed") function.References["consumes"].Add(new("water", 10, 100, 0));
    function.References["produces"] = [new("metal", 10, 0, 0)];
    Record(name, FcsRecordType.Building).References["functionality"] = [new(name + "-fn", 0, 0, 0)];
}
Record("flour", FcsRecordType.Item);
Record("bread", FcsRecordType.Item);
var ovenFn = Record("oven-fn", FcsRecordType.BuildingFunctionality);
ovenFn.Ints["function"] = MachineData.RefineryFunction;
ovenFn.Ints["max operators"] = 0;
ovenFn.Floats["production mult"] = 0.00001f;
ovenFn.References["consumes"] = [new("flour", 5, 100, 0), new("water", 5, 25, 0)];
ovenFn.References["produces"] = [new("bread", 10, 0, 0)];
Record("oven", FcsRecordType.Building).References["functionality"] = [new("oven-fn", 0, 0, 0)];
var db = new GameDatabase();
db.Apply(data, "test.mod");
var ground = new OpenGroundWalkability((x,z) => 300);
var constants = GameConstants.Default;
var items = new ItemFactory(db, constants);
var production = new ProductionSystem(db, constants, BodyOptions.Default, items, null);
DynamicTasksMod.Install(new HarmonyLib.Harmony("farmer.checks"));
var construction = new ConstructionSystem(db, constants, BodyOptions.Default, items, [], "team");
var jobs = new FarmingJobs(production);
var extensions = new SimulationExtensions();
extensions.JobTypes.Add(DynamicTasksMod.Farmer, "test");
extensions.JobOffers.Add(new(DynamicTasksMod.Farmer, ["field"], "Assign farmer", ModJobTakers.People));
extensions.JobTypes.Add(DynamicTasksMod.Hauler, "Hauler");
extensions.JobOffers.Add(new(DynamicTasksMod.Hauler, ["well", "tank"], "Assign hauler", ModJobTakers.People));
extensions.JobTypes.Add(DynamicTasksMod.Supplier, "Supplier");
extensions.JobOffers.Add(new(DynamicTasksMod.Supplier, ["automatic", "bench", "mixed", "oven"], "Assign supplier", ModJobTakers.People));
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
    world.Commands.Enqueue(new AddJob([id], DynamicTasksMod.Farmer, first.Site) { Tick = world.Tick });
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
CharacterCold RoundTrip(CharacterCold worker)
{
    var ai = new FcsRecord();
    PermaJobSave.Write(ai, worker, world.Buildings, new Dictionary<string, FcsRecord>(), modJobs: extensions.JobTypes);
    var loaded = new CharacterCold();
    PermaJobSave.Read(ai, null, loaded, world.Buildings, new SaveGame(new SaveFile { Records = { new FcsRecord { RecordType = FcsRecordType.Camera } } }).BuildHandles(),
        new Dictionary<FcsRecord, string>(), new HashSet<string>(), extensions.JobTypes);
    return loaded;
}
var loaded = RoundTrip(farmer);
Check(loaded.Jobs.Count == 2 && loaded.Jobs[0].Type == DynamicTasksMod.Farmer && loaded.Jobs[0].Site == first.Site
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
var waiting = RoundTrip(farmer);
Check(waiting.Jobs[0].Site == "shed" && waiting.Jobs[1].Site == "remote", "persist the outpost while farms are absent");
var rebuilt = Plant("rebuilt", 30);
rebuilt.Farm.Growth = 1;
world.RunTicks(60);
Check(farmer.OperateSite == rebuilt.Site, "resume when a new farm is built");

Machine Place(string record, int x, int owner = 2, int? baseId = null)
{
    var site = new BuildSite { Id = record + x, Record = record, Owner = owner, Town = baseId ?? town.Number,
        Position = origin + Vector3.UnitX * x, Complete = true, Materials = [] };
    world.Buildings.Add(site);
    return production.Ensure(world, site)!;
}
var hauler = new HaulingJobs(production);
var pump = Place("well", 120);
var silo = Place("silo", 90);
Place("manual", 10).Output.Count = 5;
Place("well", 5, 3).Output.Count = 5;
Place("well", 7, 2, other.Number).Output.Count = 5;
var partial = Place("well", 180);
partial.Output.Count = 4;
world.Commands.Enqueue(new AddJob([squad.Members[1]], DynamicTasksMod.Hauler, pump.Site) { Tick = world.Tick });
world.RunTick();
Check(second.Jobs.Count == 1 && second.Jobs[0].Type == DynamicTasksMod.Hauler, "assign hauler from a machine");
pump.Output.Count = 5;
Check(hauler.Pick(world, 1, 0) == null, "reject incompatible storage");
Place("tank", 100, 3);
Place("tank", 110, 2, other.Number);
Check(hauler.Pick(world, 1, 0) == null, "reject foreign and other-town storage");
var tank = Place("tank", 200);
Check(hauler.Pick(world, 1, 0) == new HaulingJobs.Trip(pump.Site, tank.Site), "only full automatic outputs, even with closer partial output");
world.RunTicks(30);
Check(second.HaulSite == pump.Site && second.HaulTo == tank.Site, "start real pickup trip");
world.RunTicks(450);
int Water(Machine m) => m.Storage.All().Where(i => i.Record == "water").Sum(i => i.Quantity);
Check(Water(tank) == 5 && pump.Output.Count == 0 && partial.Output.Count == 4, "deliver full output and leave partial batches untouched");
Check(hauler.Pick(world, 1, 0) == null, "ignore partial and manual machines");
for (int i = 0; i < 500 && tank.Storage.Add(items.Create("water", 1)!); i++) { }
pump.Output.Count = 5;
Check(hauler.Pick(world, 1, 0) == null, "skip full storage");
var spare = Place("tank", 300);
Check(hauler.Pick(world, 1, 0)?.Destination == spare.Site, "find another compatible tank");
var third = Hire();
world.RunTick();
world.Commands.Enqueue(new RemoveJob(squad.Members[2], 0) { Tick = world.Tick });
world.Commands.Enqueue(new AddJob([squad.Members[2]], DynamicTasksMod.Hauler, spare.Site) { Tick = world.Tick });
partial.Output.Count = 5;
world.RunTicks(35);
Check(third.Jobs.Count == 1 && third.Jobs[0].Site == spare.Site, "assign hauler from storage");
Check(second.HaulSite == spare.Site && partial.Output.Count == 0 && third.HaulSite == pump.Site, "claim separate sources");
world.RunTicks(700);
Check(Water(spare) == 10 && partial.Output.Count == 0 && pump.Output.Count == 0, "two haulers deliver without duplication");
Dismantle(pump.Site);
Check(second.Jobs[0].Site == silo.Site, "replace dismantled hauler anchor in same base");
var lastTank = Place("tank", 670);
var fresh = Place("well", 650);
fresh.Output.Count = 5;
world.RunTicks(30);
Check(new[]{second, third}.Count(c => c.HaulSite == fresh.Site) == 1, "only one hauler claims a full output");
world.RunTicks(850);
Check(Water(lastTank) == 5 && fresh.Output.Count == 0, "collect from new machine after dismantling");

rebuilt.Output.Count = 14;
Check(hauler.Pick(world, 1, 0) == null, "skip farm below 75 percent");
rebuilt.Output.Count = 15;
Check(hauler.Pick(world, 1, 0)?.Source == rebuilt.Site, "collect at exactly 75 percent");
world.RunTicks(950);
Check(silo.Storage.All().Sum(i => i.Quantity) + rebuilt.Output.Count == 15 && rebuilt.Output.Count < 15,
    "deliver crops to the silo without duplication");
var supplier = new SupplyJobs(production);
var refinery = Place("automatic", 30);
var bench = Place("bench", 80);
Check(!SupplyJobs.Station(rebuilt.Data), "exclude farms from supplier jobs");
var fourth = Hire();
world.RunTick();
world.Commands.Enqueue(new AddJob([squad.Members[3]], DynamicTasksMod.Supplier, refinery.Site) { Tick = world.Tick });
world.RunTick();
Check(fourth.Jobs.Count == 1 && fourth.Jobs[0].Type == DynamicTasksMod.Supplier, "assign supplier");
void Stock(Machine m, int count)
{
    for (int i = 0; i < count; i++) CheckAdd(m.Storage.Add(items.Create("ore", 1)!));
    static void CheckAdd(bool ok) { if (!ok) throw new Exception("Failed to stock bin"); }
}
Stock(Place("bin", 10, 3), 2);
Stock(Place("bin", 15, 2, other.Number), 2);
Check(supplier.Pick(world, 3, 0) == null, "reject foreign and remote supply sources");
var bin = Place("bin", 200);
Stock(bin, 10);
Check(supplier.Pick(world, 3, 0)?.Source == bin.Site, "find compatible local raw materials");
world.RunTicks(1500);
Check(refinery.Inputs[0].Count > 0 && bench.Inputs[0].Count > 0, "supply both automatic and manual stations");
Check(bench.Output.Count == 0, "leave manual production to the operator");
Check(supplier.Pick(world, 3, 0) == null, "yield when no supply is available");
Check(RoundTrip(fourth).Jobs[0].Type == DynamicTasksMod.Supplier, "persist supplier through save and load");
var fifth = Hire();
world.RunTick();
world.Commands.Enqueue(new AddJob([squad.Members[4]], DynamicTasksMod.Supplier, bench.Site) { Tick = world.Tick });
refinery.Inputs[0].Count = 0;
refinery.Inputs[0].Level = 0;
bench.Inputs[0].Count = 0;
var drill = Place("mine", 520);
drill.Output.Count = 12;
world.RunTicks(45);
Check(new HashSet<string>{fourth.OperateSite, fifth.OperateSite}.SetEquals([bench.Site, refinery.Site]),
    "two suppliers claim separate stations");
world.RunTicks(1400);
Check(bench.Inputs[0].Count == 5 && refinery.Inputs[0].Count >= 4 && drill.Output.Count >= 1,
    "take only needed materials from a producer");
Dismantle(refinery.Site);
Check(fourth.Jobs[0].Site == bench.Site, "reassign supplier after dismantling");

// Keep one existing Supplier assignment active and add a new two-input oven.
world.Commands.Enqueue(new RemoveJob(squad.Members[4], 0) { Tick = world.Tick });
world.RunTicks(10);
var oven = Place("oven", 230);
var flour = oven.Inputs.Single(i => i.Item == "flour");
var water = oven.Inputs.Single(i => i.Item == "water");
Check(SupplyJobs.Station(oven.Data) && oven.Data.IsAutomatic, "offer Supplier on an automatic bread oven");
Check(supplier.Pick(world, 3, 0)?.Item == "water", "fetch available water even without flour");
world.RunTicks(750);
Check(water.Count + water.Level > 0 && flour.Count == 0, "supply second slot first");
Check(supplier.Pick(world, 3, 0) == null, "yield when only missing ingredient is unavailable");
var flourBox = Place("flour-bin", 370);
for (int i = 0; i < 10; i++)
    if (!flourBox.Storage.Add(items.Create("flour", 1)!)) throw new Exception("Cannot stock flour");
Check(supplier.Pick(world, 3, 0)?.Item == "flour", "resume when flour appears");
world.RunTicks(700);
Check(flour.Count + flour.Level > 0 && water.Count + water.Level > 0, "supply both ingredients");

// Stock both sources at once. Every return must drop off the previous
// ingredient before the next pickup, even if both are available.
flour.Count = water.Count = 0;
flour.Level = water.Level = 0;
var fetched = new HashSet<string>();
bool combined = false;
for (int tick = 0; tick < 1500; tick++)
{
    world.RunTick();
    var cargo = fourth.Inventory.All().Where(i => i.Record is "water" or "flour").Select(i => i.Record).Distinct().ToArray();
    combined |= cargo.Length > 1;
    fetched.UnionWith(cargo);
    if (flour.Count > 0 && water.Count > 0) break;
}
Check(!combined && fetched.SetEquals(["water", "flour"]) && flour.Count > 0 && water.Count > 0,
    "two separate trips for an empty oven");
world.RunTicks(60);
Dismantle(oven.Site);
foreach (var stack in fourth.Inventory.All().ToArray()) fourth.Inventory.Remove(stack);
world.RunTicks(30);
var mixed = Place("mixed", 50);
Check(SupplyJobs.Station(mixed.Data) && !mixed.Data.IsAutomatic, "support manual multi-input stations");
mixed.Inputs.Single(i => i.Item == "ore").Count = 2;
mixed.Inputs.Single(i => i.Item == "water").Count = 3;
Check(supplier.Pick(world, 3, 0) is { Item: "water", Source: not null }, "prefer 3/10 over 2/5");
mixed.Inputs.Single(i => i.Item == "water").Idle = true;
Check(supplier.Pick(world, 3, 0)?.Item == "ore", "skip inactive recipe slots");
mixed.Inputs.Single(i => i.Item == "water").Idle = false;
mixed.Inputs.Single(i => i.Item == "ore").Count = 0;
Check(supplier.Pick(world, 3, 0)?.Item == "ore", "prioritize empty over partially filled inputs");
drill.Output.Count = 0;
Check(supplier.Pick(world, 3, 0)?.Item == "water", "skip unavailable first ingredient");
world.RunTicks(900);
Check(mixed.Inputs.Single(i => i.Item == "water").Count == 10 && mixed.Output.Count == 0,
    "top up a manual station without operating it");
