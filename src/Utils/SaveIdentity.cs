// Per-town identity for Keep Clarity's per-town files (auto-upgrade settings in
// UserData/KeepClarity_AutoUpgrade). Copied from Essential Provisions'
// Common/SaveIdentity.cs, which follows Manifest Delivery v1.0.21.
//
// WHY THIS EXISTS. SaveManager.activeSaveFileName takes several shapes for ONE town:
//   "Lametree_2026238203354/Lametree"       loading a manual save (no extension)
//   "Lametree_2026238203354/Lametree.sav"   SaveInternal rebuilds it WITH the extension
//                                           when it was empty
//   "Lametree_2026238203354/AutoSave 1"     loading an autosave
//   null                                    a new town before its first save, and again
//                                           after EVERY autosave (MoveSavMapFiles nulls it)
// Keying a file on the raw name splits one town across several files, so data written
// in play is never read back on reload.
//
// THE KEY. The town's save FOLDER, e.g. "Lametree_2026238203354". FF names it
// settlement + "_" + a UTC timestamp, so it's unique per town, and it's identical for the
// town's manual saves and autosaves. Sources, in the order SaveManager.SaveInternal itself
// uses: GameFolder(activeSaveFileName), then SaveManager.lastGameFolder (covers the null
// after an autosave and a new town's first save). The last non-empty value is latched;
// Reset() clears the latch on every scene change so a new game never inherits the previous
// town's key.

using System.IO;

namespace FFUIOverhaul.Utils
{
    internal static class SaveIdentity
    {
        private const string AutoSaveOne = "AutoSave 1";   // SaveManager.autoSaveFileOneName
        private const string AutoSaveTwo = "AutoSave 2";

        private static string _latched = "";

        /// <summary>Clear the latch. Call on every scene change.</summary>
        internal static void Reset() => _latched = "";

        /// <summary>
        /// The current town's identity, e.g. "Lametree_2026238203354". Returns "" for a town
        /// that has never been saved; callers keep their data in memory until this turns
        /// non-empty. Never throws.
        /// </summary>
        internal static string TownKey()
        {
            string key = "";
            try
            {
                string raw = SaveManager.activeSaveFileName;
                key = FolderOf(raw);
                if (key.Length == 0) key = TrimSeparators(SaveManager.lastGameFolder);
                // A save with no folder at all (very old saves): fall back to its name
                // rather than never writing.
                if (key.Length == 0 && !string.IsNullOrEmpty(raw)) key = OldStyleName(raw);
            }
            catch { key = ""; }

            if (key.Length > 0)
            {
                _latched = key;
                return key;
            }
            return _latched;
        }

        private static string FolderOf(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            // GameFolder returns everything up to and including the first '/', or "" when
            // there's no separator.
            return TrimSeparators(SaveManager.GameFolder(raw));
        }

        private static string TrimSeparators(string s) =>
            string.IsNullOrEmpty(s) ? "" : s.Trim('/', '\\');

        private static string OldStyleName(string raw)
        {
            string name = Path.GetFileNameWithoutExtension(raw) ?? "";
            if (name == AutoSaveOne || name == AutoSaveTwo)
            {
                string town = SaveManager.activeSettlementName;
                return string.IsNullOrEmpty(town) ? name : town;
            }
            return name;
        }
    }
}
