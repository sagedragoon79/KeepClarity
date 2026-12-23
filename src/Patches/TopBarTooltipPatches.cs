using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using FFUIOverhaul.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FFUIOverhaul.Patches
{
    [HarmonyPatch(typeof(UITopBar), "Start")]
    public class PatchUITopBarStart
    {
        public static void Postfix(UITopBar __instance)
        {
            TopBarSlots.Rebuild(__instance);
        }

        internal static GameObject? TryAddItemEntry(UITopBar __instance, string itemId, string entryName)
        {
            try
            {
                var entry = AddItemEntry(__instance, itemId, entryName);
                if (entry == null)
                    FFUIOverhaulMod.Log.Warning($"[TopBar] {entryName}: AddItemEntry returned null (brickValueText reflection failed?)");
                return entry;
            }
            catch (Exception e)
            {
                FFUIOverhaulMod.Log.Warning($"[TopBar] {entryName}: {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
                return null;
            }
        }

        /// <summary>
        /// Clone the brick entry (known-good icon path), swap its icon to the
        /// given itemId's sprite, and insert the clone just before the parent's
        /// last child (so it ends up right after the previous resource entry).
        /// </summary>
        private static GameObject? AddItemEntry(UITopBar __instance, string itemId, string entryName)
        {
            var brickText = (TextMeshProUGUI)ReflectionHelper.GetPrivateField("brickValueText", __instance);
            if (brickText == null) return null;

            var brickEntry = ((TMP_Text)brickText).transform.parent.gameObject;
            var parent = brickEntry.transform.parent;

            var lastChild = parent.GetChild(parent.childCount - 1);
            lastChild.parent = null;

            var entry = UnityEngine.Object.Instantiate(brickEntry);
            entry.name = entryName;
            entry.transform.parent = parent;

            lastChild.parent = parent;

            var sprite = GlobalAssets.itemSetupData?.GetItemEntry(itemId)?.icon;
            if (sprite != null)
            {
                var iconImage = entry.transform.GetChild(0).GetChild(0).GetComponent<Image>();
                if (iconImage != null) iconImage.sprite = sprite;
            }

            var valueText = entry.transform.GetChild(1).GetComponent<TextMeshProUGUI>();
            if (valueText != null) ((TMP_Text)valueText).text = "0";

            var tooltipProvider = entry.GetComponent<GenericTooltipDataProvider>();
            if (tooltipProvider != null)
            {
                // The clone carries Brick's title row ("Bricks"), already localized in
                // Awake. Retitle it with this item's own name term so the tooltip is right
                // before the first producer rebuild (which only runs while unpaused).
                string? nameTag = null;
                try { nameTag = GlobalAssets.itemSetupData?.GetItemEntry(itemId)?.descriptionLocKey; } catch { }
                if (!string.IsNullOrEmpty(nameTag)) tooltipProvider.SetTooltipRowLocalizationTags(nameTag);
                else tooltipProvider.SetTooltipRowLocalizationTags();
            }

            return entry;
        }

        // Resource tooltip enhancement happens in UpdateResourceValues postfix.
    }

    [HarmonyPatch(typeof(UITopBar), "UpdateResourceValues")]
    public class PatchUITopBarUpdateValues
    {
        public static void Postfix(UITopBar __instance)
        {
            // Rebuild the extra entries if the slot settings changed (applies live).
            if (TopBarSlots.SyncIfChanged(__instance)) InvalidateCustomTooltipTargets();
            foreach (var e in TopBarSlots.Entries)
                UpdateCustomEntryValue(e.Entry, e.ItemId);
            EnhanceTooltipValues(__instance);
        }

        private static void UpdateCustomEntryValue(GameObject? entry, string itemId)
        {
            if (entry == null) return;
            var rm = UnitySingleton<GameManager>.Instance?.resourceManager;
            if (rm == null) return;
            var info = rm.GetItemInfo(itemId);
            if (info == null) return;

            var valueText = entry.transform.GetChild(1).GetComponent<TextMeshProUGUI>();
            if (valueText != null) ((TMP_Text)valueText).text = info.unusedCount.ToString();
        }

        // Tooltip rebuild scheduling.
        //
        // PopulateProducerTooltip iterates rm.allBuildingsRO (~200 buildings late
        // game) and runs a LINQ sort. Doing that 10× per UITopBar tick was the
        // hottest path in the mod. Strategy: stagger + throttle.
        //
        //   - Stagger: one resource per tick, round-robin via _tooltipCursor.
        //   - Throttle: skip if that resource was rebuilt < TooltipRefreshInterval ago.
        //
        // Producer counts come from a 12-month rolling average — being up to 5s
        // stale is invisible to the player. Cached GenericTooltipDataProvider per
        // resource avoids re-running reflection on every tick.
        private const float TooltipRefreshInterval = 5f;
        private static int _tooltipCursor;

        private sealed class TooltipTarget
        {
            public string ItemId = "";
            public string? VanillaFieldName;            // for built-in resources, looked up via reflection
            public Func<GameObject?>? CustomEntryGetter; // for resources we inject (Iron/Sand/Glass/Coal)
            public GenericTooltipDataProvider? CachedProvider;
            public float LastBuiltUnscaledTime = -999f;
        }

        private static readonly TooltipTarget[] _vanillaTargets =
        {
            new() { ItemId = "ItemLogs",       VanillaFieldName = "logsValueText" },
            new() { ItemId = "ItemWoodPlanks", VanillaFieldName = "planksValueText" },
            new() { ItemId = "ItemFirewood",   VanillaFieldName = "firewoodValueText" },
            new() { ItemId = "ItemStone",      VanillaFieldName = "stoneValueText" },
            new() { ItemId = "ItemClay",       VanillaFieldName = "clayValueText" },
            new() { ItemId = "ItemBrick",      VanillaFieldName = "brickValueText" },
        };

        // Targets for the configurable extra entries; rebuilt when the slots change.
        private static List<TooltipTarget>? _customTargets;

        internal static void InvalidateCustomTooltipTargets() => _customTargets = null;

        private static List<TooltipTarget> CustomTargets()
        {
            if (_customTargets != null) return _customTargets;
            _customTargets = new List<TooltipTarget>();
            foreach (var e in TopBarSlots.Entries)
            {
                var go = e.Entry;
                _customTargets.Add(new TooltipTarget { ItemId = e.ItemId, CustomEntryGetter = () => go });
            }
            return _customTargets;
        }

        private static void EnhanceTooltipValues(UITopBar __instance)
        {
            var gm = UnitySingleton<GameManager>.Instance;
            if (gm == null) return;
            var rm = gm.resourceManager;
            if (rm == null) return;

            // Pick one resource this tick; advance cursor regardless of outcome
            // so a transiently-unresolvable target doesn't stall the rotation.
            var custom = CustomTargets();
            int total = _vanillaTargets.Length + custom.Count;
            int i = _tooltipCursor % total;
            _tooltipCursor = (i + 1) % total;

            var target = i < _vanillaTargets.Length ? _vanillaTargets[i] : custom[i - _vanillaTargets.Length];
            if (Time.unscaledTime - target.LastBuiltUnscaledTime < TooltipRefreshInterval) return;

            var provider = ResolveTooltipProvider(target, __instance);
            if (provider == null) return;

            PopulateProducerTooltip(provider, target.ItemId, rm);
            target.LastBuiltUnscaledTime = Time.unscaledTime;
        }

        private static GenericTooltipDataProvider? ResolveTooltipProvider(TooltipTarget target, UITopBar __instance)
        {
            if (target.CachedProvider != null) return target.CachedProvider;

            GenericTooltipDataProvider? provider = null;
            if (target.VanillaFieldName != null)
            {
                var valueText = ReflectionHelper.GetPrivateField(target.VanillaFieldName, __instance) as TextMeshProUGUI;
                if (valueText != null)
                    provider = valueText.transform.parent.gameObject.GetComponent<GenericTooltipDataProvider>();
            }
            else if (target.CustomEntryGetter != null)
            {
                var entry = target.CustomEntryGetter();
                if (entry != null) provider = entry.GetComponent<GenericTooltipDataProvider>();
            }

            target.CachedProvider = provider;
            return provider;
        }

        /// <summary>
        /// Rewrites a tooltip's row list to show:
        ///   Production    ~N / mo  (12-month rolling avg)
        ///   Producers:
        ///     <BuildingName>    <count>
        ///     ...
        ///
        /// "Active producers" = buildings whose 12-month tally for this item is > 0.
        /// New buildings won't appear until they make their first batch — that's a
        /// reasonable signal: shows what's actually contributing right now.
        /// </summary>
        // Cache the actual key used in monthlyProductionTallies for each itemId,
        // resolved on first non-zero hit. Different production paths use different
        // keys (e.g. ProduceItems uses item.name, special handlers like
        // ReportGatheredFruit hardcode "ItemFruit") — we resolve by probing.
        private static readonly Dictionary<string, string> _resolvedTallyKey = new();
        private static FieldInfo? _talliesField;

        // Hardcoded fallback for known mismatches between item ID and the actual
        // tally key the production code path stores. Discovered via the diagnostic
        // dump (see Diagnostic logs in MelonLoader/Latest.log).
        private static readonly Dictionary<string, string> _itemIdToTallyKey = new()
        {
            { "ItemWoodPlanks", "ItemPlanks" }, // SawPitBuilding stores under ItemPlanks
        };

        internal static void PopulateProducerTooltip(GenericTooltipDataProvider provider,
            string itemId, ResourceManager rm)
        {
            provider.toolTipRowKeyNames.Clear();
            provider.toolTipRowValues.Clear();

            // Use a hardcoded strip word per resource — entry.name from
            // ItemSetupData turned out to NOT match the building displayName
            // prefix in practice (e.g. for ItemFirewood the strip didn't
            // happen, leaving "Firewood Splitter2" smushed). The set is small
            // and stable; prefer determinism over indirection here.
            string? displayName = _resourceStripWord.TryGetValue(itemId, out var w)
                ? w
                : GlobalAssets.itemSetupData?.GetItemEntry(itemId)?.name;

            uint annualTotal = 0;
            var counts = new Dictionary<string, int>();
            foreach (var b in rm.allBuildingsRO)
            {
                if (b == null) continue;
                uint tally = ResolveTally(b, itemId, displayName);
                if (tally == 0) continue;
                annualTotal += tally;
                var name = string.IsNullOrEmpty(b.displayName) ? b.GetType().Name : b.displayName;
                name = StripResourcePrefix(name, displayName);
                counts.TryGetValue(name, out int prev);
                counts[name] = prev + 1;
            }

            uint monthlyAvg = annualTotal / 12u;
            provider.AddKeyValue(Localization.KcLoc.Tr("KeepClarity/topbar/production", "Production (avg)"),
                Localization.KcLoc.Format("KeepClarity/topbar/perMonth", "~{0}/mo", monthlyAvg));

            if (counts.Count == 0)
            {
                provider.AddKeyValue(Localization.KcLoc.Tr("KeepClarity/topbar/noProducers", "No active producers"), "");
                return;
            }

            provider.AddKeyValue("", "");
            provider.AddKeyValue(Localization.KcLoc.Tr("KeepClarity/topbar/producers", "Producers:"), "");
            foreach (var kv in counts.OrderByDescending(p => p.Value).ThenBy(p => p.Key))
                provider.AddKeyValue($"  {kv.Key}", kv.Value.ToString());
        }

        /// <summary>
        /// Find the actual tally for `itemId` on this building. Tries:
        /// 1. cached key (if previously resolved for this itemId),
        /// 2. itemId itself (e.g. "ItemFruit"),
        /// 3. display name (e.g. "Wood Planks"),
        /// 4. dict scan via reflection — match any key that looks plausibly related,
        ///    e.g. itemId stripped of "Item" prefix, or displayName without spaces.
        /// First non-zero result wins and the key is cached.
        /// </summary>
        private static uint ResolveTally(Building b, string itemId, string? displayName)
        {
            // Cached path
            if (_resolvedTallyKey.TryGetValue(itemId, out string cachedKey))
                return b.GetProductionItemTally(cachedKey);

            // Hardcoded mismatch map first (e.g. ItemWoodPlanks → ItemPlanks)
            if (_itemIdToTallyKey.TryGetValue(itemId, out var mappedKey))
            {
                uint mv = b.GetProductionItemTally(mappedKey);
                if (mv > 0) { _resolvedTallyKey[itemId] = mappedKey; return mv; }
            }

            uint v = b.GetProductionItemTally(itemId);
            if (v > 0) { _resolvedTallyKey[itemId] = itemId; return v; }

            if (!string.IsNullOrEmpty(displayName) && displayName != itemId)
            {
                v = b.GetProductionItemTally(displayName);
                if (v > 0) { _resolvedTallyKey[itemId] = displayName; return v; }
            }

            // Reflect into the dict to find a plausible key. Only do this when
            // we still haven't resolved — once cached we skip this branch.
            if (_talliesField == null)
            {
                _talliesField = typeof(Building).GetField("monthlyProductionTallies",
                    BindingFlags.Instance | BindingFlags.NonPublic);
            }
            var dict = _talliesField?.GetValue(b) as System.Collections.IDictionary;
            if (dict == null || dict.Count == 0) return 0;

            string stripped = itemId.StartsWith("Item", StringComparison.Ordinal)
                ? itemId.Substring(4) : itemId;
            string compact = displayName?.Replace(" ", "") ?? string.Empty;

            foreach (string key in dict.Keys)
            {
                if (string.Equals(key, stripped, StringComparison.OrdinalIgnoreCase) ||
                    (compact.Length > 0 && string.Equals(key, compact, StringComparison.OrdinalIgnoreCase)))
                {
                    v = b.GetProductionItemTally(key);
                    if (v > 0) { _resolvedTallyKey[itemId] = key; return v; }
                }
            }
            return 0;
        }

        /// <summary>
        /// Compact a building name for tooltip rows:
        /// 1. Strip the resource's display word as prefix ("Firewood Splitter…" → "Splitter…")
        /// 2. Strip generic suffixes (" Workshop", " Building", " Lodge")
        /// The tooltip uses fixed columns; long names smush into the value column
        /// because the layout doesn't auto-pad. Compact names dodge the issue.
        /// </summary>
        private static string StripResourcePrefix(string buildingName, string? resourceWord)
        {
            if (string.IsNullOrEmpty(buildingName)) return buildingName;
            string s = buildingName;
            if (!string.IsNullOrEmpty(resourceWord) &&
                s.StartsWith(resourceWord + " ", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(resourceWord!.Length + 1).TrimStart();
            }
            foreach (var suffix in _stripSuffixes)
            {
                if (s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(0, s.Length - suffix.Length).TrimEnd();
                    break;
                }
            }
            return s.Length > 0 ? s : buildingName;
        }

        private static readonly string[] _stripSuffixes = { " Workshop", " Building", " Lodge" };

        private static readonly Dictionary<string, string> _resourceStripWord = new()
        {
            { "ItemLogs", "Logs" },
            { "ItemWoodPlanks", "Wood Plank" },
            { "ItemFirewood", "Firewood" },
            { "ItemStone", "Stone" },
            { "ItemClay", "Clay" },
            { "ItemBrick", "Brick" },
            { "ItemIron", "Iron" },
            { "ItemSand", "Sand" },
            { "ItemGlass", "Glass" },
            { "ItemCoal", "Coal" },
        };

    }

    [HarmonyPatch(typeof(UITopBar), "UpdateResourceAlerts")]
    public class PatchUITopBarResourceAlerts
    {
        public static void Postfix(UITopBar __instance)
        {
            var rm = UnitySingleton<GameManager>.Instance?.resourceManager;
            if (rm == null) return;
            foreach (var e in TopBarSlots.Entries)
                UpdateAlertFor(e.Entry, e.ItemId, rm);
        }

        private static void UpdateAlertFor(GameObject? entry, string itemId, ResourceManager rm)
        {
            if (entry == null) return;
            var info = rm.GetItemInfo(itemId);
            if (info == null) return;
            var alert = entry.transform
                .GetChild(0).GetChild(0).GetChild(0)
                .GetComponent<UIResourceAlert>();
            alert?.UpdateAlert(info.unusedCount);
        }
    }
}
