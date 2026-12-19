using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using FFUIOverhaul.Utils;
using HarmonyLib;
using UnityEngine;

namespace FFUIOverhaul.Patches
{
    /// <summary>
    /// A work area size for each work camp (forester, work camp), so a camp
    /// beside town can keep to a small grove while one far out works its full
    /// circle.
    ///
    /// The size is a plain radius between <see cref="MinRadius"/> and the
    /// building's own maximum. The maximum is whatever radius the building has
    /// once its Awake has run, so it includes another mod's larger radius
    /// (Sovereign Boons' Long Reach scales it in an Awake prefix). The player
    /// can only shrink from there.
    ///
    /// Two keys change it, in steps of <see cref="Step"/>: while the work area
    /// is on the cursor being moved, or with the building selected. Cancelling
    /// a move puts back the size the move started with.
    ///
    /// A work camp reads its radius from two places, and both are set: its own
    /// workRadius (the tree, stone and planting searches) and the circle's
    /// radius (WorkArea.GetRadius, the planting display and the ring drawn on
    /// the ground).
    ///
    /// Stored per town in UserData/KeepClarity_WorkArea/&lt;town&gt;.txt, one
    /// "x,z=radius" line per building, keyed by position like the auto-upgrade
    /// settings. A building at its maximum has no line. A move carries the
    /// size to the new spot.
    /// </summary>
    internal static class WorkAreaSize
    {
        internal const float MinRadius = 15f;
        internal const float Step = 5f;

        internal static bool Enabled =>
            FFUIOverhaulMod.EnableWorkAreaSize != null && FFUIOverhaulMod.EnableWorkAreaSize.Value;

        private sealed class Limits { public float Max; }

        private static readonly ConditionalWeakTable<WorkCamp, Limits> _limits = new ConditionalWeakTable<WorkCamp, Limits>();
        private static readonly Dictionary<string, float> _radii = new Dictionary<string, float>(StringComparer.Ordinal);
        private static string _town = "";
        private static bool _unsaved;
        private static float _checkedAt = -10f;
        private static bool _loggedError;

        /// <summary>The work area being moved right now, and the size it had when the move began.</summary>
        internal static WorkCamp? Moving;
        private static float _radiusBeforeMove;

        private static readonly FieldInfo? _circleField = AccessTools.Field(typeof(WorkArea), "selectionCircle");
        private static readonly FieldInfo? _colorField = AccessTools.Field(typeof(SelectionCircle), "curColor");
        private static readonly MethodInfo? _setColor = AccessTools.Method(typeof(SelectionCircle), "SetColor");
        private static readonly MethodInfo? _find = AccessTools.Method(typeof(WorkCamp), "FindResourcesInRange");
        private static readonly MethodInfo? _counts = AccessTools.Method(typeof(WorkCamp), "UpdateWidgetBlackboard_ResourceCounts");

        internal static void LogOnce(string msg)
        {
            if (_loggedError) return;
            _loggedError = true;
            FFUIOverhaulMod.Log.Warning("[WorkAreaSize] " + msg);
        }

        /// <summary>Forget the current town. Call on every scene change.</summary>
        internal static void Reset()
        {
            _radii.Clear();
            _town = "";
            _unsaved = false;
            _checkedAt = -10f;
            Moving = null;
        }

        private static string Key(Vector3 p) =>
            Mathf.RoundToInt(p.x * 10f) + "," + Mathf.RoundToInt(p.z * 10f);

        /// <summary>The building's full radius, noted the first time it's seen.</summary>
        internal static float MaxOf(WorkCamp camp)
        {
            if (!_limits.TryGetValue(camp, out var l))
            {
                l = new Limits { Max = camp.workRadius };
                _limits.Add(camp, l);
            }
            return l.Max;
        }

        // ── applying ────────────────────────────────────────────────────────

        /// <summary>Give a building its stored size, if it has one. Runs as buildings appear,
        /// before the game's own first search, so it doesn't search itself.</summary>
        internal static void Restore(WorkCamp camp)
        {
            float max = MaxOf(camp);
            if (!Enabled) return;
            Sync(force: true);
            if (!_radii.TryGetValue(Key(camp.transform.position), out float r)) return;
            SetRadius(camp, Mathf.Clamp(r, Mathf.Min(MinRadius, max), max), refresh: false);
        }

        private static void SetRadius(WorkCamp camp, float radius, bool refresh)
        {
            camp.workRadius = radius;
            var area = camp.workArea;
            if (area != null && _circleField?.GetValue(area) is SelectionCircle circle && circle != null)
            {
                circle.radius = radius;
                if (circle.edgeObjectsParent != null)
                {
                    circle.CreateEdgeObjects();   // redraw the ring at the new size
                    if (_setColor != null && _colorField != null)
                        _setColor.Invoke(circle, new[] { _colorField.GetValue(circle) });
                }
            }
            if (!refresh) return;
            if (Moving == camp && area != null)
            {
                area.OnMoved();   // the game's own "area changed": new search plus the planting display
                return;
            }
            _find?.Invoke(camp, new object?[] { true, null });
            _counts?.Invoke(camp, null);
        }

