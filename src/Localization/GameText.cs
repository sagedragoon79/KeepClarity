namespace FFUIOverhaul.Localization
{
    /// <summary>
    /// The game's own translations (I2 terms) for names Keep Clarity shows that
    /// the game already translates: items, techs and buildings. These follow the
    /// language the game displays, and a missing term returns the caller's
    /// English text, so nothing renders blank.
    /// </summary>
    internal static class GameText
    {
        /// <summary>The game's translation of an I2 term, or <paramref name="fallback"/>.
        /// Looks the term up directly, so a missing one doesn't log the game's
        /// "Localization tag not found" warning.</summary>
        public static string Term(string term, string fallback)
        {
            if (string.IsNullOrEmpty(term)) return fallback;
            try
            {
                if (I2.Loc.LocalizationManager.TryGetTranslation(term, out var t,
                        I2.Loc.LocalizationManager.IsRight2Left, 0, ignoreRTLnumbers: false)
                    && !string.IsNullOrEmpty(t))
                    return t;
            }
            catch { /* I2 not ready yet */ }
            return fallback;
        }

        /// <summary>An item's name as the game shows it, e.g. "ItemLogs" → "Logs".</summary>
        public static string Item(string itemId, string fallback)
        {
            try
            {
                var entry = GlobalAssets.itemSetupData?.GetItemEntry(itemId);
                if (entry != null) return Term(entry.descriptionLocKey, fallback);
            }
            catch { }
            return fallback;
        }

        /// <summary>A tech's name as the tech tree shows it ("TechTree_Tech" + 3-digit id).</summary>
        public static string Tech(int id, string fallback) =>
            Term("TechTree_Tech" + id.ToString().PadLeft(3, '0'), fallback);

        /// <summary>A building's name from its data record, as the game names build sites.</summary>
        public static string Building(string recordName, string fallback) =>
            string.IsNullOrEmpty(recordName) ? fallback : Term("BuildersData_DisplayName_" + recordName, fallback);
    }
}
