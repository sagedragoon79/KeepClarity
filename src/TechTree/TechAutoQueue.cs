using System.Collections.Generic;
using FFUIOverhaul.Patches;
using FFUIOverhaul.UI;
using MelonLoader;
using UnityEngine;

namespace FFUIOverhaul.TechTree
{
    /// <summary>
    /// Auto-research queue. The player adds tech node IDs (right-click in the tech
    /// tree); when KP becomes available, we spend on the topmost queued tech.
    ///
    /// Auto-walks prereqs: if the queued tech is in `Unlocked` state (prereqs not
    /// met), we recurse through `prereqNodeIds` until we find an ancestor in
    /// `PrereqsMet` state and spend there. This means queueing a Tier 4 tech with
    /// nothing else researched will auto-research the full chain.
    ///
    /// SPENDING = BUY + CONFIRM. The game splits research in two:
    /// TechTreeManager.ActivateTechOrRank only buys the rank (rank, KP, node
    /// state). The tech's effects, its buildings in the build menu, and the next
    /// tier unlock all happen later, in UITechTreeOverview's Confirm step
    /// (UndoOrConfirmCachedTechTreeNodeInfo) — or on the next save load. The
    /// window only confirms ranks bought while it's OPEN. So a rank this queue
    /// buys with the tree closed must be confirmed here (<see cref="ApplyPurchase"/>),
    /// or its bonus is missing and its building stays locked until a reload.
    /// Ranks bought while the tree is open are left to the window's own
    /// Confirm/Undo, exactly like a manual click, so nothing applies twice.
    /// </summary>
    public static class TechAutoQueue
    {
        private static readonly List<int> _queue = new();

        public static IReadOnlyList<int> Queue => _queue;
        public static int Count => _queue.Count;

        public static int IndexOf(int id) => _queue.IndexOf(id);
        public static bool Contains(int id) => _queue.Contains(id);

        /// <summary>
        /// Returns the id of the node that auto-spend would target next — i.e.
        /// the deepest PrereqsMet ancestor in the prereq chain of the topmost
        /// non-completed queue item. Used by pin widgets to show a "currently
        /// being researched" marker on prereq nodes that aren't in the queue.
        /// Returns -1 if no spend target is available (queue empty, target
        /// already Active, or no PrereqsMet ancestor exists).
        /// </summary>
        public static int GetActiveSpendTarget()
        {
            var gm = UnitySingleton<GameManager>.Instance;
            var tm = gm?.techTreeManager;
            if (tm == null) return -1;
            foreach (int id in _queue)
            {
                int found = FindActivePrereqId(tm, id);
                if (found >= 0) return found;
            }
            return -1;
        }

        private static int FindActivePrereqId(TechTreeManager tm, int id)
        {
            if (!Utils.TechNodeCompat.Get(tm, id, out var state,
                out int numRanks, out int curRank, out int[]? prereqIds)) return -1;
            if (state == TechTreeNodeData.State.Active || curRank >= numRanks) return -1;
            if (state == TechTreeNodeData.State.PrereqsMet) return id;
            if (prereqIds != null)
            {
                foreach (int p in prereqIds)
                {
                    int found = FindActivePrereqId(tm, p);
                    if (found >= 0) return found;
                }
            }
            return -1;
        }

        // Persistence format (per-town scoped):
        //   townKey1=id1,id2|townKey2=id3,id4|...
        // Without the per-town key, queue entries leaked across towns — the
        // pref is global to the mod install, not the town. The key is the town's
        // save folder (SaveIdentity.TownKey), the same for its manual saves and
        // autosaves. Older versions keyed on the raw SaveManager.activeSaveFileName
        // ("Town_ts/Town" for a manual save, "Town_ts/AutoSave 1" for an autosave,
        // null after every autosave), so a queue seemed to vanish between saves;
        // Load() migrates those legacy entries to the town key.
        private static string _loadedForSave = "__never__";

        private static string CurrentSaveName()
        {
            // Empty until the player loads or starts a save (main menu).
            return FFUIOverhaul.Utils.SaveIdentity.TownKey();
        }

        // A legacy per-save entry of this town: its folder, a separator, a save name.
        private static bool IsLegacyKeyOf(string key, string townKey) =>
            townKey.Length > 0 && key.Length > townKey.Length
            && key.StartsWith(townKey, System.StringComparison.Ordinal)
            && (key[townKey.Length] == '/' || key[townKey.Length] == '\\');

        public static void EnsureLoadedForCurrentSave()
        {
            var name = CurrentSaveName();
            // Don't load (or clear) while the save name is still blank — right
            // after a load it's empty for a beat, and loading then would wipe the
            // queue to 0 until the real name resolves (markers/spend flicker off).
            if (string.IsNullOrEmpty(name)) return;
            if (name == _loadedForSave) return;
            Load();
        }

