using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FFUIOverhaul
{
    /// <summary>
    /// Hotkey support for the Crop Field info window.
    ///
    /// Copy / Paste / Salvage fire through Button.onClick, so we click them by
    /// GameObject name (this also skips the custom EP Planting Almanac buttons and
    /// the AddClay/AddSand buttons). Expand and Clear can't be clicked:
    ///   - ExpandButton's GameObject is inactive when expand isn't the current
    ///     mode, so we call UICropInfoWindow.ExpandClicked() directly.
    ///   - ClearSelectedCrop is wired to a manual rect-hit handler
    ///     (UICropInfoScheduleBar.OnLMBClick), not Button.onClick, so a simulated
    ///     click does nothing; we call UICropInfoWindow.ClearDragItem() directly,
    ///     passing the currently-selected schedule crop (UIHorizontalDragItem.selected).
    /// </summary>
    internal static class CropfieldActions
    {
        // Copy / Paste / Salvage — fire the native button by name.
        public static void TryClickButton(string buttonName)
        {
            try
            {
                var win = FindActiveWindow();
                if (win == null) return;

                foreach (var s in win.GetComponentsInChildren<Selectable>(includeInactive: true))
                {
                    if (s == null || s.gameObject.name != buttonName) continue;
                    if (!s.gameObject.activeInHierarchy || !s.interactable)
                    {
                        FFUIOverhaulMod.Log.Msg($"[Cropfield] '{buttonName}' not available");
                        return;
                    }
                    var ped = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
                    ExecuteEvents.Execute(s.gameObject, ped, ExecuteEvents.pointerClickHandler);
                    return;
                }
                FFUIOverhaulMod.Log.Msg($"[Cropfield] button '{buttonName}' not found");
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning($"[Cropfield] {buttonName} failed: {e.Message}"); }
        }

        // Expand — direct call (the ExpandButton GameObject is inactive). This
        // mirrors the button: closes the window and begins resize-placement mode.
        public static void TryExpand()
        {
            try
            {
                var w = FindCropWindow();
                if (w == null) { FFUIOverhaulMod.Log.Msg("[Cropfield] no crop window for Expand"); return; }
                w.ExpandClicked();
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning($"[Cropfield] Expand failed: {e.Message}"); }
        }

        // Clear — direct call with the currently-selected schedule crop.
        public static void TryClearSelectedCrop()
        {
            try
            {
                var w = FindCropWindow();
                if (w == null) { FFUIOverhaulMod.Log.Msg("[Cropfield] no crop window for Clear"); return; }
                var sel = UIHorizontalDragItem.selected;
                if (sel == null)
                {
                    FFUIOverhaulMod.Log.Msg("[Cropfield] Clear: no crop selected — click a crop in the schedule first");
                    return;
                }
                w.ClearDragItem(sel);

                // After a programmatic clear, the schedule bar's draggable area is
                // still the EventSystem's selected object. The crop-picker popup is
                // opened from that area's Selectable.OnSelect, and Unity only fires
                // OnSelect when the selected object *changes* — so clicking the same
                // year again does nothing (you'd have to click elsewhere and back).
                // The native clear button sidesteps this because clicking it moves
                // the selection onto the button. Mirror that: drop the selection so
                // the next click on the same year is a fresh select → popup reopens.
                var es = EventSystem.current;
                if (es != null) es.SetSelectedGameObject(null);
            }
            catch (Exception e) { FFUIOverhaulMod.Log.Warning($"[Cropfield] Clear failed: {e.Message}"); }
        }

        // FindObjectsOfType costs 250-500 ms per call in this game, and it used to run on
        // EVERY crop hotkey press. Cache the active window instead: reuse it while it is
        // alive and active, otherwise re-scan at most once per second (null in between).
        // UICropInfoWindow and UICropInfoWindowGameLayer always share one GameObject (the
        // game does GetComponent<...> between them), so one cached GameLayer serves both.
        private const float RescanIntervalSeconds = 1f;
        private static UICropInfoWindowGameLayer? _cachedWindow;
        private static float _nextScanTime;

        private static UICropInfoWindowGameLayer? FindActiveWindow()
        {
            // != null is Unity's overloaded compare: also false once the window is destroyed.
            var cached = _cachedWindow;
            if (cached != null && cached.gameObject.activeInHierarchy) return cached;

            _cachedWindow = null;
            float now = Time.realtimeSinceStartup;
            if (now < _nextScanTime) return null;
            _nextScanTime = now + RescanIntervalSeconds;

            foreach (var w in UnityEngine.Object.FindObjectsOfType<UICropInfoWindowGameLayer>(includeInactive: true))
            {
                if (w != null && w.gameObject.activeInHierarchy)
                {
                    _cachedWindow = w;
                    return w;
                }
            }
            return null;
        }

        private static UICropInfoWindow? FindCropWindow()
        {
            var layer = FindActiveWindow();
            return layer != null ? layer.GetComponent<UICropInfoWindow>() : null;
        }
    }
}
