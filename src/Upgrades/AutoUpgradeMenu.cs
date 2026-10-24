using System;
using System.Collections.Generic;
using FFUIOverhaul.Localization;
using FFUIOverhaul.Settings.UI;
using HarmonyLib;
using MelonLoader;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FFUIOverhaul.Upgrades
{
    /// <summary>
    /// A small arrow next to the top bar's auto-upgrade lock. It opens a
    /// dropdown with a switch for each build-menu category and the
    /// most-upgrades-at-once stepper. The dropdown lives on its own overlay
    /// canvas, scaled like the top bar, with an invisible full-screen layer
    /// behind it so a click anywhere else closes it.
    ///
    /// It also keeps the top bar's lock and unlock sprites, which the
    /// building-window button reuses.
    /// </summary>
    internal static class AutoUpgradeMenu
    {
        internal static Sprite? LockedSprite { get; private set; }
        internal static Sprite? UnlockedSprite { get; private set; }

        private const float PanelWidth = 250f;

        private static GameObject? _caret;
        private static Image? _caretArrow;
        private static TextMeshProUGUI? _caretFallback;
        private static GameObject? _root;
        private static CanvasScaler? _scaler;
        private static RectTransform? _panel;
        private static TextMeshProUGUI? _title, _capLabel, _capValue, _hint;
        private static readonly List<Row> _rows = new List<Row>();

        private sealed class Row
        {
            internal BuildingData.BuildCategory Category;
            internal GameObject Check = null!;
            internal TextMeshProUGUI Label = null!;
        }

        internal static bool IsOpen => _root != null && _root.activeSelf;

        // ── Top bar ─────────────────────────────────────────────────────────

        internal static void Attach(UITopBar bar)
        {
            var lockImg = AccessTools.Field(typeof(UITopBar), "lockAutoUpgradesIcon")?.GetValue(bar) as Image;
            var unlockImg = AccessTools.Field(typeof(UITopBar), "unlockAutoUpgradesIcon")?.GetValue(bar) as Image;
            if (lockImg != null) LockedSprite = lockImg.sprite;
            if (unlockImg != null) UnlockedSprite = unlockImg.sprite;
            if (_caret != null || unlockImg == null) return;

            // Icons sit inside "Lock Auto Upgrades Toggle/LockAutoUpgradesBGImage/".
            // Walk up to the button itself (the icon may be inactive, so don't
            // rely on GetComponentInParent).
            Transform? t = unlockImg.transform;
            Selectable? toggle = null;
            for (int i = 0; i < 4 && t != null && toggle == null; i++)
            {
                toggle = t.GetComponent<Selectable>();
                if (toggle == null) t = t.parent;
            }
            var toggleTf = toggle != null ? toggle.transform : unlockImg.transform.parent?.parent;
            if (toggleTf == null || toggleTf.parent == null) return;

            _caret = new GameObject("KC_AutoUpgradeMenuButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            var rt = (RectTransform)_caret.transform;
            rt.SetParent(toggleTf.parent, false);
            rt.SetSiblingIndex(toggleTf.GetSiblingIndex() + 1);
            rt.sizeDelta = new Vector2(14f, 28f);
            var le = _caret.GetComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = 14f;
            le.minHeight = le.preferredHeight = 28f;
            _caret.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);   // invisible hit area

            var arrow = NewChild(rt, "Arrow");
            var art = (RectTransform)arrow.transform;
            art.sizeDelta = new Vector2(12f, 12f);
            art.localRotation = Quaternion.Euler(0f, 0f, -90f);   // the sprite points right; turn it down
            _caretArrow = arrow.AddComponent<Image>();
            _caretArrow.preserveAspect = true;
            _caretArrow.raycastTarget = false;
            _caretArrow.color = FFNativeAssets.TextPrimary;

            // Until the arrow sprite is loaded, show a plain "v".
            _caretFallback = AddText(rt, "v", 13f, FFNativeAssets.TextPrimary, TextAlignmentOptions.Center);
            Stretch((RectTransform)_caretFallback.transform);

            var btn = _caret.GetComponent<Button>();
            btn.targetGraphic = _caretArrow;
            btn.onClick.AddListener(Toggle);
            ApplyArrowSprite();
        }

        private static void ApplyArrowSprite()
        {
            if (_caretArrow == null || _caretArrow.sprite != null) return;
            var s = FFNativeAssets.DropdownArrow ?? FFNativeAssets.ArrowChevron;
            if (s == null) { _caretArrow.enabled = false; return; }
            _caretArrow.sprite = s;
            _caretArrow.enabled = true;
            if (_caretFallback != null) _caretFallback.gameObject.SetActive(false);
        }

        /// <summary>Every frame: hide the arrow when the feature is off, close
        /// the dropdown on Escape or when the top bar went away.</summary>
        internal static void Tick()
        {
            bool enabled = AutoUpgrade.Enabled;
            if (_caret != null && _caret.activeSelf != enabled) _caret.SetActive(enabled);
            if (_caret != null && enabled) ApplyArrowSprite();
            if (!IsOpen) return;
            if (!enabled || _caret == null || Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        private static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        private static void Open()
        {
            if (_caret == null) return;
            if (_root == null) Build();
            if (_root == null || _panel == null) return;

            // Scale like the top bar the arrow sits on.
            var barCanvas = _caret.GetComponentInParent<Canvas>();
            var rootCanvas = barCanvas != null ? barCanvas.rootCanvas : null;
            if (_scaler != null && rootCanvas != null && rootCanvas.scaleFactor > 0f)
                _scaler.scaleFactor = rootCanvas.scaleFactor;

            Refresh();
            _root.SetActive(true);

            // Hang the panel's top-right corner just under the arrow.
            var corners = new Vector3[4];
            ((RectTransform)_caret.transform).GetWorldCorners(corners);   // 3 = bottom right
            var cam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corners[3]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_root.transform, screen, null, out var local);
            _panel.anchoredPosition = local + new Vector2(0f, -4f);
        }

        internal static void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        // ── Dropdown ────────────────────────────────────────────────────────

        private static void Build()
        {
            _rows.Clear();
            _root = new GameObject("KC_AutoUpgradeMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            _scaler = _root.GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            // Click anywhere else to close.
            var blocker = NewChild(_root.transform, "ClickAway");
            Stretch((RectTransform)blocker.transform);
            var blockImg = blocker.AddComponent<Image>();
            blockImg.color = new Color(0f, 0f, 0f, 0f);
            var blockBtn = blocker.AddComponent<Button>();
            blockBtn.transition = Selectable.Transition.None;
            blockBtn.onClick.AddListener(Close);

            var panel = NewChild(_root.transform, "Panel");
            _panel = (RectTransform)panel.transform;
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(1f, 1f);
            _panel.sizeDelta = new Vector2(PanelWidth, 0f);
            var bg = panel.AddComponent<Image>();
            var frame = FFNativeAssets.PanelBorderThick ?? FFNativeAssets.PanelBorderDark;
            if (frame != null) { bg.sprite = frame; bg.type = Image.Type.Sliced; bg.color = new Color(1f, 1f, 1f, 0.95f); }
            else bg.color = new Color(0.11f, 0.09f, 0.09f, 0.95f);
            var vlg = panel.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 12);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = panel.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _title = AddText(_panel, "", 16f, FFNativeAssets.TextPrimary, TextAlignmentOptions.Left);
            _title.fontStyle = FontStyles.Bold | FontStyles.SmallCaps;
            _title.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            foreach (var cat in AutoUpgrade.Categories) AddCategoryRow(_panel, cat);

            var divider = NewChild(_panel, "Divider");
            divider.AddComponent<LayoutElement>().preferredHeight = 2f;
            var dimg = divider.AddComponent<Image>();
            var dsprite = FFNativeAssets.DividerSimple;
            if (dsprite != null) dimg.sprite = dsprite;
            else dimg.color = new Color(1f, 1f, 1f, 0.15f);

            AddCapRow(_panel);

            _hint = AddText(_panel, "", 12f, FFNativeAssets.TextDim, TextAlignmentOptions.Left);
            _hint.enableWordWrapping = true;

            _root.SetActive(false);
        }

        private static void AddCategoryRow(Transform parent, BuildingData.BuildCategory category)
        {
            var row = NewChild(parent, "Row_" + category);
            row.AddComponent<LayoutElement>().preferredHeight = 22f;
            var hit = row.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var box = NewChild(row.transform, "Box");
            var ble = box.AddComponent<LayoutElement>();
            ble.minWidth = ble.preferredWidth = 18f;
            ble.minHeight = ble.preferredHeight = 18f;
            var boxImg = box.AddComponent<Image>();
            var boxSprite = FFNativeAssets.CheckboxBox;
            if (boxSprite != null) { boxImg.sprite = boxSprite; boxImg.type = Image.Type.Sliced; }
            else boxImg.color = new Color(0f, 0f, 0f, 0.5f);
            boxImg.raycastTarget = false;

            var check = NewChild(box.transform, "Check");
            var crt = (RectTransform)check.transform;
            Stretch(crt);
            crt.offsetMin = new Vector2(2f, 2f);
            crt.offsetMax = new Vector2(-2f, -2f);
            var checkImg = check.AddComponent<Image>();
            var checkSprite = FFNativeAssets.CheckboxCheck ?? FFNativeAssets.IconCheckmark;
            if (checkSprite != null) checkImg.sprite = checkSprite;
            else checkImg.color = FFNativeAssets.TextChanged;
            checkImg.preserveAspect = true;
            checkImg.raycastTarget = false;

            var label = AddText(row.transform, "", 14f, FFNativeAssets.TextPrimary, TextAlignmentOptions.Left);
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var btn = row.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                var pref = AutoUpgrade.PrefFor(category);
                if (pref == null) return;
                pref.Value = !pref.Value;
                MelonPreferences.Save();
                Refresh();
            });

            _rows.Add(new Row { Category = category, Check = check, Label = label });
        }

        private static void AddCapRow(Transform parent)
        {
            var row = NewChild(parent, "CapRow");
            row.AddComponent<LayoutElement>().preferredHeight = 24f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _capLabel = AddText(row.transform, "", 14f, FFNativeAssets.TextPrimary, TextAlignmentOptions.Left);
            _capLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            AddStepButton(row.transform, -1);
            _capValue = AddText(row.transform, "", 15f, FFNativeAssets.TextPrimary, TextAlignmentOptions.Center);
            if (FFNativeAssets.FontNumbers != null) _capValue.font = FFNativeAssets.FontNumbers;
            var vle = _capValue.gameObject.AddComponent<LayoutElement>();
            vle.minWidth = vle.preferredWidth = 26f;
            AddStepButton(row.transform, +1);
        }

        /// <summary>A [▼] or [▲] button, in the look of Tended Wilds' priority stepper.</summary>
        private static void AddStepButton(Transform parent, int delta)
        {
            var go = NewChild(parent, delta < 0 ? "Down" : "Up");
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = 20f;
            le.minHeight = le.preferredHeight = 20f;
            var bg = go.AddComponent<Image>();
            var bgSprite = FFNativeAssets.CheckboxBox;
            if (bgSprite != null) { bg.sprite = bgSprite; bg.type = Image.Type.Sliced; }
            else bg.color = new Color(0f, 0f, 0f, 0.5f);

            var arrowSprite = FFNativeAssets.DropdownArrow ?? FFNativeAssets.ArrowChevron;
            if (arrowSprite != null)
            {
                var arrow = NewChild(go.transform, "Arrow");
                var art = (RectTransform)arrow.transform;
                art.sizeDelta = new Vector2(10f, 10f);
                art.localRotation = Quaternion.Euler(0f, 0f, delta < 0 ? -90f : 90f);
                var img = arrow.AddComponent<Image>();
                img.sprite = arrowSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = FFNativeAssets.TextPrimary;
            }
            else
            {
                var t = AddText(go.transform, delta < 0 ? "-" : "+", 15f, FFNativeAssets.TextPrimary, TextAlignmentOptions.Center);
                Stretch((RectTransform)t.transform);
            }

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                var pref = FFUIOverhaulMod.AutoUpgradeMaxSimultaneous;
                if (pref == null) return;
                int next = Mathf.Clamp(pref.Value + delta, AutoUpgrade.MinCap, AutoUpgrade.MaxCap);
                if (next == pref.Value) return;
                pref.Value = next;
                MelonPreferences.Save();
                Refresh();
            });
        }

        /// <summary>Fill in texts and states; runs every time the dropdown opens
        /// or changes, so it follows the game language and the settings panel.</summary>
        private static void Refresh()
        {
            if (_title != null) _title.text = KcLoc.Tr("KeepClarity/autoupgrade/title", "Auto-Upgrade");
            foreach (var row in _rows)
            {
                row.Label.text = AutoUpgrade.CategoryName(row.Category);
                var pref = AutoUpgrade.PrefFor(row.Category);
                row.Check.SetActive(pref != null && pref.Value);
            }
            if (_capLabel != null) _capLabel.text = KcLoc.Tr("KeepClarity/autoupgrade/atOnce", "Upgrades at once");
            if (_capValue != null) _capValue.text = AutoUpgrade.Cap.ToString();
            if (_hint != null)
                _hint.text = KcLoc.Tr("KeepClarity/autoupgrade/hint",
                    "The lock pauses all auto-upgrades. To set a single building, use the lock button in its window.");
        }

        // ── Helpers ─────────────────────────────────────────────────────────

        private static GameObject NewChild(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI AddText(Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            var go = NewChild(parent, "Text");
            var tmp = go.AddComponent<TextMeshProUGUI>();
            var font = FFNativeAssets.FontBody;
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            return tmp;
        }
    }

    [HarmonyPatch(typeof(UITopBar), "Start")]
    public class PatchTopBarAutoUpgradeMenu
    {
        public static void Postfix(UITopBar __instance)
        {
            try { AutoUpgradeMenu.Attach(__instance); }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning("[AutoUpgrade] Top-bar menu: " + e.Message); }
        }
    }
}