        public static void Load()
        {
            _queue.Clear();
            _loadedForSave = CurrentSaveName();
            var raw = FFUIOverhaulMod.TechResearchQueue?.Value ?? "";
            if (string.IsNullOrEmpty(raw)) return;

            // Legacy format: flat CSV "id1,id2,id3" with no per-save key.
            // Drop it on first load — these IDs probably belong to whatever
            // save was open when v1.1.0 first wrote them, and we can't know
            // which one. Cleaner to start fresh than carry the wrong queue.
            if (raw.IndexOf('|') < 0 && raw.IndexOf('=') < 0)
            {
                FFUIOverhaulMod.TechResearchQueue!.Value = "";
                MelonPreferences.Save();
                return;
            }

            // An entry under the town key wins. Otherwise adopt this town's legacy
            // per-save entry (non-empty preferred; Save() appends, so the last one is
            // the most recently written) and re-store it under the town key below.
            string? current = null, legacy = null;
            foreach (var entry in raw.Split('|'))
            {
                int eq = entry.IndexOf('=');
                if (eq <= 0) continue;
                var key = entry.Substring(0, eq);
                var ids = entry.Substring(eq + 1);
                if (key == _loadedForSave) { current = ids; break; }
                if (IsLegacyKeyOf(key, _loadedForSave) && ids.Trim().Length > 0) legacy = ids;
            }
            var stored = current ?? legacy;
            if (stored != null)
                foreach (var part in stored.Split(','))
                    if (int.TryParse(part.Trim(), out int id)) _queue.Add(id);
            if (current == null && legacy != null) Save();   // migrate: write under the town key, drop the legacy entries

            // Markers may have been attached (tech tree open) before the queue
            // loaded; refresh now so they appear the instant the queue resolves.
            TechNodePinWidget.RefreshAll();
            TechQueueStrip.RefreshText();
        }

        private static void Save()
        {
            if (FFUIOverhaulMod.TechResearchQueue == null) return;
            var name = CurrentSaveName();
            if (string.IsNullOrEmpty(name)) return; // main menu / no save active

            // Rebuild the dict: keep all other towns' entries, swap in ours (and
            // drop this town's legacy per-save entries, now folded into the town key).
            var raw = FFUIOverhaulMod.TechResearchQueue.Value ?? "";
            var entries = new List<string>();
            if (!string.IsNullOrEmpty(raw) && (raw.IndexOf('|') >= 0 || raw.IndexOf('=') >= 0))
            {
                foreach (var entry in raw.Split('|'))
                {
                    int eq = entry.IndexOf('=');
                    if (eq <= 0) continue;
                    var key = entry.Substring(0, eq);
                    if (key == name || IsLegacyKeyOf(key, name)) continue; // we're about to write this one
                    entries.Add(entry);
                }
            }
            if (_queue.Count > 0)
                entries.Add(name + "=" + string.Join(",", _queue));

            FFUIOverhaulMod.TechResearchQueue.Value = string.Join("|", entries);
            MelonPreferences.Save();
            _loadedForSave = name;
        }

        public static void Toggle(int id)
        {
            if (id < 0) return;
            EnsureLoadedForCurrentSave();
            if (_queue.Contains(id))
                _queue.Remove(id);
            else
                _queue.Add(id);
            Save();
            TechNodePinWidget.RefreshAll();
            TechQueueStrip.RefreshText();
            // Spend any KP banked before the queue was set up. The
            // AddKnowledgePoints postfix only catches new awards, not retro.
            // A pin placed in the open tree spends at once, like a manual click;
            // the window then shows it as a change to confirm or undo.
            TrySpendAll(userInitiated: true);
        }

        public static void Clear()
        {
            _queue.Clear();
            Save();
            TechNodePinWidget.RefreshAll();
            TechQueueStrip.RefreshText();
        }

