# Dynamic Tasks for Meitou

Assign **Farmer**, **Hauler** and **Supplier** individually or combine them on one character. Each job covers an outpost and follows the character’s job priority list. Tested on MeitouClient 0.59.2.

## Installation

Extract the DynamicTasks-Meitou folder into Kenshi’s mods directory and enable it in Meitou. When upgrading from Dynamic Farming, disable the old version first. The internal mod ID and Farmer job number are unchanged so existing assignments carry over. The deployment script migrates an existing installation automatically.

## Hauler

Select one or more workers and right-click a completed farm, automatic producer or dedicated resource storage building you own. Choose **Assign hauler**. The building identifies the outpost. It does not limit the worker to a single product.

Haulers collect harvested crops when a farm’s output reaches **75%** of its capacity (15 of 20, for example). Crop growth does not count. Automatic producers still need a full output slot. They look for a dedicated container that lists the product, has room and belongs to the same faction and outpost. For example, a full automatic well sends water to a water tank. Haulers skip non-farm manual stations and general chests. They use normal inventory capacity and walking, and another hauler can claim a different machine.

The job prefers short trips by straight-line distance. If no valid trip is available, the next job can run. A partial remainder waits for the applicable threshold. Other jobs and the game’s automatic hauling may still move products independently.

## Supplier

Right-click a completed single-input producer or workbench you own and choose **Assign supplier**. One assignment covers eligible stations in that outpost. A supplier can bring raw iron to an Iron Refinery or Plate Beating Station, iron plates to a Steel Refinery, and animal skins to a Leather Tanning Bench. Manual stations still need an operator to produce goods.

Suppliers use materials they already carry first. Otherwise they fetch from local resource stores or producer outputs. They can collect partial batches to meet demand independently of the Hauler thresholds. They take up to the space available in the target input and prefer empty stations over top-ups. Multiple suppliers can cover different stations.

Farms and machines with multiple input slots are excluded. Crafting benches need an active recipe. A full output blocks new fetches. If the assigned station is dismantled, the job keeps its place using another eligible station or a nearby building in the same outpost.

## Farmer

1. Select one or more characters and right-click a completed farm you own.
2. Choose **Assign farmer**. Place **Farmer** where you want it in the job queue. Shift is optional.

The farm you click identifies the outpost. Assigning the job again changes the outpost without adding another entry. If you dismantle the selected farm, each assigned farmer automatically switches to a nearby farm in the same outpost and keeps their queue position.

If no farms remain, another nearby building you own keeps the link to the outpost. Farmers can work lower-priority jobs while you rebuild. If you remove the entire outpost or no suitable building remains within job range, use **Assign farmer** again. The same applies to jobs that had already lost their reference before version 0.2.0.

## How farmers choose work

Farmers finish their current trip before switching. They prioritize ripe crops at risk, then watering, then clearing dead crops. Straight-line distance breaks ties. The game handles water supplies, storage, automatic hauling and operator limits. Larger plots can take several workers.

## Build and test

Use Bash, Python 3 and the .NET 11 SDK. Run `./build.sh` with the official Meitou 0.59.2 assemblies in `~/.local/share/Meitou/versions/0.59.2`, or export `MeitouDirectory` pointing to an extracted client. The checks simulate two outposts, harvesting, watering, crop collection thresholds, automatic and manual supply, multiple workers, queue priorities, save data, dismantling and rebuilding.

The distributable is `artifacts/DynamicTasks-Meitou.zip`. Run `./deploy.sh` to install the verified files in the Steam Kenshi mods folder. Pass a different mods directory as the first argument if needed. Deployment preserves the active mod list.

The mod keeps the original Farmer (27431) and Hauler (27432) job numbers and adds Supplier (27433). It uses Meitou’s job API and shared Harmony instance. When updating Meitou, check the internal method signatures used in DynamicTasksMod.cs, HaulingJobs.cs and SupplyJobs.cs, especially the pickup and delivery hooks.
