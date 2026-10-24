using System;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace FFUIOverhaul.Upgrades
{
    /// <summary>
    /// Auto-upgrade for any kind of building, not just houses.
    ///
    /// The game auto-upgrades a building only when its upgrade data says so
    /// (BuildingUpgradeRequirements.autoUpgrade, set for houses), and the top
    /// bar's lock pauses that. Each building checks in its periodic update
    /// (Building.UpdateAutoUpgrade). This replaces that check with one that
    /// also reads Keep Clarity's settings:
    ///   - a switch for each build-menu category. Housing, the game's own
    ///     auto-upgraders, is on by default, so out of the box nothing changes.
    ///   - a per-building setting: follow the category, always, or never
    ///     (AutoUpgradeStore).
    ///   - a cap on how many buildings upgrade at once. Upgrades the player
    ///     starts count toward it but are never blocked.
    /// The lock still pauses all of it. "Can upgrade now" already requires the
    /// next tier's materials to be in stock and unreserved, so an auto-upgrade
    /// never starts one the town can't pay for. A building doesn't start while
    /// its window is open, so the window doesn't close in the player's face.
    /// </summary>
    internal static class AutoUpgrade
    {
        internal const int MinCap = 1, MaxCap = 20;

        internal static bool Enabled =>
            FFUIOverhaulMod.EnableAutoUpgradePlus != null && FFUIOverhaulMod.EnableAutoUpgradePlus.Value;

        /// <summary>The game's build-menu categories, in the build menu's order.</summary>
        internal static readonly BuildingData.BuildCategory[] Categories =
        {
            BuildingData.BuildCategory.SHELTER,
            BuildingData.BuildCategory.STORAGE,
            BuildingData.BuildCategory.FOOD_PRODUCTION,
            BuildingData.BuildCategory.RESOURCE_PRODUCTION,
            BuildingData.BuildCategory.DEFENSES,
            BuildingData.BuildCategory.WALLS_AND_ROADS,
            BuildingData.BuildCategory.DECORATIONS,
            BuildingData.BuildCategory.AMENITIES_AND_SERVICES,
        };

        internal static MelonPreferences_Entry<bool>? PrefFor(BuildingData.BuildCategory category)
        {
            switch (category)
            {
                case BuildingData.BuildCategory.SHELTER: return FFUIOverhaulMod.AutoUpgradeHousing;
                case BuildingData.BuildCategory.STORAGE: return FFUIOverhaulMod.AutoUpgradeStorage;
                case BuildingData.BuildCategory.FOOD_PRODUCTION: return FFUIOverhaulMod.AutoUpgradeFood;
                case BuildingData.BuildCategory.RESOURCE_PRODUCTION: return FFUIOverhaulMod.AutoUpgradeResources;
                case BuildingData.BuildCategory.DEFENSES: return FFUIOverhaulMod.AutoUpgradeDefenses;
                case BuildingData.BuildCategory.WALLS_AND_ROADS: return FFUIOverhaulMod.AutoUpgradeWallsRoads;
                case BuildingData.BuildCategory.DECORATIONS: return FFUIOverhaulMod.AutoUpgradeDecorations;
                case BuildingData.BuildCategory.AMENITIES_AND_SERVICES: return FFUIOverhaulMod.AutoUpgradeAmenities;
                default: return null;
            }
        }

        /// <summary>The building's build-menu category, from its BuildingData.</summary>
        internal static BuildingData.BuildCategory CategoryOf(Building b)
        {
            try
            {
                var data = GlobalAssets.buildingSetupData?.GetBuildingData(b.buildingDataRecordName);
                return data != null ? data.uiBuildCategory : BuildingData.BuildCategory.NONE;
            }
            catch { return BuildingData.BuildCategory.NONE; }
        }

        /// <summary>The category the building follows: the game's own auto-upgraders
        /// (houses) follow Housing whatever their build-menu tab.</summary>
        internal static BuildingData.BuildCategory EffectiveCategory(Building b)
        {
            var info = b.buildingUpgradeInfo;
            if (info != null && info.upgradeRequirement != null && info.upgradeRequirement.autoUpgrade)
                return BuildingData.BuildCategory.SHELTER;
            return CategoryOf(b);
        }

        /// <summary>The game's name for a category in the player's language, e.g. "Food Production".</summary>
        internal static string CategoryName(BuildingData.BuildCategory category)
        {
            string key, english;
            switch (category)
            {
                case BuildingData.BuildCategory.SHELTER: key = "UIBuilderButton_Location_Shelter"; english = "Housing"; break;
                case BuildingData.BuildCategory.STORAGE: key = "UIBuilderButton_Location_Storage"; english = "Storage"; break;
                case BuildingData.BuildCategory.FOOD_PRODUCTION: key = "UIBuilderButton_Location_FoodProduction"; english = "Food Production"; break;
                case BuildingData.BuildCategory.RESOURCE_PRODUCTION: key = "UIBuilderButton_Location_ResourceProduction"; english = "Resource Production"; break;
                case BuildingData.BuildCategory.DEFENSES: key = "UIBuilderButton_Location_Defenses"; english = "Defenses"; break;
                case BuildingData.BuildCategory.WALLS_AND_ROADS: key = "UIBuilderButton_Location_WallsAndRoads"; english = "Walls and Roads"; break;
                case BuildingData.BuildCategory.DECORATIONS: key = "UIBuilderButton_Location_Decorations"; english = "Decorations"; break;
                case BuildingData.BuildCategory.AMENITIES_AND_SERVICES: key = "UIBuilderButton_Location_AmenitiesAndServices"; english = "Amenities and Services"; break;
                default: return "";
            }
            try
            {
                if (I2.Loc.LocalizationManager.TryGetTranslation(key, out string t) && !string.IsNullOrEmpty(t))
                    return t;
            }
            catch { }
            return english;
        }

        internal static bool HasUpgradePath(Building? b) =>
            b != null && b.buildingUpgradeInfo != null && b.buildingUpgradeInfo.upgradeRequirement != null
            && b.buildingUpgradeInfo.upgradeRequirement.upgradedPrefab != null;

        /// <summary>What the categories say for this building, ignoring its own setting.
        /// The Town Center is a big step, so it only auto-upgrades by its own setting.</summary>
        internal static bool CategoryWants(Building b)
        {
            if (b is TownCenter) return false;
            var pref = PrefFor(EffectiveCategory(b));
            return pref != null && pref.Value;
        }

        internal static bool Wants(Building b)
        {
            switch (AutoUpgradeStore.Get(b))
            {
                case AutoUpgradeStore.Mode.Always: return true;
                case AutoUpgradeStore.Mode.Never: return false;
                default: return CategoryWants(b);
            }
        }

        internal static bool Locked()
        {
            var bar = UnitySingleton<GameManager>.Instance?.buildManager?.uiTopBar;
            return bar != null && bar.autoUpgradesLocked;
        }

        internal static int Cap =>
            Mathf.Clamp(FFUIOverhaulMod.AutoUpgradeMaxSimultaneous?.Value ?? 10, MinCap, MaxCap);

        private static int _inProgress;
        private static float _countedAt = -10f;

        /// <summary>Buildings upgrading right now, from gathering materials to
        /// finishing, including upgrades the player started. Recounted at most
        /// twice a second.</summary>
        internal static int InProgress()
        {
            float now = Time.unscaledTime;
            if (now - _countedAt < 0.5f) return _inProgress;
            _countedAt = now;
            int n = 0;
            var all = UnitySingleton<GameManager>.Instance?.resourceManager?.allBuildingsRO;
            if (all != null)
                foreach (var b in all)
                    if (b != null && b.buildingUpgradeInfo != null && b.buildingUpgradeInfo.isUpgrading) n++;
            _inProgress = n;
            return n;
        }

        /// <summary>One building's turn, in place of Building.UpdateAutoUpgrade.</summary>
        internal static void Tick(Building b)
        {
            var info = b.buildingUpgradeInfo;
            if (info == null || info.isUpgrading || !info.canUpgradeNow) return;
            if (Locked() || !Wants(b)) return;
            if (ReferenceEquals(FFUIOverhaulMod.FrameViewedBuilding, b)) return;   // wait until its window closes
            int n = InProgress();
            if (n >= Cap) return;

            b.UpgradeBuilding();
            if (!info.isUpgrading) return;
            _inProgress = n + 1;   // count it now, so the cap holds until the next recount
            FFUIOverhaulMod.Log.Msg($"[AutoUpgrade] {b.displayName} started upgrading ({_inProgress} of at most {Cap} at once).");
        }
    }

    [HarmonyPatch(typeof(Building), "UpdateAutoUpgrade")]
    public class PatchAutoUpgradeByCategory
    {
        private static bool _loggedError;

        public static bool Prefix(Building __instance)
        {
            if (!AutoUpgrade.Enabled) return true;
            try
            {
                AutoUpgrade.Tick(__instance);
                return false;
            }
            catch (Exception e)
            {
                if (!_loggedError)
                {
                    _loggedError = true;
                    FFUIOverhaulMod.Log.Warning("[AutoUpgrade] " + e.Message + " (the game's own check takes over)");
                }
                return true;
            }
        }
    }
}
