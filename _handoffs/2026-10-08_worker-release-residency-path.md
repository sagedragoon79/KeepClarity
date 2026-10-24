# Staff by Mastery misses buildings that house their workers

**Date:** October 8, 2026
**From:** the WotW thread, answering the question in
`WardenOfTheWilds/_handoffs/2026-10-08_relocation-mode-reset.md`
**Owner:** Keep Clarity (Staff by Mastery)

## Summary

When a hunter cabin's or fishing shack's worker count goes down, the game
releases the worker through its residency code, not through
`WorkerComponent.RemoveWorkers`. Keep Clarity's patch never sees it. This is not
specific to WotW: the panel's minus button takes the same route for every
building that houses its workers.

Line numbers below refer to
`C:\Users\saged\ClaudeCodeLocalSessions\AssemblyCSharp_Decompiled_2026-06-10\Assembly-CSharp.decompiled.cs`.

## How WotW lowers the count

WotW never fires a worker directly. `SetWorkerSlots` (in both
`HunterCabinEnhancement` and `FishingShackEnhancement`) does three things:

1. Writes `Resource.maxWorkers` through its backing field
   (`<maxWorkers>k__BackingField`) by reflection.
2. Sets `building.userDefinedMaxWorkers = target` through the public setter.
3. Calls `building.AttemptToAddMaxWorkers()` when the building is below the target.

Step 2 is what releases a worker when the target drops (Big Game Hunter → Trap
Master: 2 → 1; Angler → Creeler: 2 → 1). The panel's minus button reaches the
same setter: `Building.DecrementWorkers()` (L336623) is `userDefinedMaxWorkers--`.

## The release path

1. The `Resource.userDefinedMaxWorkers` setter (L166472) calls
   `OnUserDefinedMaxWorkersUpdated()`.
2. `EnterableBuilding.OnUserDefinedMaxWorkersUpdated` (L342667) calls
   `AssignMaxVacancyAvailable()` **first**, which sets
   `occupancyComponent.maxVacancyAvailable = userDefinedMaxWorkers`. A
   `Residence` creates a `ResidencyComponent` as its occupancy component.
3. `ResidencyComponent.OnMaxVacancyAvailableChanged` (L130948) evicts the
   excess residents. It takes residents who are **not inside** the building
   first, then those inside, each in `residents` list order (earliest claim
   first). For each one it calls `OnStructureClaimRevoked` and
   `RemoveResidencyClaim`.
4. `RemoveResidencyClaim` raises `onResidentRemoved`, and
   `ResidentsAreWorkersComponent.OnResidentRemoved` (L131128) calls
   `worker.FireWorker(...)`.
5. Only after that does `Building.OnUserDefinedMaxWorkersUpdated` (L336847) set
   `workerComponent.workerCountLimit`. The excess worker is already gone, so
   `WorkerComponent.OnWorkerCountLimitUpdated` never calls `RemoveWorkers`.

## Affected buildings

Every building that adds a `ResidentsAreWorkersComponent`: `HunterBuilding`,
`FishingShack`, `ForagerShack`, `HealersHouse`, `GuardTower`, and `Barracks`.

## Where to hook

- A prefix on `ResidencyComponent.OnMaxVacancyAvailableChanged` can choose who
  goes (for example, move the least experienced resident to the front of the
  eviction order). It only needs to act when the owner has a
  `ResidentsAreWorkersComponent`.
- Alternatively, a prefix on `EnterableBuilding.OnUserDefinedMaxWorkersUpdated`
  can release the least experienced worker through the normal path before
  vanilla's eviction runs.
- Vanilla prefers to evict a resident who isn't inside the building. Decide
  whether experience should override that preference.

## Relocated buildings and their workers

Vanilla doesn't carry workers across a relocation. `RelocationData` has no
worker list, and the relocation copies only `userDefinedMaxWorkers` (plus work
area, priorities, and similar settings) into the new building's
`ConstructionData` (L118694). The old building keeps its workers during the
teardown; they're released when it's destroyed, and the new building hires
whoever is free when it's built.

To give a relocated building its own workers back, Keep Clarity would need to
remember them, for example in a `Building.PreRelocate` postfix (vanilla calls it
on the old building when the teardown finishes), and re-hire them in a
`Building.PostRelocate` postfix or on the new building's first hire. WotW now
postfixes the same pair to carry its modes; the two postfixes don't interfere.

For a new hunter cabin or fishing shack, WotW's `SetWorkerSlots` calls
`AttemptToAddMaxWorkers()` about a frame after the building appears, so hiring
goes through the game's normal hiring and Staff by Mastery's choice applies.
