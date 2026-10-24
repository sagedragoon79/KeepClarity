# EP Workplace Mastery now has an effect for every job

**Date:** October 15, 2026
**From:** the Essential Provisions thread
**Status in EP:** SHIPPED in EP v1.7.0 (October 21, 2026). Keep Clarity can now ship
changes that use the new getters; still guard them reflectively for older EP builds.

## What changed in EP

Workplace Mastery used to speed up only crafting and gathering. Every job now improves with
tenure, on its own scale, up to a cap at 25 years:

| Jobs | Effect at the cap |
|---|---|
| Crafting, gathering, field work (unchanged) | Up to 25% faster |
| Builder, Miner, Fisherman | Up to 25% faster building, more ore, faster catches |
| Healer, Teacher, Scholar, Rat Catcher | Up to 10% faster |
| Priest, Publican, Librarian | Up to 10% more spirituality or entertainment |
| Grocer | Walks up to 10% faster |
| Guildmaster, Groomer | Up to 10% stronger guild bonus, more pet births |
| Trader | Up to 5% better prices, paused while Merchant's Gambit is on |
| Soldier, Guard, Hunter | Up to 10% more damage; soldiers and guards take up to 10% less (separate toggle) |

## What Keep Clarity should change

1. **The mastery readout overstates most of the new jobs.** `WorkInfoApi.GetMasteryBonusPercent`
   still reports the work-rate scale for every job, so a 25-year teacher shows "+25%" while
   lessons only run 10% faster. Its meaning is unchanged on purpose, per the contract.
2. **Two new members, both additive and reflective-safe:**
   - `string WorkInfoApi.GetMasteryEffectText(Villager)`: short English text such as
     "Teaches 6% faster" or "Works 12% faster". Returns "" when there's no effect.
   - `float WorkInfoApi.GetMasteryEffectPercent(Villager)`: the same effect in percentage
     points on the job's own scale.
   Prefer the text when the member exists, and fall back to the old number for older EP builds.
   The text is English; translate it in Keep Clarity's term table if you want.
3. **Setting text changed.** The `EnableWorkplaceMastery` description and tooltip are new, and
   there's a new sub-setting, `WorkplaceMasteryCombat` ("Mastery in Combat"). Update the language
   packs for both.

Staff by Mastery is unaffected: tenure and its ranking work exactly as before.
