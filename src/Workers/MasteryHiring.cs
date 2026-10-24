using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace FFUIOverhaul.Workers
{
    /// <summary>
    /// Staff by Mastery: the game's own hiring and releasing, made to respect
    /// Essential Provisions' Workplace Mastery. Hiring takes the free laborer
    /// with the most mastery in the job; releasing lets the least experienced
    /// worker go. Whenever mastery doesn't separate the candidates, the game
    /// chooses exactly as it always has.
    ///
    /// Three choke points:
    ///   - ResourceManager.SwapOccupation(from, to) — every laborer draft
    ///     (Laborer→job: a building's + button and automatic hires, an empty-slot
    ///     click, the Professions screen, the farmer pool) and every profession-
    ///     level release (job→Laborer: the Professions screen's −, a crop field's
    ///     farmer −, the game's automatic swaps). Vanilla takes the last healthy
    ///     candidate it walks past.
    ///   - WorkerComponent.RemoveWorkers(n) — a building's worker count going
    ///     down. Vanilla drops the newest workers (it removes from the end of
    ///     the list).
    ///   - ResidencyComponent.OnMaxVacancyAvailableChanged — the same for a
    ///     building that houses its workers: the count going down evicts a
    ///     resident, which fires them before RemoveWorkers would run.
    ///
    /// A moved or upgraded building also gets its own workers back first
    /// (RelocationCrew).
    /// Soldiers keep the game's own rules.
    /// </summary>
    internal static class MasteryStaffing
    {
        /// <summary>Below this a job would display as +0%; not a real difference.</summary>
        internal const float MinMastery = 0.05f;

        private static bool _loggedError;

        internal static bool Enabled =>
            FFUIOverhaulMod.EnableMasteryStaffing != null
            && FFUIOverhaulMod.EnableMasteryStaffing.Value
            && EpMastery.Active;

        /// <summary>A job a villager holds at a workplace (or the farmer pool).
        /// Soldiers are drafted by the game's own age/sex rule; the rest aren't
        /// trades.</summary>
        internal static bool IsTrade(VillagerOccupation.Occupation occ)
        {
            switch (occ)
            {
                case VillagerOccupation.Occupation.None:
                case VillagerOccupation.Occupation.Laborer:
                case VillagerOccupation.Occupation.Builder:
                case VillagerOccupation.Occupation.Soldier:
                case VillagerOccupation.Occupation.TransitionToSoldier:
                case VillagerOccupation.Occupation.Child:
                case VillagerOccupation.Occupation.Deserter:
                case VillagerOccupation.Occupation.Disabled:
                    return false;
                default:
                    return true;
            }
        }

        internal static bool IsUnwell(Villager v) =>
            (v.immuneSystem != null && v.immuneSystem.isBedridden)
            || (v.combatComp != null && v.combatComp.isWounded);

        internal static void LogOnce(string msg)
        {
            if (_loggedError) return;
            _loggedError = true;
            FFUIOverhaulMod.Log.Warning("[StaffByMastery] " + msg);
        }
    }

    /// <summary>
    /// ResourceManager.SwapOccupation: pick the villager, then finish the swap
    /// exactly as the original does (SetOccupation + VillagerOccupationSwappedEvent)
    /// and skip it. When this has no pick, the original runs untouched.
    /// </summary>
    [HarmonyPatch(typeof(ResourceManager), nameof(ResourceManager.SwapOccupation))]
    public class PatchSwapOccupationByMastery
    {
        public static bool Prefix(ResourceManager __instance,
            VillagerOccupation.Occupation fromOccupation,
            VillagerOccupation.Occupation toOccupation,
            ref Villager __result)
        {
            Villager? pick;
            bool hiring;
            try
            {
                if (!MasteryStaffing.Enabled) return true;
                if (fromOccupation == VillagerOccupation.Occupation.Laborer && MasteryStaffing.IsTrade(toOccupation))
                {
                    hiring = true;
                    pick = BestLaborerFor(__instance, toOccupation);
                }
                else if (toOccupation == VillagerOccupation.Occupation.Laborer && MasteryStaffing.IsTrade(fromOccupation))
                {
                    hiring = false;
                    pick = LeastExperienced(__instance, fromOccupation);
                }
                else return true;
            }
            catch (Exception e)
            {
                // Nothing has changed yet, so the game's own pick is a safe fallback.
                MasteryStaffing.LogOnce("pick failed: " + e.Message);
                return true;
            }
            if (pick == null) return true;

            // Read before the swap: afterwards the villager is in the new job.
            string job = (hiring ? toOccupation : fromOccupation).ToString();
            float pct = EpMastery.For(pick, job);

            try
            {
                pick.SetOccupation(toOccupation);
            }
            catch (Exception e)
            {
                MasteryStaffing.LogOnce("swap failed: " + e.Message);
                // Unchanged means nothing happened; let the game try its own pick.
                if (pick.GetOccupation() == fromOccupation) return true;
            }

            // From here the swap HAS happened, so the original must not run and
            // swap a second villager — whatever happens below.
            try
            {
                UnitySingleton<GameManager>.Instance?.eventManager?.Raise(new VillagerOccupationSwappedEvent(pick));
                FFUIOverhaulMod.Log.Msg(hiring
                    ? $"[StaffByMastery] {pick.villagerName} hired as {job} (+{pct:0.#}% mastery)."
                    : $"[StaffByMastery] {pick.villagerName} released from {job}, the least experienced (+{pct:0.#}% mastery).");
            }
            catch (Exception e) { MasteryStaffing.LogOnce("swap event: " + e.Message); }
            __result = pick;
            return false;
        }

        /// <summary>The healthy, educated free laborer with the most mastery in
        /// <paramref name="job"/>, provided it's that laborer's best trade.
        /// Null if there is none — then the game picks.</summary>
        private static Villager? BestLaborerFor(ResourceManager rm, VillagerOccupation.Occupation job)
        {
            var education = UnitySingleton<GameManager>.Instance?.educationManager;
            if (rm == null || rm.villagersRO == null || education == null) return null;

            string jobName = job.ToString();   // EP names jobs by their enum name
            Villager? best = null;
            float bestPct = 0f;

            foreach (var v in rm.villagersRO)
            {
                if (v == null || v.isDead) continue;
                if (v.GetOccupation() != VillagerOccupation.Occupation.Laborer) continue;
                if (v.villagerHealth != null && v.villagerHealth.hasHadAGoodRun) continue;   // the game never drafts these
                if (!education.IsEducatedForOccupation(v, job)) continue;
                // The game takes the sick or wounded only when nobody else is
                // free; leave that case to it.
                if (MasteryStaffing.IsUnwell(v)) continue;

                float pct = EpMastery.For(v, jobName);
                if (pct < MasteryStaffing.MinMastery || pct <= bestPct) continue;
                if (!IsBestTrade(v, jobName, pct)) continue;

                best = v;
                bestPct = pct;
            }
            return best;
        }

        /// <summary>The worker in <paramref name="job"/> with the least mastery in
        /// it. Null (the game picks) when any worker in it is sick or wounded —
        /// the game releases those first, and that's worth keeping — or when
        /// mastery doesn't separate anyone. Ties go to the one the game would have
        /// picked: the last in the villager list.</summary>
        private static Villager? LeastExperienced(ResourceManager rm, VillagerOccupation.Occupation job)
        {
            if (rm == null || rm.villagersRO == null) return null;

            string jobName = job.ToString();
            Villager? least = null;
            float leastPct = float.MaxValue, mostPct = float.MinValue;

            foreach (var v in rm.villagersRO)
            {
                if (v == null || v.isDead) continue;
                if (v.GetOccupation() != job) continue;
                if (v.villagerHealth != null && v.villagerHealth.hasHadAGoodRun) continue;   // the game skips these too
                if (MasteryStaffing.IsUnwell(v)) return null;

                float pct = EpMastery.Current(v);
                if (pct > mostPct) mostPct = pct;
                if (pct <= leastPct) { least = v; leastPct = pct; }
            }
            // Nobody stands out: releasing the game's own pick changes nothing.
            if (least == null || mostPct - leastPct < MasteryStaffing.MinMastery) return null;
            return least;
        }

        /// <summary>True if no other trade beats <paramref name="pct"/> for this
        /// villager. EP returns jobs best-first; Laborer and Builder are skipped,
        /// since the game moves villagers through both on its own.</summary>
        private static bool IsBestTrade(Villager v, string jobName, float pct)
        {
            var names = EpMastery.TopNames(v, 64);
            var pcts = EpMastery.TopPercents(v, 64);
            for (int i = 0; i < names.Length && i < pcts.Length; i++)
            {
                if (names[i] == "Laborer" || names[i] == "Builder") continue;
                return names[i] == jobName || pcts[i] <= pct;   // first real trade: this job, or a tie with it
            }
            return true;
        }
    }

    /// <summary>
    /// A building's worker count going down: WorkerComponent.RemoveWorkers drops
    /// workers from the END of its list, newest first. This reorders the list
    /// first so the least experienced are at the end; the game then removes them
    /// exactly as before. Ties keep the game's order, so with no mastery in play
    /// nothing changes. The list is edited in place: workersRO wraps the same
    /// List, and no game code gives a worker a role by position.
    /// </summary>
    [HarmonyPatch(typeof(WorkerComponent), nameof(WorkerComponent.RemoveWorkers))]
    public class PatchReleaseLeastExperienced
    {
        private static PropertyInfo? _workersProp;

        public static void Prefix(WorkerComponent __instance, int numToRemove)
        {
            try
            {
                if (numToRemove <= 0 || __instance == null || !MasteryStaffing.Enabled) return;
                if (!(__instance.ownerPlaceOfWork is Building building) || !MasteryStaffing.IsTrade(building.employmentOccupation)) return;

                if (_workersProp == null) _workersProp = AccessTools.Property(typeof(WorkerComponent), "workers");
                if (!(_workersProp?.GetValue(__instance) is List<IWorker> list)) return;
                int n = list.Count;
                if (numToRemove >= n) return;   // everyone goes; order doesn't matter

                var mastery = new float[n];
                for (int i = 0; i < n; i++)
                    mastery[i] = list[i] is Villager v ? EpMastery.Current(v) : float.MaxValue;   // non-villagers stay

                // Take the numToRemove lowest; on a tie the later index, as the game would.
                var byLeast = new List<int>(n);
                for (int i = 0; i < n; i++) byLeast.Add(i);
                byLeast.Sort((a, b) =>
                {
                    int c = mastery[a].CompareTo(mastery[b]);
                    return c != 0 ? c : b.CompareTo(a);
                });
                var leaving = new HashSet<int>();
                for (int k = 0; k < numToRemove; k++) leaving.Add(byLeast[k]);

                // Already the game's own choice (the last numToRemove)? Nothing to do.
                bool same = true;
                for (int i = n - numToRemove; i < n; i++) if (!leaving.Contains(i)) { same = false; break; }
                if (same) return;

                var reordered = new List<IWorker>(n);
                for (int i = 0; i < n; i++) if (!leaving.Contains(i)) reordered.Add(list[i]);
                for (int i = 0; i < n; i++)
                {
                    if (!leaving.Contains(i)) continue;
                    reordered.Add(list[i]);
                    if (list[i] is Villager v)
                        FFUIOverhaulMod.Log.Msg($"[StaffByMastery] {building.displayName}: releasing {v.villagerName}, the least experienced (+{mastery[i]:0.#}% mastery), instead of the newest worker.");
                }
                list.Clear();
                list.AddRange(reordered);
            }
            catch (Exception e) { MasteryStaffing.LogOnce("release order failed: " + e.Message); }
        }
    }

    /// <summary>
    /// Buildings that house their workers (hunter cabins, fishing shacks,
    /// forager shacks, healer's houses, guard towers) let a worker go by
    /// evicting a resident when their count goes down: the − button, or a WotW
    /// mode with fewer slots. The eviction fires the worker before the worker
    /// limit drops, so RemoveWorkers never runs. The game evicts residents who
    /// are away first, then those inside, earliest arrival first. This evicts
    /// the least experienced instead, with the same calls; the original then
    /// finds nobody left to evict. Ties keep the game's order.
    /// </summary>
    [HarmonyPatch(typeof(ResidencyComponent), "OnMaxVacancyAvailableChanged")]
    public class PatchEvictLeastExperienced
    {
        public static void Prefix(ResidencyComponent __instance)
        {
            try
            {
                if (__instance == null || !MasteryStaffing.Enabled) return;
                var residents = __instance.residentsRO;
                int n = residents?.Count ?? 0;
                int excess = n - __instance.maxVacancyAvailable;
                if (excess <= 0 || excess >= n) return;   // nobody goes, or everyone does
                if (__instance.GetComponent<ResidentsAreWorkersComponent>() == null) return;   // a home, not a workplace
                var owner = __instance.ownerResidence;
                if (!(owner is Building building) || !MasteryStaffing.IsTrade(building.employmentOccupation)) return;

                // The game's own order: residents who are away, then those
                // inside, then the one who stocks the house.
                var stocker = owner.residenceStocker;
                var inside = __instance.occupantsRO;
                var order = new List<IEntersStructures>(n);
                foreach (var r in residents!) if (r != stocker && !inside.Contains(r)) order.Add(r);
                foreach (var r in residents) if (r != stocker && inside.Contains(r)) order.Add(r);
                foreach (var r in residents) if (r == stocker) order.Add(r);

                string job = building.employmentOccupation.ToString();
                var mastery = new float[order.Count];
                for (int i = 0; i < order.Count; i++)
                    mastery[i] = order[i] is Villager v ? EpMastery.For(v, job) : float.MaxValue;   // non-villagers stay

                // The excess lowest go; on a tie, the one the game would pick.
                var byLeast = new List<int>(order.Count);
                for (int i = 0; i < order.Count; i++) byLeast.Add(i);
                byLeast.Sort((a, b) =>
                {
                    int c = mastery[a].CompareTo(mastery[b]);
                    return c != 0 ? c : a.CompareTo(b);
                });

                // Already the game's own choice (the first `excess`)? Let it run.
                bool same = true;
                for (int k = 0; k < excess; k++) if (byLeast[k] >= excess) { same = false; break; }
                if (same) return;

                for (int k = 0; k < excess; k++)
                {
                    int i = byLeast[k];
                    var r = order[i];
                    if (r is Villager v)
                        FFUIOverhaulMod.Log.Msg($"[StaffByMastery] {building.displayName}: releasing {v.villagerName}, the least experienced (+{mastery[i]:0.#}% mastery).");
                    r.OnStructureClaimRevoked(owner);
                    __instance.RemoveResidencyClaim(r);
                }
            }
            catch (Exception e) { MasteryStaffing.LogOnce("eviction order failed: " + e.Message); }
        }
    }

    /// <summary>
    /// A moved or upgraded building gets its own workers back.
    ///   - A move: when the old building comes down, the game fires its
    ///     workers, and they wait as laborers until the new one is built. The
    ///     game's reuse list should bring them back then, but it skips builders,
    ///     and the builder manager often drafts those same idle laborers to do
    ///     the building. The new building then hires someone else.
    ///   - An upgrade: the upgraded building hires while the old one still
    ///     stands with its crew employed, so it drafts newcomers, and the old
    ///     crew is fired a moment later when the old building comes down.
    /// This remembers who worked there and re-hires them first, most
    /// experienced first: off building duty, or out of the old building, if
    /// need be. Like the reuse list, the memory doesn't survive a save and
    /// reload in the middle of a move.
    /// </summary>
    internal static class RelocationCrew
    {
        /// <summary>How long, in game seconds, the new building keeps first claim
        /// on its old crew. WotW opens a second slot about a frame after the
        /// building appears, so the claim has to outlast the first hire.</summary>
        private const float ClaimSeconds = 120f;

        internal sealed class Claim
        {
            /// <summary>The building being replaced; still standing during an upgrade's hire.</summary>
            internal readonly Building From;
            internal readonly VillagerOccupation.Occupation Job;
            internal readonly List<Villager> Crew;
            /// <summary>"move" or "upgrade", for the log.</summary>
            internal readonly string After;
            internal float Until;

            internal Claim(Building from, VillagerOccupation.Occupation job, List<Villager> crew, string after)
            {
                From = from; Job = job; Crew = crew; After = after;
            }
        }

        // The old building's PreRelocate and the new one's PostRelocate share
        // one RelocationData, so it links the two.
        private static readonly ConditionalWeakTable<RelocationData, Claim> _byMove =
            new ConditionalWeakTable<RelocationData, Claim>();
        private static readonly ConditionalWeakTable<Building, Claim> _byBuilding =
            new ConditionalWeakTable<Building, Claim>();
        private static MethodInfo? _onSwappedWorker;

        /// <summary>Construction that replaces a building with a new one in the
        /// same job: a move or an upgrade. The game calls PreRelocate and
        /// PostRelocate for both.</summary>
        internal static bool Carries(ConstructionType type) =>
            type == ConstructionType.RELOCATE
            || type == ConstructionType.UPGRADE
            || type == ConstructionType.AUTO_UPGRADE;

        internal static void Remember(Building old, RelocationData move, ConstructionType type)
        {
            if (old == null || !MasteryStaffing.IsTrade(old.employmentOccupation) || old.workersRO == null) return;
            var crew = new List<Villager>();
            foreach (var w in old.workersRO)
                if (w is Villager v && v != null && !v.isDead) crew.Add(v);
            if (crew.Count == 0) return;
            bool moving = type == ConstructionType.RELOCATE;
            _byMove.Remove(move);
            _byMove.Add(move, new Claim(old, old.employmentOccupation, crew, moving ? "move" : "upgrade"));
            var names = new List<string>(crew.Count);
            foreach (var v in crew) names.Add(v.villagerName);
            FFUIOverhaulMod.Log.Msg(moving
                ? $"[StaffByMastery] {old.displayName} is moving; {string.Join(", ", names.ToArray())} get first claim on the new building."
                : $"[StaffByMastery] {old.displayName} is upgrading; {string.Join(", ", names.ToArray())} get first claim on the upgraded building.");
        }

        internal static void HandOver(RelocationData move, Building replacement)
        {
            if (replacement == null || !_byMove.TryGetValue(move, out var claim)) return;
            _byMove.Remove(move);
            claim.Until = UnityEngine.Time.time + ClaimSeconds;
            _byBuilding.Remove(replacement);
            _byBuilding.Add(replacement, claim);
        }

        /// <summary>This building's claim on its old crew, or null once the
        /// crew is used up or the claim has run out.</summary>
        internal static Claim? Waiting(Building b)
        {
            if (b == null || !_byBuilding.TryGetValue(b, out var claim)) return null;
            if (claim.Crew.Count == 0 || UnityEngine.Time.time > claim.Until)
            {
                _byBuilding.Remove(b);
                return null;
            }
            return claim;
        }

        /// <summary>Free to come back: fit, working nowhere but the old building,
        /// and a laborer, a builder, or still in the job.</summary>
        internal static bool CanRehire(Villager v, Claim claim)
        {
            if (v == null || v.isDead) return false;
            if (!v.placeOfWork.IsNull() && !ReferenceEquals(v.placeOfWork, claim.From)) return false;   // working somewhere else now
            if (v.villagerHealth != null && v.villagerHealth.hasHadAGoodRun) return false;   // the game never re-hires these
            if (MasteryStaffing.IsUnwell(v)) return false;   // nor the sick or wounded
            var occ = v.GetOccupation();
            return occ == VillagerOccupation.Occupation.Laborer
                || occ == VillagerOccupation.Occupation.Builder
                || occ == claim.Job;
        }

        /// <summary>The game's own last step of a hire (Building.OnSwappedWorker):
        /// take the villager on, or send them back to laborer if they don't fit.</summary>
        internal static bool Hire(Building b, Villager v)
        {
            if (_onSwappedWorker == null)
                _onSwappedWorker = AccessTools.Method(typeof(Building), "OnSwappedWorker", new[] { typeof(Villager) });
            if (_onSwappedWorker != null)
                return (bool)_onSwappedWorker.Invoke(b, new object[] { v });
            if (b.RequestToWorkAt(v)) return true;
            v.SetOccupation(VillagerOccupation.Occupation.Laborer);
            return false;
        }
    }

    /// <summary>The old building, as its move or upgrade finishes: remember who
    /// worked there.</summary>
    [HarmonyPatch(typeof(Building), nameof(Building.PreRelocate))]
    public class PatchRememberCrew
    {
        public static void Postfix(Building __instance, RelocationData relocationData, ConstructionType constructionType)
        {
            try
            {
                if (!RelocationCrew.Carries(constructionType) || relocationData == null || !MasteryStaffing.Enabled) return;
                RelocationCrew.Remember(__instance, relocationData, constructionType);
            }
            catch (Exception e) { MasteryStaffing.LogOnce("remembering a building's workers failed: " + e.Message); }
        }
    }

    /// <summary>The new building, before anything can start it hiring (WotW's
    /// own PostRelocate postfix, say): give it first claim on the old crew.</summary>
    [HarmonyPatch(typeof(Building), nameof(Building.PostRelocate))]
    public class PatchHandCrewToNewBuilding
    {
        public static void Prefix(Building __instance, RelocationData relocationData, ConstructionType constructionType)
        {
            try
            {
                if (!RelocationCrew.Carries(constructionType) || relocationData == null) return;
                RelocationCrew.HandOver(relocationData, __instance);
            }
            catch (Exception e) { MasteryStaffing.LogOnce("handing a building its old workers failed: " + e.Message); }
        }
    }

    /// <summary>
    /// Building.AddWorkers, on a moved or upgraded building: re-hire the old
    /// crew first, most experienced first, the way the game's reuse list does.
    /// A builder first goes back to laborer, as the game's own builder trim
    /// does; someone still at the old building is let go from it first, as its
    /// teardown a moment later would. The game fills any slots left over its
    /// usual way.
    /// </summary>
    [HarmonyPatch(typeof(Building), nameof(Building.AddWorkers))]
    public class PatchRehireCrewFirst
    {
        public static bool Prefix(Building __instance, VillagerOccupation.Occupation occupation,
            ref int count, ref bool __result, out bool __state)
        {
            __state = false;
            try
            {
                if (count <= 0 || !MasteryStaffing.Enabled || !MasteryStaffing.IsTrade(occupation)) return true;
                var claim = RelocationCrew.Waiting(__instance);
                if (claim == null || occupation != claim.Job) return true;
                var crew = claim.Crew;

                string job = occupation.ToString();
                var ready = new List<Villager>();
                var pct = new Dictionary<Villager, float>();
                foreach (var v in crew)
                {
                    if (!RelocationCrew.CanRehire(v, claim)) continue;
                    ready.Add(v);
                    pct[v] = EpMastery.For(v, job);
                }
                // Most experienced first; a stable sort keeps their old order on a tie.
                var rank = new Dictionary<Villager, int>();
                for (int i = 0; i < ready.Count; i++) rank[ready[i]] = i;
                ready.Sort((a, b) =>
                {
                    int c = pct[b].CompareTo(pct[a]);
                    return c != 0 ? c : rank[a].CompareTo(rank[b]);
                });

                var events = UnitySingleton<GameManager>.Instance?.eventManager;
                foreach (var v in ready)
                {
                    if (count <= 0) break;
                    crew.Remove(v);   // one try each
                    if (!v.placeOfWork.IsNull()) v.FireWorker(claim.From);   // an upgrade: still at the old building
                    var occ = v.GetOccupation();
                    if (occ == VillagerOccupation.Occupation.Builder)
                    {
                        v.SetOccupation(VillagerOccupation.Occupation.Laborer);
                        occ = VillagerOccupation.Occupation.Laborer;
                    }
                    if (occ == VillagerOccupation.Occupation.Laborer)
                    {
                        v.SetOccupation(occupation);
                        events?.Raise(new VillagerOccupationSwappedEvent(v));
                    }
                    if (!RelocationCrew.Hire(__instance, v)) continue;
                    count--;
                    __state = true;
                    FFUIOverhaulMod.Log.Msg($"[StaffByMastery] {__instance.displayName}: {v.villagerName} is back at work after the {claim.After} (+{pct[v]:0.#}% mastery).");
                }
                if (count > 0) return true;   // the game fills the rest its usual way
                __result = true;
                return false;
            }
            catch (Exception e)
            {
                // count already reflects anyone re-hired, so the game fills only the rest.
                MasteryStaffing.LogOnce("re-hiring a building's old workers failed: " + e.Message);
                return true;
            }
        }

        /// <summary>Report re-hires the original didn't see.</summary>
        public static void Postfix(ref bool __result, bool __state)
        {
            if (__state) __result = true;
        }
    }
}
