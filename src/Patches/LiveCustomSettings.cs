using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using FFUIOverhaul.Localization;
using FFUIOverhaul.Settings.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FFUIOverhaul.Patches
{
    /// <summary>
    /// Makes the tick boxes in the top bar's difficulty window clickable, so a custom game's
    /// settings can change mid-game.
    ///
    /// The window (UIDifficultyLevelQuickView) reuses the setup screen's tick boxes and
    /// disables them in Start; nothing else stops them working. The settings are statics on
    /// SettingsManager, which every save writes and every load reads back, so a change is kept
    /// with the town. Most are read whenever they matter, so setting the static is the whole
    /// change. Three are read once when the town loads, and this applies them by hand:
    ///   - Disable Disease: DiseaseManager.Start adds the daily disease roll only when disease
    ///     is on. Turning it off removes the roll; turning it on adds it back, after the
    ///     one-time setup the game runs when play starts, if that never ran.
    ///   - Disable Raider Attacks: CombatManager.Initialize picks the raid table (Easy when
    ///     off); this picks it again. Camps already on the map keep their strength.
    ///   - Free Buildings: BuildManager.Start clears every building's prerequisites, and the
    ///     top bar locks auto-upgrades and shows the add-villagers control. Turning it on does
    ///     the same. Turning it off brings costs back, but buildings stay unlocked until a
    ///     reload, since the prerequisites are gone.
    /// Disable Animal Attacks stops or resumes new predator dens at once; which animal groups
    /// roam is picked when the town loads. Each box's tooltip says when its change applies.
    /// </summary>
    internal static class LiveCustomSettings
    {
        private sealed class Option
        {
            internal readonly string Field;      // the window's CEToggle field, and the SettingsManager static
            internal readonly string TipKey;
            internal readonly string TipEnglish;
            internal readonly Action<bool> Apply;

            internal Option(string field, string tipKey, string tipEnglish, Action<bool> apply)
            {
                Field = field;
                TipKey = tipKey;
                TipEnglish = tipEnglish;
                Apply = apply;
            }
        }

        private const string Now = "Takes effect right away.";

        private static readonly Option[] Options =
        {
            new Option("cstmDisableDisease", "disease",
                "Takes effect right away. Villagers who are already sick finish their illness.",
                v => { SettingsManager.cstmDisableDisease = v; ApplyDisease(on: !v); }),
            new Option("cstmDisableHunger", "now", Now, v => SettingsManager.cstmDisableHunger = v),
            new Option("cstmDisableCropDisease", "now", Now, v => SettingsManager.cstmDisableCropDisease = v),
            new Option("cstmDisableAnimalAttacks", "animals",
                "New predator dens stop or resume right away. Which animals roam changes after you save and reload, and animals already on the map stay.",
                v => SettingsManager.cstmDisableAnimalAttacks = v),
            new Option("cstmDisableRaiderAttacks", "raiders",
                "Raids follow the new setting right away. Raider camps already on the map keep their strength until you save and reload.",
                v => { SettingsManager.cstmDisableRaiderAttacks = v; ApplyRaiders(disabled: v); }),
            new Option("cstmDisableDesirability", "now", Now, v => SettingsManager.cstmDisableDesirability = v),
            new Option("cstmDisableSpirituality", "spirituality",
                "Takes effect right away. Ancient ruins already on the map stay.",
                v => SettingsManager.cstmDisableSpirituality = v),
            new Option("cstmEnableFreeBuildings", "freeBuildings",
                "Turning it on unlocks every building right away. Turning it off brings back costs right away, but buildings stay unlocked until you save and reload.",
                v => { SettingsManager.cstmEnableFreeBuildings = v; ApplyFreeBuildings(on: v); }),
        };

        private static bool _loggedError;

        internal static bool Enabled =>
            FFUIOverhaulMod.EditableCustomSettings != null && FFUIOverhaulMod.EditableCustomSettings.Value;

        internal static void LogOnce(string msg)
        {
            if (_loggedError) return;
            _loggedError = true;
            FFUIOverhaulMod.Log.Warning("[LiveCustomSettings] " + msg);
        }

        /// <summary>Unlocks the window's tick boxes and gives each one a tooltip. Runs once per window.</summary>
        internal static void Unlock(UIDifficultyLevelQuickView view)
        {
            CursorOverTooltip? template = FindTooltipTemplate();
            foreach (Option option in Options)
            {
                if (!(AccessTools.Field(typeof(UIDifficultyLevelQuickView), option.Field)?.GetValue(view) is CEToggle toggle)) continue;

                Brighten(toggle);
                toggle.SetActive(true);   // also redraws it, with the gold tick
                Option o = option;
                toggle.onValueChanged += t => OnToggled(o, t);
                if (template != null) AddTooltip(toggle, o, template);
            }
        }

        // ── the tick ─────────────────────────────────────────────────────────

        private const string GoldTickName = "BTN_Checkbox01_DOWN";
        private static FieldInfo? _toggledOnSprite, _targetImage;
        private static Sprite? _goldTick;
        private static readonly ConditionalWeakTable<CEToggle, Sprite> _greyTicks = new ConditionalWeakTable<CEToggle, Sprite>();

        /// <summary>
        /// The setup screen's gold tick. The window's boxes tick with a greyed copy
        /// (BTN_Checkbox01_DOWN_DISABLED), since they were built to be looked at only. The gold
        /// one lives in the menu's asset file, so look on loaded images first, then on every
        /// loaded sprite.
        /// </summary>
        private static Sprite? GoldTick()
        {
            if (_goldTick != null) return _goldTick;
            _goldTick = FFNativeAssets.CheckboxCheck;
            if (_goldTick != null) return _goldTick;
            foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sprite != null && sprite.name == GoldTickName) return _goldTick = sprite;
            }
            return null;
        }

        private static void Brighten(CEToggle toggle)
        {
            _toggledOnSprite ??= AccessTools.Field(typeof(CEToggle), "toggledOnSprite");
            Sprite? gold = GoldTick();
            if (gold != null && _toggledOnSprite != null)
            {
                if (_toggledOnSprite.GetValue(toggle) is Sprite grey && !_greyTicks.TryGetValue(toggle, out _)) _greyTicks.Add(toggle, grey);
                _toggledOnSprite.SetValue(toggle, gold);
                return;
            }

            // No gold tick loaded: tint the grey one instead.
            _targetImage ??= AccessTools.Field(typeof(CEToggle), "targetImage");
            if (_targetImage?.GetValue(toggle) is Image image && image != null) image.color = new Color(1f, 0.80f, 0.35f, 1f);
        }

        /// <summary>Back to the window's own look, for a box locked again.</summary>
        private static void Dim(CEToggle toggle)
        {
            if (_toggledOnSprite != null && _greyTicks.TryGetValue(toggle, out Sprite grey)) _toggledOnSprite.SetValue(toggle, grey);
            if (_targetImage?.GetValue(toggle) is Image image && image != null) image.color = Color.white;
        }

        private static void OnToggled(Option option, CEToggle toggle)
        {
            if (!Enabled)
            {
                // Turned off while the window was open: put the box back and lock it again.
                bool current = AccessTools.Field(typeof(SettingsManager), option.Field)?.GetValue(null) is bool b && b;
                Dim(toggle);
                toggle.SetToggledWithoutNotify(current);
                toggle.SetActive(false);
                return;
            }

            try
            {
                option.Apply(toggle.isToggledOn);
                FFUIOverhaulMod.Log.Msg($"[LiveCustomSettings] {option.Field} = {toggle.isToggledOn}");
            }
            catch (Exception e)
            {
                LogOnce($"{option.Field}: {e.Message}");
            }
        }

        // ── the three settings the game reads only at load ──────────────────

        private static MethodInfo? _onDayPassed, _onGameReadyToPlay;
        private static readonly ConditionalWeakTable<DiseaseManager, object> _readyRan = new ConditionalWeakTable<DiseaseManager, object>();
        private static readonly object Marker = new object();

        /// <summary>The game's one-time disease setup ran for this manager (it runs when play starts, if disease is on).</summary>
        internal static void MarkDiseaseReady(DiseaseManager manager)
        {
            if (!_readyRan.TryGetValue(manager, out _)) _readyRan.Add(manager, Marker);
        }

        private static void ApplyDisease(bool on)
        {
            var gm = UnitySingleton<GameManager>.Instance;
            DiseaseManager? manager = gm != null ? gm.diseaseManager : null;
            EventManager? events = gm != null ? gm.eventManager : null;
            if (manager == null || events == null) return;

            _onDayPassed ??= AccessTools.Method(typeof(DiseaseManager), "OnDayPassed");
            if (_onDayPassed == null)
            {
                LogOnce("DiseaseManager.OnDayPassed not found; disease changes apply after a reload");
                return;
            }

            var daily = (EventManager.EventDelegate<DayPassedEvent>)Delegate.CreateDelegate(
                typeof(EventManager.EventDelegate<DayPassedEvent>), manager, _onDayPassed);

            // The game's listener list doesn't check for duplicates, so take it off before
            // putting it on: the daily roll can never run twice.
            events.RemoveListener(daily);
            if (!on) return;

            if (!_readyRan.TryGetValue(manager, out _))
            {
                _onGameReadyToPlay ??= AccessTools.Method(typeof(DiseaseManager), "OnGameReadyToPlay");
                _onGameReadyToPlay?.Invoke(manager, new object?[] { null });   // the postfix marks it
            }
            events.AddListener(daily);
        }

        private static void ApplyRaiders(bool disabled)
        {
            var gm = UnitySingleton<GameManager>.Instance;
            CombatManager? combat = gm != null ? gm.combatManager : null;
            if (combat == null) return;

            // The same pick CombatManager.Initialize makes.
            SettingsManager.Difficulty difficulty = !SettingsManager.pacifistMode && !disabled
                ? SettingsManager.raiderDifficultyValue
                : SettingsManager.Difficulty.Easy;
            combat.SetupRaiderDifficulty((int)difficulty);
        }

        private static FieldInfo? _addVillagersControl;

        private static void ApplyFreeBuildings(bool on)
        {
            var gm = UnitySingleton<GameManager>.Instance;
            BuildManager? build = gm != null ? gm.buildManager : null;
            if (build == null) return;
            UITopBar? bar = build.uiTopBar;

            if (on)
            {
                build.ClearBuildingPrereqs();
                if (bar != null) bar.LockAutoUpgrades(true);
            }

            if (bar == null) return;
            _addVillagersControl ??= AccessTools.Field(typeof(UITopBar), "addVillagersControl");
            if (_addVillagersControl?.GetValue(bar) is GameObject control && control != null) control.SetActive(on);
        }

        // ── tooltips ─────────────────────────────────────────────────────────

        private static FieldInfo? _tipPrefab, _tipParent, _tipOffsetToCenter;

        /// <summary>The bar's resource icons' tooltip, so these match the game's own.</summary>
        private static CursorOverTooltip? FindTooltipTemplate()
        {
            var gm = UnitySingleton<GameManager>.Instance;
            UITopBar? bar = gm != null && gm.buildManager != null ? gm.buildManager.uiTopBar : null;
            if (bar == null) return null;

            _tipPrefab ??= AccessTools.Field(typeof(CursorOverTooltip), "tooltipPrefab");
            foreach (string field in new[] { "logsValueText", "stoneValueText", "planksValueText", "firewoodValueText" })
            {
                if (AccessTools.Field(typeof(UITopBar), field)?.GetValue(bar) is Component text)
                {
                    CursorOverTooltip? cursor = text.GetComponentInParent<CursorOverTooltip>(true);
                    if (cursor != null && _tipPrefab?.GetValue(cursor) != null) return cursor;
                }
            }
            return null;
        }

        /// <summary>
        /// A game tooltip is a CursorOverTooltip plus a data provider on the same object; the
        /// cursor reads the provider when it sets up, so the provider goes on first. It opens to
        /// the right of the box, anchored to it, so it never covers the other boxes.
        /// </summary>
        private static void AddTooltip(CEToggle toggle, Option option, CursorOverTooltip template)
        {
            GameObject go = toggle.gameObject;
            if (go.GetComponent<CursorOverTooltip>() != null) return;

            var provider = go.GetComponent<GenericTooltipDataProvider>() ?? go.AddComponent<GenericTooltipDataProvider>();
            TMP_Text? title = FindTitle(toggle.transform);
            provider.onPreSendProviderToReceiver = () =>
            {
                List<string> rows = provider.toolTipRowKeyNames;
                rows.Clear();
                provider.toolTipRowValues.Clear();
                if (title != null && !string.IsNullOrEmpty(title.text)) rows.Add(title.text);
                rows.Add(KcLoc.Tr("KeepClarity/liveSettings/" + option.TipKey, option.TipEnglish));
            };

            var cursor = go.AddComponent<CursorOverTooltip>();
            _tipParent ??= AccessTools.Field(typeof(CursorOverTooltip), "tooltipParent");
            _tipOffsetToCenter ??= AccessTools.Field(typeof(CursorOverTooltip), "offsetToRectCenter");
            _tipPrefab?.SetValue(cursor, _tipPrefab.GetValue(template));
            _tipParent?.SetValue(cursor, _tipParent.GetValue(template));
            _tipOffsetToCenter?.SetValue(cursor, _tipOffsetToCenter.GetValue(template));
            cursor.preferredOrientation = TooltipOrientation.Right;
            cursor.positionOffset = Vector2.zero;
            cursor.preventShowingOffscreen = template.preventShowingOffscreen;
            cursor.tooltipDelay = template.tooltipDelay;
            cursor.setTooltipAsChild = false;
            cursor.objectForPosition = (RectTransform)go.transform;
        }

        /// <summary>The row's own label ("TextArea/TitleText" beside the box), for the tooltip's first line.</summary>
        private static TMP_Text? FindTitle(Transform from)
        {
            Transform? level = from;
            for (int up = 0; up < 3 && level != null; up++, level = level.parent)
            {
                Transform? title = level.Find("TextArea/TitleText");
                if (title != null) return title.GetComponent<TMP_Text>();
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(UIDifficultyLevelQuickView), "Start")]
    public class PatchQuickViewEditable
    {
        public static void Postfix(UIDifficultyLevelQuickView __instance)
        {
            if (!LiveCustomSettings.Enabled) return;
            try { LiveCustomSettings.Unlock(__instance); }
            catch (Exception e) { LiveCustomSettings.LogOnce("unlock: " + e.Message); }
        }
    }

    /// <summary>Remembers that the game ran its one-time disease setup, so it never runs twice.</summary>
    [HarmonyPatch(typeof(DiseaseManager), "OnGameReadyToPlay")]
    public class PatchDiseaseReady
    {
        public static void Postfix(DiseaseManager __instance) => LiveCustomSettings.MarkDiseaseReady(__instance);
    }
}