        /// <summary>Grow or shrink by one step, within the building's range.</summary>
        internal static void Nudge(WorkCamp camp, int direction)
        {
            float max = MaxOf(camp);
            float min = Mathf.Min(MinRadius, max);
            float now = camp.workRadius;
            // Step on a fixed grid, so shrinking from an odd maximum and growing back lands on it again.
            float next = direction > 0
                ? Mathf.Floor(now / Step + 1.001f) * Step
                : Mathf.Ceil(now / Step - 1.001f) * Step;
            next = Mathf.Clamp(next, min, max);
            if (Mathf.Approximately(next, now)) return;
            SetRadius(camp, next, refresh: true);
            Store(camp, next, max);
            FFUIOverhaulMod.Log.Msg($"[WorkAreaSize] {camp.name}: radius {next:0.#} of {max:0.#}.");
        }

        private static void Store(WorkCamp camp, float radius, float max)
        {
            Sync(force: false);
            string key = Key(camp.transform.position);
            if (radius >= max - 0.01f) _radii.Remove(key);
            else _radii[key] = radius;
            Save();
        }

        // ── input ───────────────────────────────────────────────────────────

        /// <summary>Once a frame: the two keys, for the area being moved or else the selected building.</summary>
        internal static void Tick(Building? selected)
        {
            if (!Enabled) return;
            try
            {
                int direction = 0;
                if (Input.GetKeyDown(FFUIOverhaulMod.WorkAreaShrinkHotkey.Value)) direction = -1;
                else if (Input.GetKeyDown(FFUIOverhaulMod.WorkAreaGrowHotkey.Value)) direction = 1;
                if (direction == 0) return;
                var camp = Moving != null ? Moving : selected as WorkCamp;
                if (camp == null || camp.workArea == null) return;
                Nudge(camp, direction);
            }
            catch (Exception e) { LogOnce("keys: " + e.Message); }
        }

        internal static void BeginMove(WorkArea? area)
        {
            Moving = area != null ? area.building as WorkCamp : null;
            if (Moving != null) _radiusBeforeMove = Moving.workRadius;
        }

        internal static void CancelMove()
        {
            var camp = Moving;
            if (camp == null || !Enabled) return;
            if (Mathf.Approximately(camp.workRadius, _radiusBeforeMove)) return;
            SetRadius(camp, _radiusBeforeMove, refresh: true);
            Store(camp, _radiusBeforeMove, MaxOf(camp));
        }

        // ── a building that moves ───────────────────────────────────────────

        internal static readonly ConditionalWeakTable<RelocationData, StrongBox<float>> Moves =
            new ConditionalWeakTable<RelocationData, StrongBox<float>>();

        internal static bool TakeStored(WorkCamp camp, out float radius)
        {
            Sync(force: false);
            string key = Key(camp.transform.position);
            if (!_radii.TryGetValue(key, out radius)) return false;
            _radii.Remove(key);
            Save();
            return true;
        }

        internal static void GiveStored(WorkCamp camp, float radius)
        {
            float max = MaxOf(camp);
            radius = Mathf.Clamp(radius, Mathf.Min(MinRadius, max), max);
            SetRadius(camp, radius, refresh: false);
            Store(camp, radius, max);
        }

        // ── the file ────────────────────────────────────────────────────────

        private static string Dir
        {
            get
            {
                var root = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
                return Path.Combine(Path.Combine(root, "UserData"), "KeepClarity_WorkArea");
            }
        }

        /// <summary>Notice a newly loaded or newly saved town. Checked at most once a second,
        /// except while no town is known yet (buildings appear in a burst during a load).</summary>
        private static void Sync(bool force)
        {
            float now = Time.unscaledTime;
            if (!(force && _town.Length == 0) && now - _checkedAt < 1f) return;
            _checkedAt = now;

            string town = SaveIdentity.TownKey();
            if (town.Length == 0 || town == _town) return;

            bool firstSave = _town.Length == 0 && _unsaved;
            var pending = firstSave ? new Dictionary<string, float>(_radii) : null;
            _town = town;
            Load();
            if (pending == null) return;
            // A new town's first save: keep what the player set before it had a key.
            foreach (var kv in pending) _radii[kv.Key] = kv.Value;
            Save();
        }

        private static string PathFor(string town)
        {
            var sb = new StringBuilder(town.Length);
            var bad = Path.GetInvalidFileNameChars();
            foreach (char c in town) sb.Append(Array.IndexOf(bad, c) >= 0 ? '_' : c);
            return Path.Combine(Dir, sb + ".txt");
        }

        private static void Load()
        {
            _radii.Clear();
            try
            {
                string path = PathFor(_town);
                if (!File.Exists(path)) return;
                foreach (var raw in File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    if (float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && r > 0f)
                        _radii[line.Substring(0, eq).Trim()] = r;
                }
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning("[WorkAreaSize] Couldn't read work area sizes: " + e.Message); }
        }

