using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;

namespace FFUIOverhaul.Patches
{
    /// <summary>
    /// The extra material entries KC adds to the top bar, after the game's own six.
    /// Each of <see cref="SlotCount"/> slots is a dropdown setting ("None" hides it),
    /// so the player picks how many entries there are and what each one tracks.
    /// Changes apply live: the bar is rebuilt on its next value refresh.
    /// </summary>
    internal static class TopBarSlots
    {
        public const int SlotCount = 8;
        public const string None = "None";

        /// <summary>Dropdown label → item id. Order here is the dropdown order.</summary>
        public static readonly string[][] Options =
        {
            new[] { "Logs", "ItemLogs" }, new[] { "Planks", "ItemWoodPlanks" }, new[] { "Firewood", "ItemFirewood" },
            new[] { "Stone", "ItemStone" }, new[] { "Clay", "ItemClay" }, new[] { "Brick", "ItemBrick" },
            new[] { "Sand", "ItemSand" }, new[] { "Glass", "ItemGlass" }, new[] { "Coal", "ItemCoal" }, new[] { "Iron", "ItemIron" },
            new[] { "Iron Ore", "ItemIronOre" }, new[] { "Gold Ore", "ItemGoldOre" }, new[] { "Gold Ingots", "ItemGoldIngot" },
            new[] { "Tools", "ItemTool" }, new[] { "Heavy Tools", "ItemHeavyTool" },
            new[] { "Willow", "ItemWillow" }, new[] { "Flax", "ItemFlax" }, new[] { "Hide", "ItemHide" }, new[] { "Tallow", "ItemTallow" },
            new[] { "Wax", "ItemWax" }, new[] { "Hay", "ItemHay" }, new[] { "Compost", "ItemCompost" }, new[] { "Manure", "ItemPoop" },
            new[] { "Grain", "ItemGrain" }, new[] { "Flour", "ItemFlour" }, new[] { "Herbs", "ItemHerbs" }, new[] { "Medicine", "ItemMedicine" },
            new[] { "Pottery", "ItemPottery" }, new[] { "Baskets", "ItemBasket" }, new[] { "Barrels", "ItemBarrel" },
            new[] { "Furniture", "ItemFurniture" }, new[] { "Candles", "ItemCandle" }, new[] { "Soap", "ItemSoap" },
            new[] { "Linen Clothes", "ItemLinenClothes" }, new[] { "Hide Coats", "ItemHideCoat" }, new[] { "Shoes", "ItemShoes" },
            new[] { "Paper", "ItemPaper" }, new[] { "Books", "ItemBooks" }, new[] { "Blueprints", "ItemBlueprints" },
            new[] { "Arrows", "ItemArrow" }, new[] { "Simple Weapons", "ItemSimpleWeapon" }, new[] { "Weapons", "ItemWeapon" },
            new[] { "Heavy Weapons", "ItemHeavyWeapon" }, new[] { "Bows", "ItemBow" }, new[] { "Crossbows", "ItemCrossbow" },
            new[] { "Shields", "ItemShield" }, new[] { "Hauberks", "ItemHauberk" }, new[] { "Platemail", "ItemPlatemail" },
            new[] { "Beer", "ItemWheatBeer" }, new[] { "Honey", "ItemHoney" },
        };

        /// <summary>Defaults reproduce the four entries KC always added: Sand, Glass, Coal, Iron.</summary>
        public static readonly string[] Defaults = { "Sand", "Glass", "Coal", "Iron", None, None, None, None };

        public static string[] DropdownOptions =>
            new[] { None }.Concat(Options.Select(o => o[0])).ToArray();

        public static readonly MelonPreferences_Entry<string>[] Prefs = new MelonPreferences_Entry<string>[SlotCount];

        public readonly struct SlotEntry
        {
            public readonly string ItemId;
            public readonly GameObject Entry;
            public SlotEntry(string itemId, GameObject entry) { ItemId = itemId; Entry = entry; }
        }

        public static readonly List<SlotEntry> Entries = new();
        private static string _builtSignature = "";

