using System;
using HarmonyLib;
using UnityEngine;

namespace FFUIOverhaul.Upgrades
{
    /// <summary>
    /// Turning building widgets off (F2 by default) hides upgrade badges too.
    ///
    /// F2 cycles UIWidget.showBuildingWidgets through Off, Simple, and Advanced;
    /// Off disables the canvases that hold the status widgets. Alert badges
    /// (fire, sickness, can-upgrade) are dynamic sprites on a layer that stays
    /// on, so real warnings never disappear. The can-upgrade badge isn't a
    /// warning, so while building widgets are off, the badge code is told the
    /// building isn't upgradeable. Wells draw their own copy of the badge.
    ///
    /// Tick() runs every frame and, whenever the hidden state flips (F2, the
    /// game setting widgets directly, or this setting changing), re-runs every
    /// badge's handler with the building's real state.
    /// </summary>
    internal static class UpgradeBadges
    {
        private static bool _hidden;
        private static bool _loggedError;

        internal static bool Hide =>
            FFUIOverhaulMod.HideUpgradeBadgesWithWidgets != null
            && FFUIOverhaulMod.HideUpgradeBadgesWithWidgets.Value
            && UIWidget.showBuildingWidgets == UIWidget.WidgetDisplayState.Off;

        internal static void Tick()
        {
            bool hide = Hide;
            if (hide == _hidden) return;
            _hidden = hide;
            RefreshAll();
        }

        private static void RefreshAll()
        {
            try
            {
                // Two FindObjectsOfType scans cost ~0.6 s per F2 flip. Instead, fire each
                // building's own onIsUpgradeableChanged event with its real state: the only
                // listeners are UIBuildingSubWidgetAlerts.OnIsUpgradeableChanged and
                // UISubWidgetWellAlerts.OnCanUpgradeChanged (both just re-evaluate the badge,
                // and are subscribed only while a widget is bound), so this reaches the same
                // widgets and the prefixes below still decide what shows.
                var all = UnitySingleton<GameManager>.Instance?.resourceManager?.allBuildingsRO;
                if (all == null) return;
                foreach (var b in all)
                {
                    if (b == null) continue;
                    if (!(b.widgetBlackboard is BuildingWidgetBlackboard bb)) continue;
                    bb.onIsUpgradeableChanged.Invoke(bb.isUpgradeable);
                }
            }
            catch (Exception e)
            {
                if (_loggedError) return;
                _loggedError = true;
                FFUIOverhaulMod.Log.Warning("[UpgradeBadges] Refresh failed: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(UIBuildingSubWidgetAlerts), "OnIsUpgradeableChanged")]
    public class PatchHideUpgradeBadge
    {
        public static void Prefix(ref bool upgradeable)
        {
            if (upgradeable && UpgradeBadges.Hide) upgradeable = false;
        }
    }

    [HarmonyPatch(typeof(UISubWidgetWellAlerts), "OnCanUpgradeChanged")]
    public class PatchHideWellUpgradeBadge
    {
        public static void Prefix(ref bool _canUpgrade)
        {
            if (_canUpgrade && UpgradeBadges.Hide) _canUpgrade = false;
        }
    }
}
