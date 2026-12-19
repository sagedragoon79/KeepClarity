using System;
using System.Collections.Generic;
using System.Reflection;
using FFUIOverhaul.Localization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FFUIOverhaul.Patches
{
    /// <summary>
    /// Three additions to the Manage Buildings menu (X):
    ///   - a Fruit Trees type. Like Walls, which selects finished walls and wall
    ///     build sites together, it selects planted fruit trees
    ///     (FruitTreeResource) and fruit trees waiting to be planted
    ///     (FruitTreeBuildSite, planned object tagged "FruitTreeResource"). No
    ///     game type matched either, so they could only be handled one by one.
    ///     Salvage removes the planted trees at once and drops their wood, the
    ///     way it removes walls and fences.
    ///   - a Cancel Build Site button, which cancels every selected build site
    ///     and leaves finished buildings alone. The game's Salvage action
    ///     already cancels build sites, but its button only enables when the
    ///     selection holds a finished building, so a selection of build sites
    ///     alone couldn't be cancelled.
    ///   - a Halt Construction button, which pauses every selected build site
    ///     the way the build site window's toggle (and its hotkey) pauses one.
    ///     When every selected site is already halted it reads Resume
    ///     Construction and starts them again. The selection stays, so the
    ///     same button undoes it.
    /// Road build sites are left out, as the game's Salvage leaves them out.
    ///
    /// Manage mode picks one type at a time (Input_ManageMode.selectMode). The
    /// Fruit Trees type uses a flag bit the game doesn't (0x4000), so every
    /// game check sees no known type and selects nothing on its own.
    ///
    /// Planted fruit trees need two visual fixes. A fruit tree draws its outline
    /// on its current growth model (FruitTreeResource.SetHighlightState), which
    /// the game's shared highlight helper never reaches, so a selected tree
    /// didn't turn red. And nothing showed which trees were already marked for
    /// culling with their own Cull for Wood button, so while Fruit Trees is
    /// picked they get the light outline the Clear tool gives what it has marked.
    /// </summary>
    internal static class ManageBuildSites
    {
        internal const TerrainManagerBase.SelectMode FruitTrees = (TerrainManagerBase.SelectMode)0x4000;
        private const string RoadGroup = "roadBuildGroup";

        internal static bool Enabled =>
            FFUIOverhaulMod.EnableManageBuildSites != null && FFUIOverhaulMod.EnableManageBuildSites.Value;

        internal static Button? CancelButton;
        internal static Button? HaltButton;
        private static TMP_Text? _haltLabel;

        private static MethodInfo? _isValid, _add, _remove;
        private static bool _loggedError;

        internal static void LogOnce(string msg)
        {
            if (_loggedError) return;
            _loggedError = true;
            FFUIOverhaulMod.Log.Warning("[ManageBuildSites] " + msg);
        }

        internal static bool IsCancelable(GameObject? obj, out BuildSite? site)
        {
            site = obj != null ? obj.GetComponent<BuildSite>() : null;
            if (site == null) return false;
            var res = site.buildSiteResource;
            return res == null || res.buildGroup != RoadGroup;
        }

        internal static int CountCancelable(UIObjectSelection sel)
        {
            int n = 0;
            foreach (var obj in sel.selectedObjs)
                if (IsCancelable(obj, out _)) n++;
            return n;
        }

        private static bool BindSelection()
        {
            if (_isValid == null)
            {
                _isValid = AccessTools.Method(typeof(UIObjectSelection), "SelectedObjectIsValid");
                _add = AccessTools.Method(typeof(UIObjectSelection), "AddSelectedObject");
                _remove = AccessTools.Method(typeof(UIObjectSelection), "RemoveSelectedObject");
            }
            if (_isValid != null && _add != null && _remove != null) return true;
            LogOnce("selection methods not found");
            return false;
        }

        /// <summary>A planted fruit tree, living or dead, which Salvage removes.</summary>
        internal static bool IsSalvageable(GameObject? obj, out FruitTreeResource? tree)
        {
            tree = obj != null ? obj.GetComponent<FruitTreeResource>() : null;
            return tree != null;
        }

        /// <summary>Add (or with Shift, remove) the fruit trees in the dragged
        /// area: planted ones and ones waiting to be planted.</summary>
        internal static void SelectFruitTrees(UIObjectSelection sel, Rect selectionRect, Rect filterRect, bool deselect, bool useFow)
        {
            var terrain = UnitySingleton<GameManager>.Instance?.terrainManager;
            if (terrain == null || !BindSelection()) return;

            var found = new List<GameObject>();
            var sites = terrain.GetObjectsInRect("BuildSiteResource", selectionRect);
            if (sites != null)
                foreach (var obj in sites)
                {
                    var site = obj != null ? obj.GetComponent<BuildSite>() : null;
                    var prefab = site != null ? site.constructionData.prefabToConstruct : null;
                    if (prefab != null && prefab.CompareTag("FruitTreeResource")) found.Add(obj!);
                }
            var trees = terrain.GetObjectsInRect("FruitTreeResource", selectionRect);
            if (trees != null)
                foreach (var obj in trees)
                {
                    var tree = obj != null ? obj.GetComponent<FruitTreeResource>() : null;
                    if (tree != null) found.Add(obj!);
                }

            foreach (var obj in found)
            {
                if (!(bool)_isValid!.Invoke(sel, new object[] { obj, filterRect, useFow })) continue;
                (deselect ? _remove : _add)!.Invoke(sel, new object[] { obj });
            }
        }

        /// <summary>
        /// Before the game's Salvage runs: remove the selected planted fruit trees at once, the
        /// way Salvage removes walls and fences, and take them out of the selection so the game
        /// doesn't clear them its generic way afterwards.
        /// </summary>
        internal static void SalvageSelectedTrees(UIObjectSelection sel)
        {
            if (!BindSelection()) return;
            int trees = 0, logs = 0;
            foreach (var obj in new List<GameObject>(sel.selectedObjs))
            {
                if (!IsSalvageable(obj, out FruitTreeResource? tree) || tree == null) continue;
                _remove!.Invoke(sel, new object[] { tree.gameObject });
                logs += SalvageTree(tree);
                trees++;
            }
            if (trees > 0) FFUIOverhaulMod.Log.Msg($"[ManageBuildSites] Salvaged {trees} fruit tree(s); dropped {logs} logs.");
        }

        /// <summary>
        /// Drops the logs the tree holds, which is what chopping it would yield, as the wood pile
        /// wall and fence salvage leaves (BuildSiteResource.SpawnRefundedItemAtPosition: haulers
        /// collect it, and it decays after a year). Then destroys the tree. Its own OnDestroy
        /// does the rest: drops its fruit, frees its ground, and replants it when an arborist
        /// with auto-replant covers the spot, as after a vanilla cull. The pile goes beside the
        /// tree so it can't block that replant. Returns the logs dropped.
        /// </summary>
        private static int SalvageTree(FruitTreeResource tree)
        {
            var wbm = UnitySingleton<GameManager>.Instance?.workBucketManager;
            int logs = 0;
            if (wbm != null && tree.storage != null)
            {
                tree.storage.CancelAllReservations();   // a woodcutter already on the way lets go
                logs = (int)tree.storage.GetItemCount(wbm.itemLogs);
                if (logs > 0)
                {
                    var item = new Item(wbm.itemLogs);
                    item.needed = false;
                    Vector3 beside = tree.transform.position + new Vector3(2.5f, 0f, 2.5f);
                    BuildSiteResource.SpawnRefundedItemAtPosition(item, logs, beside, tree.gameObject);
                }
            }
            UnityEngine.Object.Destroy(tree.gameObject);
            return logs;
        }

        // ── trees already marked for culling ────────────────────────────────

        private const float MarkedCheckSeconds = 0.3f;
        private static readonly HashSet<FruitTreeResource> _shownMarked = new HashSet<FruitTreeResource>();
        private static float _nextMarkedCheck;

        /// <summary>
        /// While Manage Buildings has Fruit Trees picked, outlines every live tree marked for
        /// culling, and takes the outline off again when the mode closes or the tree is chopped.
        /// Manage mode never shows the game's "available objects" outline, so this keeps its own
        /// list. Runs from OnUpdate, a few times a second.
        /// </summary>
        internal static void TickMarkedTrees()
        {
            float now = Time.unscaledTime;
            if (now < _nextMarkedCheck) return;
            _nextMarkedCheck = now + MarkedCheckSeconds;

            try
            {
                bool showing = Enabled
                    && (Input_ManageMode.selectMode & FruitTrees) != 0
                    && Utils.InputStateHelper.IsOnStack("Input_ManageMode");
                var trees = showing ? UnitySingleton<GameManager>.Instance?.resourceManager?.fruitTreeResourceInstancesRO : null;

                var want = new HashSet<FruitTreeResource>();
                if (trees != null)
                    foreach (FruitTreeResource tree in trees)
                        if (tree != null && !tree.isDead && tree.isAvailableForChopping) want.Add(tree);

                _shownMarked.RemoveWhere(tree =>
                {
                    if (tree != null && want.Contains(tree)) return false;
                    if (tree != null) tree.UnsetHighlightState(CEHighlightState.ShowAvailableObjects);
                    return true;
                });
                foreach (FruitTreeResource tree in want)
                    if (_shownMarked.Add(tree)) tree.SetHighlightState(CEHighlightState.ShowAvailableObjects);
            }
            catch (Exception e) { LogOnce("marked trees: " + e.Message); }
        }

        /// <summary>AddSelectedObject only accepts known tags; let planted fruit trees in.</summary>
        internal static void AllowFruitTreeTag(UIObjectSelection sel)
        {
            if (AccessTools.Field(typeof(UIObjectSelection), "miscTags")?.GetValue(sel) is List<string> tags
                && !tags.Contains("FruitTreeResource"))
                tags.Add("FruitTreeResource");
        }

        internal static void ConfirmCancel(UIObjectSelection sel)
        {
            int n = CountCancelable(sel);
            if (n == 0) return;
            var gm = UnitySingleton<GameManager>.Instance;
            var loc = gm?.localizationManager;
            if (gm == null || gm.inputManager == null || loc == null) { CancelAll(sel); return; }
            var data = new ModalWindowData(
                KcLoc.Tr("KeepClarity/manage/cancelTitle", "Cancel Build Sites"),
                string.Format(KcLoc.Tr("KeepClarity/manage/cancelText", "Cancel {0} selected build sites? Finished buildings aren't affected."), n),
                loc.Localize("ModalWindowButton_Yes"),
                loc.Localize("ModalWindowButton_No"),
                () => CancelAll(sel), null, null);
            gm.inputManager.OpenModalWindow(data, sel.gameObject);
        }

        /// <summary>Cancel every selected build site, the way the game's Salvage does.</summary>
        internal static void CancelAll(UIObjectSelection sel)
        {
            int n = 0;
            foreach (var obj in new List<GameObject>(sel.selectedObjs))
            {
                if (!IsCancelable(obj, out var site) || site == null) continue;
                try
                {
                    var res = site.buildSiteResource;
                    if (res != null) res.Salvage(showConfirmation: false);
                    else site.DestroyBuildSite();
                    n++;
                }
                catch (Exception e) { LogOnce("cancel failed: " + e.Message); }
            }
            sel.ResetState();
            FFUIOverhaulMod.Log.Msg($"[ManageBuildSites] Cancelled {n} build site(s).");
        }

        /// <summary>True when any selected build site is still being built, so the button halts;
        /// false when all are halted already, so it resumes.</summary>
        internal static bool AnyBuilding(UIObjectSelection sel)
        {
            foreach (var obj in sel.selectedObjs)
                if (IsCancelable(obj, out var site) && site != null && site.constructionEnabled) return true;
            return false;
        }

        /// <summary>Halt every selected build site, or resume them when all are halted. This is
        /// the build site window's own toggle (BuildSite.constructionEnabled), which saves.</summary>
        internal static void ToggleHalt(UIObjectSelection sel)
        {
            bool enable = !AnyBuilding(sel);
            int n = 0;
            foreach (var obj in new List<GameObject>(sel.selectedObjs))
            {
                if (!IsCancelable(obj, out var site) || site == null) continue;
                try { site.constructionEnabled = enable; n++; }
                catch (Exception e) { LogOnce("halt failed: " + e.Message); }
            }
            Refresh(sel);
            FFUIOverhaulMod.Log.Msg($"[ManageBuildSites] {(enable ? "Resumed" : "Halted")} {n} build site(s).");
        }

        internal static void CreateButtons(UIObjectSelection sel)
        {
            if (CancelButton == null)
                CancelButton = CloneSalvageButton(sel, "KC_CancelBuildSitesButton", 1,
                    KcLoc.Tr("KeepClarity/manage/cancelButton", "Cancel Build Site"), () => ConfirmCancel(sel), out _);
            if (HaltButton == null)
                HaltButton = CloneSalvageButton(sel, "KC_HaltBuildSitesButton", 2,
                    KcLoc.Tr("KeepClarity/manage/haltButton", "Halt Construction"), () => ToggleHalt(sel), out _haltLabel);
            Refresh(sel);
        }

        /// <summary>A copy of the panel's Salvage button, placed <paramref name="slot"/> places after it.</summary>
        private static Button? CloneSalvageButton(UIObjectSelection sel, string name, int slot, string text,
            UnityEngine.Events.UnityAction onClick, out TMP_Text? label)
        {
            label = null;
            var salvage = AccessTools.Field(typeof(UIObjectSelection), "salvageWallsButton")?.GetValue(sel) as Button;
            if (salvage == null || salvage.transform.parent == null) { LogOnce("Salvage button not found"); return null; }

            var go = UnityEngine.Object.Instantiate(salvage.gameObject, salvage.transform.parent, false);
            go.name = name;
            go.transform.SetSiblingIndex(salvage.transform.GetSiblingIndex() + slot);

            // A clone keeps I2's Localize components, which would put "Salvage" back.
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().FullName == "I2.Loc.Localize")
                    UnityEngine.Object.Destroy(mb);
            foreach (var tip in go.GetComponentsInChildren<GenericTooltipDataProvider>(true))
                UnityEngine.Object.Destroy(tip);

            label = go.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                float size = label.fontSize;
                label.text = text;
                label.enableAutoSizing = true;
                label.fontSizeMax = size;
                label.fontSizeMin = Mathf.Max(8f, size * 0.6f);
            }

            var button = go.GetComponent<Button>();
            if (button == null) { UnityEngine.Object.Destroy(go); label = null; return null; }
            button.onClick = new Button.ButtonClickedEvent();   // drop Salvage's handlers, persistent ones included
            button.onClick.AddListener(onClick);

            // Outside a layout group the copy would sit on top of Salvage; put it underneath.
            if (salvage.transform.parent.GetComponent<LayoutGroup>() == null)
            {
                var rt = (RectTransform)go.transform;
                var srt = (RectTransform)salvage.transform;
                rt.anchoredPosition = srt.anchoredPosition - new Vector2(0f, (srt.rect.height + 4f) * slot);
            }
            return button;
        }

        private static FieldInfo? _salvageField;

        internal static void Refresh(UIObjectSelection sel)
        {
            if (!Enabled)
            {
                if (CancelButton != null && CancelButton.gameObject.activeSelf) CancelButton.gameObject.SetActive(false);
                if (HaltButton != null && HaltButton.gameObject.activeSelf) HaltButton.gameObject.SetActive(false);
                return;
            }
            int sites = CountCancelable(sel);
            if (HaltButton != null)
            {
                if (!HaltButton.gameObject.activeSelf) HaltButton.gameObject.SetActive(true);
                HaltButton.interactable = sites > 0;
                if (_haltLabel != null)
                    _haltLabel.text = sites > 0 && !AnyBuilding(sel)
                        ? KcLoc.Tr("KeepClarity/manage/resumeButton", "Resume Construction")
                        : KcLoc.Tr("KeepClarity/manage/haltButton", "Halt Construction");
            }
            if (CancelButton != null)
            {
                if (!CancelButton.gameObject.activeSelf) CancelButton.gameObject.SetActive(true);
                CancelButton.interactable = sites > 0;
            }

            // The game enables Salvage only for finished buildings; planted fruit
            // trees can be salvaged too.
            bool trees = false;
            foreach (var obj in sel.selectedObjs)
                if (IsSalvageable(obj, out _)) { trees = true; break; }
            if (!trees) return;
            _salvageField ??= AccessTools.Field(typeof(UIObjectSelection), "salvageWallsButton");
            if (_salvageField?.GetValue(sel) is Button salvage) salvage.interactable = true;
        }
    }

    [HarmonyPatch(typeof(UIObjectSelection), "Start")]
    public class PatchManageCancelButton
    {
        public static void Postfix(UIObjectSelection __instance)
        {
            try
            {
                ManageBuildSites.CancelButton = null;   // new scene, new panel
                ManageBuildSites.HaltButton = null;
                ManageBuildSites.AllowFruitTreeTag(__instance);
                ManageBuildSites.CreateButtons(__instance);
            }
            catch (Exception e) { ManageBuildSites.LogOnce("button: " + e.Message); }
        }
    }

    /// <summary>
    /// The selection's red outline, on the fruit tree's growth model where it shows. The game
    /// sets and clears it through this one helper for every select, deselect and reset.
    /// </summary>
    [HarmonyPatch(typeof(MiscUtilities), nameof(MiscUtilities.ChangeHighlightState),
        new[] { typeof(GameObject), typeof(CEHighlightState), typeof(bool) })]
    public class PatchFruitTreeSelectionOutline
    {
        public static void Postfix(GameObject obj, CEHighlightState state, bool highlight)
        {
            if (state != CEHighlightState.SelectedForClearing || obj == null || !ManageBuildSites.Enabled) return;
            var tree = obj.GetComponent<FruitTreeResource>();
            if (tree == null) return;
            if (highlight) tree.SetHighlightState(state);
            else tree.UnsetHighlightState(state);
        }
    }

    /// <summary>The game's Salvage, confirmed: remove the selected planted fruit trees first.</summary>
    [HarmonyPatch(typeof(UIObjectSelection), nameof(UIObjectSelection.ClearSelectedObjects))]
    public class PatchManageCullFruitTrees
    {
        public static void Prefix(UIObjectSelection __instance)
        {
            try
            {
                if (ManageBuildSites.Enabled) ManageBuildSites.SalvageSelectedTrees(__instance);
            }
            catch (Exception e) { ManageBuildSites.LogOnce("salvage: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(UIObjectSelection), "ToggleSelectionUI")]
    public class PatchManageCancelButtonState
    {
        public static void Postfix(UIObjectSelection __instance)
        {
            try { ManageBuildSites.Refresh(__instance); }
            catch (Exception e) { ManageBuildSites.LogOnce("button state: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(UIObjectSelection), nameof(UIObjectSelection.OnClearAllSelectionMade))]
    public class PatchManageSelectFruitTrees
    {
        public static void Postfix(UIObjectSelection __instance, TerrainManagerBase.SelectMode selectMode,
            Rect selectionRect, Rect filterRect, bool deselect, bool useFow)
        {
            try
            {
                if (!ManageBuildSites.Enabled || (selectMode & ManageBuildSites.FruitTrees) == 0) return;
                ManageBuildSites.SelectFruitTrees(__instance, selectionRect, filterRect, deselect, useFow);
            }
            catch (Exception e) { ManageBuildSites.LogOnce("fruit trees: " + e.Message); }
        }
    }

    /// <summary>Adds the Fruit Trees toggle to the Manage Buildings type list.
    /// The game clears and rebuilds the list each time, so this adds it once
    /// per rebuild; the check below makes sure it never shows twice.</summary>
    [HarmonyPatch(typeof(UISelectModeToggleWindow), "PopulateWidgets")]
    public class PatchManageFruitTreesToggle
    {
        private static FieldInfo? _source, _widgets, _border, _title, _mode;
        private static MethodInfo? _addWidget;

        public static void Postfix(UISelectModeToggleWindow __instance)
        {
            try
            {
                if (_source == null)
                {
                    _source = AccessTools.Field(typeof(UISelectModeToggleWindow), "sourceType");
                    _widgets = AccessTools.Field(typeof(UISelectModeToggleWindow), "widgetList");
                    _border = AccessTools.Field(typeof(UISelectModeToggleWindow), "borderImage");
                    _addWidget = AccessTools.Method(typeof(UISelectModeToggleWindow), "AddWidget");
                    _title = AccessTools.Field(typeof(UISelectModeWidget), "titleText");
                    _mode = AccessTools.Field(typeof(UISelectModeWidget), "selectMode");
                }
                if (_source == null || _addWidget == null) return;
                if (!(_source.GetValue(__instance) is UISelectModeToggleWindow.SelectModeSourceType source)
                    || source != UISelectModeToggleWindow.SelectModeSourceType.MANAGE_MODE) return;

                if (!ManageBuildSites.Enabled)
                {
                    // Turned off while Fruit Trees was picked: fall back to the game's default type.
                    if ((Input_ManageMode.selectMode & ManageBuildSites.FruitTrees) != 0)
                        Input_ManageMode.selectMode = TerrainManagerBase.SelectMode.SelectWalls;
                    return;
                }

                if (_widgets?.GetValue(__instance) is List<UISelectModeToggleWidget> existing)
                    foreach (var w in existing)
                        if (w != null && _mode?.GetValue(w) is TerrainManagerBase.SelectMode m && m == ManageBuildSites.FruitTrees)
                            return;

                _addWidget.Invoke(__instance, new object[] { ManageBuildSites.FruitTrees });
                if (_widgets?.GetValue(__instance) is List<UISelectModeToggleWidget> list && list.Count > 0
                    && _title?.GetValue(list[list.Count - 1]) is TMP_Text title)
                    title.text = KcLoc.Tr("KeepClarity/manage/fruitTrees", "Fruit Trees");
                // The game keeps the border on top of the list.
                if (_border?.GetValue(__instance) is Image border) border.transform.SetAsLastSibling();
            }
            catch (Exception e) { ManageBuildSites.LogOnce("toggle: " + e.Message); }
        }
    }
}