        /// <summary>
        /// Spend every available knowledge point on the queue (with prereq walking).
        /// Returns the number of points actually spent.
        ///
        /// Background callers (the KP-award hook, the overlay's 1 s check) wait
        /// while the tech tree is open: its Undo refunds points through
        /// AddKnowledgePoints mid-loop, and spending then would buy ranks the
        /// Undo is busy restoring. The tree's close hook spends them instead.
        /// </summary>
        public static int TrySpendAll(bool userInitiated = false)
        {
            EnsureLoadedForCurrentSave();
            var gm = UnitySingleton<GameManager>.Instance;
            var tm = gm?.techTreeManager;
            if (tm == null || _queue.Count == 0) return 0;
            if (!userInitiated && IsTreeOpen(tm)) return 0;

            int spent = 0;
            bool changed = true;
            // Each loop: prune completed items, then try to spend one. If we spent,
            // loop again (the queue could now point at the next item).
            while (changed)
            {
                changed = false;
                PruneCompleted(tm);
                if (tm.knowledgePoints <= 0 || _queue.Count == 0) break;

                _waitingForPoints = false;
                foreach (int targetId in _queue)
                {
                    if (_waitingForPoints) break;   // an earlier item is saving up; don't spend past it
                    if (TrySpendForTarget(tm, targetId))
                    {
                        spent++;
                        changed = true;
                        break;
                    }
                }
            }

            if (spent > 0)
            {
                Save();
                TechNodePinWidget.RefreshAll();
            TechQueueStrip.RefreshText();
            }
            return spent;
        }

        private static void PruneCompleted(TechTreeManager tm)
        {
            for (int i = _queue.Count - 1; i >= 0; i--)
            {
                int id = _queue[i];
                if (!Utils.TechNodeCompat.Get(tm, id, out var state, out int numRanks, out int curRank, out _))
                {
                    _queue.RemoveAt(i); // node doesn't exist — drop it
                    continue;
                }
                if (state == TechTreeNodeData.State.Active || curRank >= numRanks)
                    _queue.RemoveAt(i);
            }
        }

        /// <summary>
        /// Soft-dep bridge to Tended Wilds' published rank caps. TW exposes a
        /// public static <c>TendedWilds.TechRankCaps.GetMaxRank(string)</c>;
        /// we reflect on it so KC has no hard reference to the TW assembly.
        /// Returns -1 if TW isn't loaded, the tech name doesn't resolve, or TW
        /// doesn't cap that tech.
        /// </summary>
        internal static class TendedWildsBridge
        {
            private static bool _resolved;        // true once GetMaxRank is found — then we stop probing
            private static bool _loggedMissing;   // throttle the "not found" notice
            private static System.Reflection.MethodInfo? _getMaxRank;
            private static readonly Dictionary<int, string> _nameCache = new();

            public static int GetReducedMaxRank(TechTreeManager tm, int techId)
            {
                EnsureProbed();
                if (_getMaxRank == null) return -1;

                // Only cache a *real* name. The previous code cached "" too, so a
                // single transient miss (looked up before the node's techName was
                // populated) permanently disabled the cap for that tech — letting
                // a 3-rank Woodlore over-spend to 3/2. Re-resolve until we get one.
                if (!_nameCache.TryGetValue(techId, out var name) || string.IsNullOrEmpty(name))
                {
                    name = ResolveName(tm, techId);
                    if (!string.IsNullOrEmpty(name)) _nameCache[techId] = name;
                }
                if (string.IsNullOrEmpty(name)) return -1;

                try { return (int)(_getMaxRank.Invoke(null, new object[] { name }) ?? -1); }
                catch { return -1; }
            }

            // Re-probe every call until TW's API is actually found. The old one-shot
            // latch disabled the cap for the whole session if the very first probe
            // missed (e.g. ran a beat before TW's assembly was in the AppDomain).
            private static void EnsureProbed()
            {
                if (_resolved) return;
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    try
                    {
                        var t = asm.GetType("TendedWilds.TechRankCaps", throwOnError: false);
                        if (t == null) continue;
                        _getMaxRank = t.GetMethod("GetMaxRank",
                            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                        if (_getMaxRank != null)
                        {
                            _resolved = true;
                            FFUIOverhaulMod.Log.Msg("[TechQueue] Tended Wilds rank-cap bridge active.");
                            return;
                        }
                    }
                    catch { }
                }
                // Loud-on-failure (was silent): if TW isn't loaded we fall back to the
                // live numRanks, which races TW's deferred patch. One line, throttled.
                if (!_loggedMissing)
                {
                    _loggedMissing = true;
                    FFUIOverhaulMod.Log.Msg("[TechQueue] Tended Wilds rank-cap API not found yet (TW not loaded, or older TW build) — capping on live numRanks only.");
                }
            }

            private static string ResolveName(TechTreeManager tm, int techId)
            {
                if (tm?.techTreeNodeData == null) return "";
                foreach (var n in tm.techTreeNodeData)
                {
                    if (n == null || n.GetId() != techId) continue;
                    var name = n.GetTechName();
                    return string.IsNullOrEmpty(name) ? "" : name;
                }
                return "";
            }
        }

        // FF 1.2 gives each tech its own knowledge point cost. Set when the next item in the
        // queue is ready but costs more than the town has, so later, cheaper items don't jump it.
        private static bool _waitingForPoints;

