using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace FFUIOverhaul.Patches
{
    /// <summary>
    /// The raid victory, recovered loot and salvage window (UISalvageSuccessEvent) draws one icon
    /// per loot stack. After a big raid every sword and coat arrives as its own stack of 1, so the
    /// window grows past the bottom of the screen and its OK button can't be reached; the window
    /// also blocks the rest of the game (it starts a ransom-style input lock).
    /// This merges stacks of the same item into one icon, then shrinks the window if it still
    /// doesn't fit the screen.
    /// </summary>
    [HarmonyPatch(typeof(UISalvageSuccessEvent), nameof(UISalvageSuccessEvent.SetItems))]
    internal static class LootWindowFit
    {
        private static bool On => FFUIOverhaulMod.EnableLootWindowFit?.Value ?? true;

        [HarmonyPrefix]
        private static void Prefix(ref List<Pair<Item, int>> items)
        {
            if (!On || items == null || items.Count < 2) return;
            try
            {
                var merged = new List<Pair<Item, int>>();
                var index = new Dictionary<string, int>();
                foreach (var p in items)
                {
                    if (p?.first == null) { merged.Add(p!); continue; }
                    string key = p.first.GetType().FullName + "|" + p.first.descriptionLocTag;
                    if (index.TryGetValue(key, out int at))
                        merged[at] = new Pair<Item, int>(merged[at].first, merged[at].second + p.second);
                    else { index[key] = merged.Count; merged.Add(new Pair<Item, int>(p.first, p.second)); }
                }
                if (merged.Count < items.Count)
                {
                    FFUIOverhaulMod.Log.Msg($"[LootWindow] merged {items.Count} loot stacks into {merged.Count}");
                    items = merged;
                }
            }
            catch (System.Exception e) { FFUIOverhaulMod.Log.Warning("[LootWindow] merge failed: " + e.Message); }
        }

        [HarmonyPostfix]
        private static void Postfix(UISalvageSuccessEvent __instance)
        {
            if (!On || __instance == null) return;
            __instance.StartCoroutine(FitNextFrame(__instance));
        }

        private static IEnumerator FitNextFrame(UISalvageSuccessEvent win)
        {
            yield return null;   // let the layout groups size the new rows first
            if (win == null) yield break;
            try
            {
                var rt = win.transform as RectTransform;
                if (rt == null) yield break;
                rt.localScale = Vector3.one;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                var canvas = win.GetComponentInParent<Canvas>();
                Camera? cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                float bottom = RectTransformUtility.WorldToScreenPoint(cam, corners[0]).y;
                float top = RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y;
                float height = top - bottom;
                float room = Screen.height * 0.92f;
                if (height <= room) yield break;

                float scale = Mathf.Max(0.3f, room / height);
                rt.localScale = new Vector3(scale, scale, 1f);
                // Pull it back on screen: centre it vertically.
                rt.GetWorldCorners(corners);
                bottom = RectTransformUtility.WorldToScreenPoint(cam, corners[0]).y;
                top = RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y;
                float shift = Screen.height * 0.5f - (top + bottom) * 0.5f;
                if (Mathf.Abs(shift) > 1f && rt.lossyScale.y > 0f)
                {
                    float perUnit = (top - bottom) / Mathf.Max(1f, rt.rect.height * scale);
                    rt.anchoredPosition += new Vector2(0f, shift / Mathf.Max(0.0001f, perUnit));
                }
                FFUIOverhaulMod.Log.Msg($"[LootWindow] window {height:F0}px tall on a {Screen.height}px screen; scaled to {scale:F2}");
            }
            catch (System.Exception e) { FFUIOverhaulMod.Log.Warning("[LootWindow] fit failed: " + e.Message); }
        }
    }
}