        private static void Save()
        {
            if (_town.Length == 0) { _unsaved = true; return; }
            try
            {
                Directory.CreateDirectory(Dir);
                var lines = new List<string>(_radii.Count + 1) { "# Keep Clarity: per-building work area radius (x,z in tenths of a meter)" };
                foreach (var kv in _radii) lines.Add(kv.Key + "=" + kv.Value.ToString("0.##", CultureInfo.InvariantCulture));
                File.WriteAllLines(PathFor(_town), lines.ToArray());
                _unsaved = false;
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning("[WorkAreaSize] Couldn't save work area sizes: " + e.Message); }
        }
    }

    /// <summary>A work camp exists and has its circle: note its full radius, then apply a stored size.</summary>
    [HarmonyPatch(typeof(WorkCamp), "Awake")]
    public class PatchWorkAreaSizeAwake
    {
        public static void Postfix(WorkCamp __instance)
        {
            try { WorkAreaSize.Restore(__instance); }
            catch (Exception e) { WorkAreaSize.LogOnce("awake: " + e.Message); }
        }
    }

    /// <summary>A loaded work camp is at its saved spot by now, whatever it was at Awake.</summary>
    [HarmonyPatch(typeof(WorkCamp), nameof(WorkCamp.Load))]
    public class PatchWorkAreaSizeLoad
    {
        public static void Postfix(WorkCamp __instance)
        {
            try { WorkAreaSize.Restore(__instance); }
            catch (Exception e) { WorkAreaSize.LogOnce("load: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Input_MoveWorkArea), "OnEnter")]
    public class PatchWorkAreaSizeMoveBegins
    {
        public static void Postfix(WorkArea ___workArea)
        {
            try { WorkAreaSize.BeginMove(___workArea); }
            catch (Exception e) { WorkAreaSize.LogOnce("move begins: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Input_MoveWorkArea), "CancelRetarget")]
    public class PatchWorkAreaSizeMoveCancelled
    {
        public static void Prefix()
        {
            try { WorkAreaSize.CancelMove(); }
            catch (Exception e) { WorkAreaSize.LogOnce("move cancelled: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Input_MoveWorkArea), "OnExit")]
    public class PatchWorkAreaSizeMoveEnds
    {
        public static void Postfix() => WorkAreaSize.Moving = null;
    }

    /// <summary>The old building, as its move finishes: take its size along.</summary>
    [HarmonyPatch(typeof(Building), nameof(Building.PreRelocate))]
    public class PatchWorkAreaSizeLeaves
    {
        public static void Postfix(Building __instance, RelocationData relocationData, ConstructionType constructionType)
        {
            try
            {
                if (constructionType != ConstructionType.RELOCATE || relocationData == null) return;
                if (!(__instance is WorkCamp camp) || !WorkAreaSize.TakeStored(camp, out float radius)) return;
                WorkAreaSize.Moves.Remove(relocationData);
                WorkAreaSize.Moves.Add(relocationData, new StrongBox<float>(radius));
            }
            catch (Exception e) { WorkAreaSize.LogOnce("move (old building): " + e.Message); }
        }
    }

    /// <summary>The new building after a move: give it the old building's size.</summary>
    [HarmonyPatch(typeof(Building), nameof(Building.PostRelocate))]
    public class PatchWorkAreaSizeArrives
    {
        public static void Prefix(Building __instance, RelocationData relocationData, ConstructionType constructionType)
        {
            try
            {
                if (constructionType != ConstructionType.RELOCATE || relocationData == null) return;
                if (!(__instance is WorkCamp camp) || !WorkAreaSize.Moves.TryGetValue(relocationData, out var box)) return;
                WorkAreaSize.GiveStored(camp, box.Value);
            }
            catch (Exception e) { WorkAreaSize.LogOnce("move (new building): " + e.Message); }
        }
    }
}

namespace FFUIOverhaul.Patches
{
    /// <summary>
    /// The default shrink and grow keys (- and =) are also the game's speed keys. When one of
    /// them is about to resize a work area, drop the game's speed change for that press.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(StateMachine), nameof(StateMachine.PushGlobalSignal))]
    public class PatchWorkAreaSizeKeepsSpeed
    {
        public static bool Prefix(Signal signal)
        {
            try
            {
                if (!(signal is ModifyTimescaleSignal) || !WorkAreaSize.Enabled) return true;
                if (!UnityEngine.Input.GetKeyDown(FFUIOverhaulMod.WorkAreaShrinkHotkey.Value)
                    && !UnityEngine.Input.GetKeyDown(FFUIOverhaulMod.WorkAreaGrowHotkey.Value)) return true;
                var camp = WorkAreaSize.Moving != null ? WorkAreaSize.Moving : FFUIOverhaulMod.FrameViewedBuilding as WorkCamp;
                return camp == null || camp.workArea == null;
            }
            catch { return true; }
        }
    }
}
