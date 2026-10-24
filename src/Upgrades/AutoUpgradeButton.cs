using System;
using System.Collections.Generic;
using System.Reflection;
using FFUIOverhaul.Localization;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace FFUIOverhaul.Upgrades
{
    /// <summary>
    /// A round button in a building window's title bar, next to Relocate, for
    /// this building's own auto-upgrade setting. Clicking cycles: follow the
    /// category, always, never.
    ///
    /// The icon is the top bar's lock: open means this building upgrades on
    /// its own, closed means it doesn't. Faded means it follows its category;
    /// solid means it's set for this building.
    ///
    /// The button is a clone of the window's Relocate button, so it has the
    /// game's look and tooltip. Most buildings use UIBuildingInfoWindow_New;
    /// the Town Center has its own window (UITownOverview), which gets its own
    /// copy and shows the Town Center whenever that window is open. Tick()
    /// runs every frame with the selected building.
    /// </summary>
    internal static class AutoUpgradeButton
    {
        private sealed class Host
        {
            internal GameObject Go = null!;
            internal Button Button = null!;
            internal Image Icon = null!;
            internal Building? For;
        }

        private static Host? _main, _townCenter;
        private static UITownOverview? _overview;
        private static float _overviewSearchAt = -10f;
        private static bool _loggedError;

        internal static void Tick(Building? selected)
        {
            try
            {
                bool enabled = AutoUpgrade.Enabled;

                var tc = enabled ? OpenTownCenter() : null;
                bool showTc = tc != null && AutoUpgrade.HasUpgradePath(tc);
                if (showTc && !Alive(_townCenter)) _townCenter = CreateForTownOverview();
                Update(_townCenter, showTc ? tc : null);

                bool showMain = enabled && selected != null && !(selected is TownCenter) && AutoUpgrade.HasUpgradePath(selected);
                if (showMain && !Alive(_main)) _main = CreateForInfoWindow();
                Update(_main, showMain ? selected : null);
            }
            catch (Exception e)
            {
                if (_loggedError) return;
                _loggedError = true;
                FFUIOverhaulMod.Log.Warning("[AutoUpgrade] Building button: " + e.Message);
            }
        }

        private static bool Alive(Host? h) => h != null && h.Go != null;

        /// <summary>The Town Center, while its window is open.</summary>
        private static TownCenter? OpenTownCenter()
        {
            if (_overview == null)
            {
                // The window manager already holds the Town Center window (set in its
                // Awake), so read it first: FindObjectOfType costs 250-500 ms in this game.
                var wm = UnitySingleton<GameManager>.Instance?.uiManager?.windowManager;
                _overview = wm != null ? wm.townOverviewWindow : null;
            }
            if (_overview == null)
            {
                // Fallback scan, at most once a second.
                float now = Time.unscaledTime;
                if (now - _overviewSearchAt < 1f) return null;
                _overviewSearchAt = now;
                _overview = UnityEngine.Object.FindObjectOfType<UITownOverview>(true);
                if (_overview == null) return null;
            }
            if (!_overview.isActiveAndEnabled) return null;
            var centers = UnitySingleton<GameManager>.Instance?.resourceManager?.townCentersRO;
            return centers != null && centers.Count > 0 ? centers[0] : null;
        }

        private static Host? CreateForInfoWindow()
        {
            var window = FFUIOverhaulMod.GetBuildingInfoWindow() as UIBuildingInfoWindow_New;
            var template = window != null ? window.relocateButton : null;
            return template != null ? Clone(template.gameObject) : null;
        }

        private static Host? CreateForTownOverview()
        {
            if (_overview == null) return null;
            // A GameObject holding the Relocate button ("RelocateButtonArea").
            var area = AccessTools.Field(typeof(UITownOverview), "relocateButton")?.GetValue(_overview) as GameObject;
            return area != null ? Clone(area) : null;
        }

        private static Host? Clone(GameObject template)
        {
            if (template.transform.parent == null) return null;
            var go = UnityEngine.Object.Instantiate(template, template.transform.parent, false);
            go.name = "KC_AutoUpgradeToggle";
            go.transform.SetSiblingIndex(template.transform.GetSiblingIndex());   // just before Relocate

            var button = go.GetComponentInChildren<Button>(true);
            var icon = button != null ? (button.targetGraphic as Image ?? button.GetComponent<Image>()) : null;
            if (button == null || icon == null)
            {
                UnityEngine.Object.Destroy(go);
                return null;
            }
            var host = new Host { Go = go, Button = button, Icon = icon };

            // Drop Relocate's handlers, persistent ones included, and its
            // sprite swaps (they'd show the Relocate icon on hover).
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => OnClick(host));
            button.transition = Selectable.Transition.ColorTint;
            button.spriteState = default;

            EnsureTooltip(button.gameObject);
            foreach (var tip in go.GetComponentsInChildren<GenericTooltipDataProvider>(true))
            {
                AccessTools.Field(typeof(GenericTooltipDataProvider), "tooltipRowKeyLocalizationTags")?.SetValue(tip, new List<string>());
                tip.toolTipRowKeyNames.Clear();
                tip.toolTipRowValues.Clear();
                var t = tip;
                tip.onPreSendProviderToReceiver = () => FillTooltip(t, host);
            }

            go.SetActive(false);
            return host;
        }

        private static FieldInfo? _tipPrefab, _tipOffsetToCenter;

        /// <summary>
        /// The Town Center window's Relocate button has no tooltip, so neither
        /// does a copy of it. A tooltip is a CursorOverTooltip (the hover, with a
        /// tooltip prefab) plus a data provider on the same object. When the copy
        /// lacks them, add both, taking the prefab and placement from the
        /// building window's Relocate button, which has a working one.
        /// </summary>
        private static void EnsureTooltip(GameObject target)
        {
            var provider = target.GetComponent<GenericTooltipDataProvider>();
            var cursor = target.GetComponent<CursorOverTooltip>();
            if (provider != null && cursor != null) return;

            if (_tipPrefab == null)
            {
                _tipPrefab = AccessTools.Field(typeof(CursorOverTooltip), "tooltipPrefab");
                _tipOffsetToCenter = AccessTools.Field(typeof(CursorOverTooltip), "offsetToRectCenter");
            }
            var template = FindTooltipTemplate();
            if (template == null || _tipPrefab == null)
            {
                FFUIOverhaulMod.Log.Warning("[AutoUpgrade] No tooltip to copy for the lock button.");
                return;
            }

            if (provider == null)
            {
                // CursorOverTooltip reads the first data provider it finds, so
                // nothing else may come before ours.
                foreach (var mb in target.GetComponents<MonoBehaviour>())
                    if (mb is ITooltipDataProvider && !(mb is GenericTooltipDataProvider))
                        UnityEngine.Object.DestroyImmediate(mb);
                target.AddComponent<GenericTooltipDataProvider>();
            }
            if (cursor != null) return;   // it sets itself up in Start and finds the new provider then

            cursor = target.AddComponent<CursorOverTooltip>();
            _tipPrefab.SetValue(cursor, _tipPrefab.GetValue(template));
            _tipOffsetToCenter?.SetValue(cursor, _tipOffsetToCenter.GetValue(template));
            cursor.preferredOrientation = template.preferredOrientation;
            cursor.positionOffset = template.positionOffset;
            cursor.preventShowingOffscreen = template.preventShowingOffscreen;
            cursor.tooltipDelay = template.tooltipDelay;
            cursor.setTooltipAsChild = false;
            // Its Start skips setup on pooled UI, so don't rely on it.
            cursor.SetupInstance();
        }

        private static CursorOverTooltip? FindTooltipTemplate()
        {
            var window = FFUIOverhaulMod.GetBuildingInfoWindow() as UIBuildingInfoWindow_New;
            var relocate = window != null && window.relocateButton != null
                ? window.relocateButton.GetComponent<CursorOverTooltip>() : null;
            if (relocate != null && _tipPrefab?.GetValue(relocate) != null) return relocate;
            foreach (var c in Resources.FindObjectsOfTypeAll<CursorOverTooltip>())
                if (c != null && c.GetComponent<GenericTooltipDataProvider>() != null && _tipPrefab?.GetValue(c) != null)
                    return c;
            return null;
        }

        private static void Update(Host? h, Building? b)
        {
            if (!Alive(h)) return;
            h!.For = b;
            bool show = b != null;
            if (h.Go.activeSelf != show) h.Go.SetActive(show);
            if (!show) return;

            bool on = AutoUpgrade.Wants(b!);
            var sprite = on ? AutoUpgradeMenu.UnlockedSprite : AutoUpgradeMenu.LockedSprite;
            if (sprite != null && h.Icon.sprite != sprite) h.Icon.sprite = sprite;
            float alpha = AutoUpgradeStore.Get(b) == AutoUpgradeStore.Mode.Default ? 0.55f : 1f;
            if (Mathf.Abs(h.Icon.color.a - alpha) > 0.01f) h.Icon.color = new Color(1f, 1f, 1f, alpha);
            if (!h.Button.interactable) h.Button.interactable = true;
        }

        private static void OnClick(Host h)
        {
            var b = h.For;
            if (b == null) return;
            AutoUpgradeStore.Mode next;
            switch (AutoUpgradeStore.Get(b))
            {
                case AutoUpgradeStore.Mode.Default: next = AutoUpgradeStore.Mode.Always; break;
                case AutoUpgradeStore.Mode.Always: next = AutoUpgradeStore.Mode.Never; break;
                default: next = AutoUpgradeStore.Mode.Default; break;
            }
            AutoUpgradeStore.Set(b, next);
            FFUIOverhaulMod.Log.Msg($"[AutoUpgrade] {b.displayName}: {StateText(b)}");
        }

        private static void FillTooltip(GenericTooltipDataProvider tip, Host h)
        {
            var rows = tip.toolTipRowKeyNames;
            rows.Clear();
            tip.toolTipRowValues.Clear();
            var b = h.For;
            if (b == null) return;
            rows.Add(KcLoc.Tr("KeepClarity/autoupgrade/title", "Auto-Upgrade"));
            rows.Add(StateText(b));
            if (AutoUpgrade.Locked())
                rows.Add(KcLoc.Tr("KeepClarity/autoupgrade/paused", "Paused: the top-bar lock is on."));
            rows.Add(KcLoc.Tr("KeepClarity/autoupgrade/click", "Click to change: follow the category, always, or never."));
        }

        private static string StateText(Building b)
        {
            switch (AutoUpgradeStore.Get(b))
            {
                case AutoUpgradeStore.Mode.Always:
                    return KcLoc.Tr("KeepClarity/autoupgrade/always", "This building always upgrades on its own.");
                case AutoUpgradeStore.Mode.Never:
                    return KcLoc.Tr("KeepClarity/autoupgrade/never", "This building never upgrades on its own.");
            }
            if (b is TownCenter)
                return KcLoc.Tr("KeepClarity/autoupgrade/townCenter", "The Town Center upgrades on its own only when set here.");
            string category = AutoUpgrade.CategoryName(AutoUpgrade.EffectiveCategory(b));
            return AutoUpgrade.CategoryWants(b)
                ? string.Format(KcLoc.Tr("KeepClarity/autoupgrade/followsOn", "Follows {0}: upgrades on its own."), category)
                : string.Format(KcLoc.Tr("KeepClarity/autoupgrade/followsOff", "Follows {0}: doesn't upgrade on its own."), category);
        }
    }
}
