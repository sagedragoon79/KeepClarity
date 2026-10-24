using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using FFUIOverhaul.Utils;
using HarmonyLib;
using UnityEngine;

namespace FFUIOverhaul.Upgrades
{
    /// <summary>
    /// Per-building auto-upgrade settings for the current town: always or never,
    /// where "follow the category" is the absence of an entry.
    ///
    /// Buildings are keyed by position. FF re-numbers objects on every load, but a
    /// building keeps its spot when it upgrades (the upgrade is built in place),
    /// so the setting follows it from tier to tier. A move carries the setting to
    /// the new spot (the PreRelocate/PostRelocate patches below).
    ///
    /// Stored per town in UserData/KeepClarity_AutoUpgrade/&lt;town&gt;.txt, one
    /// "x,z=Always|Never" line per building (coordinates in tenths of a meter).
    /// A town that has never been saved has no key yet; its settings stay in
    /// memory and are written once the first save gives it one.
    /// </summary>
    internal static class AutoUpgradeStore
    {
        internal enum Mode { Default, Always, Never }

        private static readonly Dictionary<string, Mode> _modes = new Dictionary<string, Mode>(StringComparer.Ordinal);
        private static string _town = "";
        private static bool _unsaved;
        private static float _checkedAt = -10f;

        private static string Dir
        {
            get
            {
                var root = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
                return Path.Combine(Path.Combine(root, "UserData"), "KeepClarity_AutoUpgrade");
            }
        }

        /// <summary>Forget the current town. Call on every scene change.</summary>
        internal static void Reset()
        {
            _modes.Clear();
            _town = "";
            _unsaved = false;
            _checkedAt = -10f;
        }

        internal static string Key(Vector3 p) =>
            Mathf.RoundToInt(p.x * 10f) + "," + Mathf.RoundToInt(p.z * 10f);

        internal static Mode Get(Building? b)
        {
            if (b == null) return Mode.Default;
            Sync();
            return _modes.TryGetValue(Key(b.transform.position), out var m) ? m : Mode.Default;
        }

        internal static void Set(Building b, Mode mode) => Set(Key(b.transform.position), mode);

        internal static void Set(string key, Mode mode)
        {
            Sync();
            if (mode == Mode.Default) _modes.Remove(key);
            else _modes[key] = mode;
            Save();
        }

        /// <summary>Notice a newly loaded or newly saved town, at most once a second.</summary>
        private static void Sync()
        {
            float now = Time.unscaledTime;
            if (now - _checkedAt < 1f) return;
            _checkedAt = now;

            string town = SaveIdentity.TownKey();
            if (town.Length == 0 || town == _town) return;

            bool firstSave = _town.Length == 0 && _unsaved;
            var pending = firstSave ? new Dictionary<string, Mode>(_modes) : null;
            _town = town;
            Load();
            if (pending == null) return;
            // A new town's first save: keep what the player set before it had a key.
            foreach (var kv in pending) _modes[kv.Key] = kv.Value;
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
            _modes.Clear();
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
                    var value = line.Substring(eq + 1).Trim();
                    if (value == "Always") _modes[line.Substring(0, eq).Trim()] = Mode.Always;
                    else if (value == "Never") _modes[line.Substring(0, eq).Trim()] = Mode.Never;
                }
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning("[AutoUpgrade] Couldn't read building settings: " + e.Message); }
        }

        private static void Save()
        {
            if (_town.Length == 0) { _unsaved = true; return; }
            try
            {
                Directory.CreateDirectory(Dir);
                var lines = new List<string>(_modes.Count + 1) { "# Keep Clarity: per-building auto-upgrade settings (x,z in tenths of a meter)" };
                foreach (var kv in _modes) lines.Add(kv.Key + "=" + kv.Value);
                File.WriteAllLines(PathFor(_town), lines.ToArray());
                _unsaved = false;
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning("[AutoUpgrade] Couldn't save building settings: " + e.Message); }
        }

        // The old building's PreRelocate and the new one's PostRelocate share the
        // move's RelocationData, which links the two.
        internal static readonly ConditionalWeakTable<RelocationData, StrongBox<Mode>> Moves =
            new ConditionalWeakTable<RelocationData, StrongBox<Mode>>();
    }

    /// <summary>The old building, as its move finishes: take its setting along.</summary>
    [HarmonyPatch(typeof(Building), nameof(Building.PreRelocate))]
    public class PatchAutoUpgradeSettingLeaves
    {
        public static void Postfix(Building __instance, RelocationData relocationData, ConstructionType constructionType)
        {
            try
            {
                if (constructionType != ConstructionType.RELOCATE || relocationData == null) return;
                var mode = AutoUpgradeStore.Get(__instance);
                if (mode == AutoUpgradeStore.Mode.Default) return;
                AutoUpgradeStore.Moves.Remove(relocationData);
                AutoUpgradeStore.Moves.Add(relocationData, new StrongBox<AutoUpgradeStore.Mode>(mode));
                AutoUpgradeStore.Set(__instance, AutoUpgradeStore.Mode.Default);   // the old spot is free now
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning("[AutoUpgrade] Move (old building): " + e.Message); }
        }
    }

    /// <summary>The new building after a move: give it the old building's setting.</summary>
    [HarmonyPatch(typeof(Building), nameof(Building.PostRelocate))]
    public class PatchAutoUpgradeSettingArrives
    {
        public static void Prefix(Building __instance, RelocationData relocationData, ConstructionType constructionType)
        {
            try
            {
                if (constructionType != ConstructionType.RELOCATE || relocationData == null) return;
                if (!AutoUpgradeStore.Moves.TryGetValue(relocationData, out var box)) return;
                AutoUpgradeStore.Moves.Remove(relocationData);
                AutoUpgradeStore.Set(__instance, box.Value);
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning("[AutoUpgrade] Move (new building): " + e.Message); }
        }
    }
}