        /// <summary>The game's own six entries: label, UITopBar value-text field.</summary>
        public static readonly string[][] Vanilla =
        {
            new[] { "Logs", "logsValueText" }, new[] { "Planks", "planksValueText" },
            new[] { "Firewood", "firewoodValueText" }, new[] { "Stone", "stoneValueText" },
            new[] { "Clay", "clayValueText" }, new[] { "Brick", "brickValueText" },
        };
        public static readonly MelonPreferences_Entry<bool>[] VanillaPrefs = new MelonPreferences_Entry<bool>[6];

        private static UITopBar? _bar;
        private static float _nextPoll;

        /// <summary>Called every frame from OnUpdate, so changes apply while the game is paused.</summary>
        public static void Tick()
        {
            if (_bar == null || Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 0.25f;
            if (SyncIfChanged(_bar)) PatchUITopBarUpdateValues.InvalidateCustomTooltipTargets();
        }

        public static void CreatePrefs(MelonPreferences_Category cat)
        {
            for (int i = 0; i < Vanilla.Length; i++)
                VanillaPrefs[i] = cat.CreateEntry($"TopBarShow{Vanilla[i][0]}", true, $"Top Bar: Show {Vanilla[i][0]}",
                    "Show the game's own entry for this material on the top bar.");
            for (int i = 0; i < SlotCount; i++)
                Prefs[i] = cat.CreateEntry($"TopBarSlot{i + 1}", Defaults[i], $"Top Bar Slot {i + 1}",
                    "Material shown in this extra top-bar slot, or None.");
        }

        private static string Signature() =>
            string.Join(",", Prefs.Select(p => p?.Value ?? None)) + "|" +
            string.Join(",", VanillaPrefs.Select(p => p == null || p.Value ? "1" : "0"));

        /// <summary>Rebuilds when the slot settings changed, or when the entries were destroyed
        /// with the old scene (Unity "fake null"). Returns true when it rebuilt.</summary>
        public static bool SyncIfChanged(UITopBar bar)
        {
            bool destroyed = Entries.Any(e => e.Entry == null);
            if (!destroyed && Signature() == _builtSignature) return false;
            Rebuild(bar);
            return true;
        }

        private static bool ItemExists(string id)
        {
            try { return GlobalAssets.itemSetupData?.GetItemEntry(id) != null; }
            catch { return false; }
        }

        public static void Rebuild(UITopBar bar)
        {
            _bar = bar;
            foreach (var e in Entries)
                if (e.Entry != null) { e.Entry.transform.SetParent(null, false); UnityEngine.Object.Destroy(e.Entry); }
            Entries.Clear();
            _builtSignature = Signature();

            var seen = new HashSet<string>();
            foreach (var p in Prefs)
            {
                string label = p?.Value ?? None;
                if (label == None) continue;
                string? id = Options.FirstOrDefault(o => o[0] == label)?[1];
                if (id == null || !seen.Add(id)) continue; // unknown or duplicate: skip
                if (!ItemExists(id))
                {
                    FFUIOverhaulMod.Log.Warning($"[TopBar] {label} ({id}) isn't an item in this game version; slot skipped.");
                    continue;
                }
                var go = PatchUITopBarStart.TryAddItemEntry(bar, id, $"{label} Resource Entry");
                if (go == null) continue;
                go.SetActive(true); // cloned from Brick, which may be hidden
                Entries.Add(new SlotEntry(id, go));
                // Fill the producer tooltip now: the regular refresh doesn't run while paused.
                try
                {
                    var rm = UnitySingleton<GameManager>.Instance?.resourceManager;
                    var prov = go.GetComponent<GenericTooltipDataProvider>();
                    if (rm != null && prov != null) PatchUITopBarUpdateValues.PopulateProducerTooltip(prov, id, rm);
                }
                catch (Exception e) { FFUIOverhaulMod.Log.Warning($"[TopBar] {label} tooltip: {e.Message}"); }
            }

            // Hide or show the game's own entries. Hidden ones stay in place and keep
            // updating; only their visibility changes.
            for (int i = 0; i < Vanilla.Length; i++)
            {
                if (!(HarmonyLib.Traverse.Create(bar).Field(Vanilla[i][1]).GetValue() is TMPro.TMP_Text t)) continue;
                t.transform.parent.gameObject.SetActive(VanillaPrefs[i]?.Value ?? true);
            }
            PatchUITopBarUpdateValues.InvalidateCustomTooltipTargets();
        }
    }
}
