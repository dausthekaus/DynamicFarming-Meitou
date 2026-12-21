# Dynamic Farming for Meitou

Assign a single **Farmer** job to tend all farms in an outpost, including new plots. Tested with MeitouClient 0.43.2 and 0.43.0.

## Getting started

1. Enable DynamicFarming-Meitou in the Meitou launcher and load your save.
2. Select one or more characters and right-click a completed farm you own.
3. Choose **Assign farmer**. Place **Farmer** where you want it in the job queue. Shift is optional.

The farm you click identifies the outpost. Assigning the job again changes the outpost without adding another entry. If you dismantle the selected farm, each assigned farmer automatically switches to a nearby farm in the same outpost and keeps their queue position.

If no farms remain, another nearby building you own keeps the link to the outpost. Farmers can work lower-priority jobs while you rebuild. If you remove the entire outpost or no suitable building remains within job range, use **Assign farmer** again. The same applies to jobs that had already lost their reference before version 0.2.0.

## How farmers choose work

Farmers finish their current trip before switching. They prioritize ripe crops at risk, then watering, then clearing dead crops. Straight-line distance breaks ties. The game handles water supplies, storage, automatic hauling and operator limits. Larger plots can take several workers.

## Build and test

Use Bash, Python 3 and the .NET 11 SDK. Run `./build.sh` with the official Meitou 0.43.2 assemblies in `~/.local/share/Meitou/versions/0.43.2`, or export `MeitouDirectory` pointing to an extracted client. The checks simulate two outposts, harvesting, watering, multiple workers, queue priorities, save data, dismantling and rebuilding.

The distributable is `artifacts/DynamicFarming-Meitou.zip`. Run `./deploy.sh` to install the verified files in the Steam Kenshi mods folder. Pass a different mods directory as the first argument if needed. Deployment preserves the active mod list.

Job type 27431 uses Meitou’s job API. The mod calls `ProductionSystem.OperateBlocked` through `UnsafeAccessor` and patches `ConstructionSystem.Remove` through Meitou’s shared Harmony instance. Check both signatures when updating the client.
