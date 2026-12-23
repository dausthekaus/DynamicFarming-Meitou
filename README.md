# Dynamic Tasks for Meitou

Give a character a **Farmer** job, a **Hauler** job, or both. Each job covers an outpost and follows the character’s job priority list. Tested on MeitouClient 0.46.2.

## Installation

Extract the DynamicTasks-Meitou folder into Kenshi’s mods directory and enable it in Meitou. When upgrading from Dynamic Farming, disable the old version first. The internal mod ID and Farmer job number are unchanged so existing assignments carry over. The deployment script migrates an existing installation automatically.

## Hauler

Select one or more workers and right-click a completed automatic producer or dedicated resource storage building you own. Choose **Assign hauler**. The building identifies the outpost. It does not limit the worker to a single product.

Workers collect from automatic producers only when the output slot is full. They look for a dedicated container that lists the product, has room and belongs to the same faction and outpost. For example, a full automatic well sends water to a water tank. Workers skip manual stations, general chests and partial batches. They use normal inventory capacity and walking, and another hauler can claim a different machine.

The job prefers short trips by straight-line distance. If no valid trip is available, the next job can run. A partial remainder waits for the output to fill again. Other jobs and the game’s automatic hauling may still move products independently.

## Farmer

1. Select one or more characters and right-click a completed farm you own.
2. Choose **Assign farmer**. Place **Farmer** where you want it in the job queue. Shift is optional.

The farm you click identifies the outpost. Assigning the job again changes the outpost without adding another entry. If you dismantle the selected farm, each assigned farmer automatically switches to a nearby farm in the same outpost and keeps their queue position.

If no farms remain, another nearby building you own keeps the link to the outpost. Farmers can work lower-priority jobs while you rebuild. If you remove the entire outpost or no suitable building remains within job range, use **Assign farmer** again. The same applies to jobs that had already lost their reference before version 0.2.0.

## How farmers choose work

Farmers finish their current trip before switching. They prioritize ripe crops at risk, then watering, then clearing dead crops. Straight-line distance breaks ties. The game handles water supplies, storage, automatic hauling and operator limits. Larger plots can take several workers.

## Build and test

Use Bash, Python 3 and the .NET 11 SDK. Run `./build.sh` with the official Meitou 0.46.2 assemblies in `~/.local/share/Meitou/versions/0.46.2`, or export `MeitouDirectory` pointing to an extracted client. The checks simulate two outposts, harvesting, watering, multiple workers, queue priorities, save data, dismantling and rebuilding.

The distributable is `artifacts/DynamicTasks-Meitou.zip`. Run `./deploy.sh` to install the verified files in the Steam Kenshi mods folder. Pass a different mods directory as the first argument if needed. Deployment preserves the active mod list.

Job types 27431 and 27432 use Meitou’s job API. The mod calls `ProductionSystem.OperateBlocked` and `ProductionSystem.Offers` through `UnsafeAccessor` and patches `ConstructionSystem.Remove` through Meitou’s shared Harmony instance. Check these signatures when updating the client.