        private static bool TrySpendForTarget(TechTreeManager tm, int targetId)
        {
            if (tm.knowledgePoints <= 0) return false;
            if (!Utils.TechNodeCompat.Get(tm, targetId, out var state,
                out int numRanks, out int curRank, out int[]? prereqIds, out int cost)) return false;

            // Respect sibling mods' rank reductions (e.g. Tended Wilds caps
            // Woodlore at 2 ranks). TW patches FF's numRanks live but retries
            // for up to 30 minutes — without this, KC would spend the soon-to-
            // be-trimmed rank before the patch lands.
            int twCap = TendedWildsBridge.GetReducedMaxRank(tm, targetId);
            int effectiveMax = twCap > 0 ? System.Math.Min(numRanks, twCap) : numRanks;

            if (state == TechTreeNodeData.State.Active || curRank >= effectiveMax) return false;

            if (state == TechTreeNodeData.State.PrereqsMet)
            {
                // Trace the cap decision when a sibling-mod cap is in play or the
                // live numRanks disagrees with the effective max — this is exactly
                // the Woodlore 3/2 over-spend interaction, now fully diagnosable.
                if (twCap > 0 || effectiveMax != numRanks)
                    FFUIOverhaulMod.Log.Msg($"[TechQueue] cap-check id={targetId} curRank={curRank} numRanks={numRanks} twCap={twCap} effMax={effectiveMax} → spending rank {curRank + 1}");
                if (tm.knowledgePoints < cost) { _waitingForPoints = true; return false; }
                tm.ActivateTechOrRank(targetId, cost, onLoad: false);
                bool confirmed = !IsTreeOpen(tm);
                if (confirmed) ApplyPurchase(tm, targetId);
                // Audit log: one line per KP spent, and whether KC confirmed it
                // (tree closed) or left it to the open tree's Confirm/Undo.
                FFUIOverhaulMod.Log.Msg($"[TechQueue] Spent {cost} KP on tech id={targetId} rank {curRank + 1}/{numRanks}"
                    + (confirmed ? " (confirmed)" : " (pending the tech tree's Confirm)"));
                return true;
            }

            // Prereqs not met — walk back. Spend on the deepest ancestor that's ready.
            if (prereqIds != null)
            {
                foreach (int prereqId in prereqIds)
                    if (TrySpendForTarget(tm, prereqId)) return true;
            }
            return false;
        }

        /// <summary>True while the game's tech tree window is showing. Ranks
        /// bought then are counted by the window and settled by its Confirm or
        /// Undo.</summary>
        internal static bool IsTreeOpen(TechTreeManager tm)
        {
            try
            {
                var window = tm.uiTechTreeOverview;
                return window != null && window.isOpen;
            }
            catch { return false; }
        }

        private static bool _loggedApplyError;

        /// <summary>
        /// The Confirm step for one rank bought with the tree closed — the same
        /// calls UITechTreeOverview.UndoOrConfirmCachedTechTreeNodeInfo(confirm: true)
        /// makes per researched rank: turn on the tech's effects (stacking for
        /// multi-rank techs), unlock its buildings once the tech is complete,
        /// announce it, and unlock the next tier if enough points are now spent.
        /// </summary>
        private static void ApplyPurchase(TechTreeManager tm, int id)
        {
            try
            {
                var gm = UnitySingleton<GameManager>.Instance;
                var node = tm.techTreeNodeData?.Find(x => x != null && x.GetId() == id);
                if (gm == null || node == null) return;

                if (node.gameEffectsEntries != null && node.gameEffectsEntries.Count > 0)
                {
                    bool stackIfActive = node.GetNumRanks() > 1;
                    foreach (var effect in node.gameEffectsEntries)
                        effect?.ActivateEffect(stackIfActive);
                    // The tutorial objective the game completes when a researched
                    // tech takes effect.
                    gm.eventManager?.Raise(new UIBlurbObjectives.BlurbSubObjectiveEvent("dc677d75-45f8-473e-9477-a3dcb1fed5d2"));
                }

                if (node.state == TechTreeNodeData.State.Active)
                    gm.buildManager?.ActivateTech(id);   // marks its buildings' prereqs met; the build menu updates at once

                gm.eventManager?.Raise(new TechTreeManager.TechTreeEvent(TechTreeManager.TechTreeEvent.Type.TechActivated, id));

                tm.SetTCTierFromTownCenter();
                tm.UnlockTierOnKnowledgePointsSpent();
            }
            catch (System.Exception e)
            {
                if (_loggedApplyError) return;
                _loggedApplyError = true;
                FFUIOverhaulMod.Log.Warning($"[TechQueue] Could not apply tech {id} (bonus/building may wait for a reload): {e.Message}");
            }
        }
    }
}
