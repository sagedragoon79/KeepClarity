# Keep Clarity — Changelog

## v1.9.1 (2026-12-23) — Custom top bar, overlay position fixes

### Added
- **Choose your top-bar materials.** A new Top Bar section in the settings has
  eight Material Slot dropdowns. Each filled slot adds one entry to the top bar,
  in slot order; None removes it. Pick from 50 materials, including ores,
  tools, crafted goods, weapons and armor. The defaults are Sand, Glass, Coal
  and Iron, so your bar doesn't change unless you change it.
- **Hide the game's own six entries.** Show Logs through Show Brick switches
  hide them. To move one, hide it and pick it in a Material Slot.
- Changes apply right away, even while the game is paused.

### Fixed
- **Overlay positions are kept across restarts.** The pinned, tech queue,
  build queue and company overlays sometimes came back near their default
  corner, especially when scaled up or on wide screens. They now return to
  where you left them, and stay put when you change their scale.
- **A scaled-up overlay can always be dragged.** An overlay taller than the
  screen used to slide under the top bar, hiding its drag handle. It now stays
  just below the top bar, and its bottom runs off screen instead.

## v1.9.0 (2026-12-18) — Farthest Frontier 1.2 support, Halt Construction, per-building work areas

### Farthest Frontier 1.2
- **Works with the 1.2 update.** The same build also runs on 1.1.
- **The tech queue pays each tech's real cost.** In 1.2 each tech costs its own
  number of knowledge points. The queue now pays that cost, and when the next
  ready tech costs more than you have, it waits for it instead of buying cheaper
  techs further down the list.

### Added
- **Halt Construction in Manage Buildings (X).** Pauses every selected build
  site, as the O key does for one site. When all selected sites are halted, the
  button reads Resume Construction.
- **Work Area Size.** Each Forester and Work Camp can have its own work area
  size. Press - or = (rebindable) while you move the work area, or with the
  building selected. The smallest radius is 15 and the largest is the building's
  normal size, including any increase from another mod such as Sovereign Boons'
  Long Reach. Cancelling a move restores the size. Sizes are saved per town and
  stay with a building when it moves. These keys no longer change the game speed
  while they resize a work area.
- **Tab between text fields.** While you type in a text field, Tab moves to the
  next field in the same window and Shift+Tab to the previous one, such as
  between an item's Minimum Quota and Maximum Quota.
- **Fit Loot Window.** After a big raid, the victory window could list so many
  items that it ran off the screen and its OK button couldn't be clicked, which
  locked the game. Identical items now share one icon with the total count, and
  the window shrinks to fit the screen if it's still too tall. This also covers
  the recovered loot and salvage windows.

### Changed
- **Translations.** About 130 more of Keep Clarity's texts are translated into
  all 14 languages, including the Blueprints panel, and building, item and tech
  names now use the game's own translated names.

### Fixed
- The knowledge point tooltip and the version shown in the settings panel.

## v1.8.0 (2026-10-24) — Auto-upgrade by category, Staff by Mastery, finer custom settings

### Added
- **Auto-upgrade by category.** An arrow next to the top bar's auto-upgrade lock
  opens the game's eight build-menu categories; tick the ones that upgrade on their
  own. Housing is on by default, as in the game.
- **Auto-upgrade per building.** A lock button in each building's window, and in
  the Town Center's, sets that building to follow its category, always upgrade, or
  never upgrade. The Town Center only auto-upgrades when set there. The setting is
  saved per town and stays with a building through upgrades and moves.
- **Upgrades at once.** Auto-upgrades wait while 1 to 20 buildings (default 10)
  are already upgrading, from gathering materials to finishing. Upgrades you start
  yourself count but are never blocked. This also applies to houses, which the game
  never limited. The top-bar lock still pauses everything, a building only starts
  once its materials are in stock, and it waits while its window is open.
- **Upgrade badges hide with F2.** Turning building widgets off now hides upgrade
  badges too. Warnings such as fires stay visible.
- **Staff by Mastery** (needs Essential Provisions with Workplace Mastery on). When
  the game fills a worker slot with a laborer, it takes the free laborer with the
  most mastery in that job, if it's their best job. When a worker count goes down,
  the least experienced worker leaves, including at hunter cabins, fishing and
  forager shacks, healer's houses and guard towers. A moved or upgraded building
  re-hires its own workers first.
- **Manage Buildings (X): Fruit Trees.** A new type that selects planted fruit
  trees and fruit trees waiting to be planted, the way Walls selects walls and
  their build sites. Salvage removes planted trees at once and drops the logs they
  hold, as it does walls and fences; fruit on the tree drops too, and an arborist
  with auto-replant replants the spot. While Fruit Trees is picked, trees already
  marked for culling are outlined.
- **Manage Buildings: Cancel Build Site.** Cancels every selected build site at
  once, after a confirmation, and leaves finished buildings and road build sites
  alone. The game's Salvage only turns on when a finished building is selected.
- **Finer custom settings sliders.** On the New Settlement screen, the resource
  and wildlife sliders get 0.5×, 0.75× and 2× between vanilla's None, 0.25×, 1× and
  3×, and the knowledge-point slider gets 0.25×, 0.5×, 0.75×, 1×, 2× and 3×
  (vanilla's Slow and Fast are 0.7× and 1.3×). Every slider shows its multiplier,
  here and in the in-game difficulty window. Save-safe: a town that uses a new stop
  plays that setting at 1× without Keep Clarity.
- **Change custom settings mid-game.** In a custom game, the tick boxes in the top
  bar's difficulty window are clickable, with the setup screen's gold ticks. Disease,
  Hunger, Crop Disease, Desirability, Spirituality, Raider Attacks and Free Buildings
  change right away; Animal Attacks fully changes after a save and reload. Each
  box's tooltip says when its change applies, and changes are saved with the town.
- All new settings are translated into the 14 other languages.

### Changed
- **Remember Custom Settings** now saves each slider's multiplier instead of its
  position, so it survives the new slider stops. Settings it saved before restore
  correctly.

### Fixed
- **The auto tech queue is kept per town.** It was tied to the save file's name,
  so a town's autosaves and manual saves could each see a different queue. Queues
  saved by earlier versions move over on the first load.
- Crop-field hotkeys and several other features no longer search the whole scene
  on each use.

## v1.7.0 (2026-09-30) — Worker Picker, population cap, tech queue and Pause on Load fixes

### Added
- **Worker Picker.** Right-click any worker slot in a building's window to open
  the game's villager picker, whether or not laborers are free. Fill an empty slot,
  or replace the worker in a filled one (they become a laborer). The list also
  includes villagers already doing that job at other buildings. Left-click is
  unchanged. Crop fields and barracks are not covered.
- **Mastery in the picker** (needs Essential Provisions with Workplace Mastery on).
  A Mastery column shows each villager's top 3 jobs with the building's own job
  highlighted. The picker opens sorted best-first for that job and pre-selects the
  top villager; click the column header to reverse. When replacing, the title
  shows the current worker's mastery.
- **Mastery on worker slots.** Each filled worker slot in a building's window
  shows that worker's mastery in their job.
- Settings under **Workers**: Worker Picker, Picker Mastery Column, Worker Slot
  Mastery. All on by default, all live, translated into all 14 other languages.

### Fixed
- **Custom Population Cap didn't hold.** Opening the pause menu reset any value
  that wasn't one of the game's slider stops (to 500), and the game's own cap has
  gaps: the tech-tree immigration bonus is applied after the cap check, and
  immigrant groups never check it. The custom cap is now kept, applies live, and
  is a hard cap on births, seasonal arrivals and immigrant groups. The game's
  slider locks and shows the custom value while one is set.
- **Auto tech queue bought techs without applying them.** A tech bought by the
  queue with the tech tree closed had no effect, and its buildings stayed locked
  in the build menu, until a save reload or a manual Confirm in the tech tree. The
  queue now confirms each purchase itself. Background spending waits while the
  tech tree is open and runs when it closes.
- **Pause on Load could lock the game.** It could pause during the last steps of a
  load, or during a new settlement's intro, where the game's timers stop and the
  pause key is blocked — leaving a frozen map or a permanent black screen. It now
  waits until the game is visible and playable: after the fade-in on a load, and
  after the whole intro on a new settlement.
- **Relocate (R) on a forageable** no longer fails with a log error when the game
  isn't offering Relocate for it.

*For v1.3.0 through v1.6.0, see the
[GitHub releases](https://github.com/sagedragoon79/KeepClarity/releases).*

## v1.2.9 (2026-06-19) — Build Priority, Build Queue, crop hotkeys, villager work info

### Added
- **Build Priority** (off by default). Repurposes each build site's "builders
  assigned" up/down arrows as a **1–9 priority**. Builders serve higher-priority
  sites first, and every site can take its full engine builder count ("swarm" —
  the per-site cap is removed). **Priority Strength** slider controls how hard
  priority overrides distance. Patches the construction work-search score and the
  builder cap; toggle-safe (a leftover priority value never over-assigns builders
  when the feature is off).
- **Build Queue overlay** (off by default). Movable panel listing the top 10 build
  sites by priority, with active-builder counts. Collapsible tab + Up/Down grow
  direction, scale/opacity, header-drag, body click-through. Registry-backed (no
  scene scans, no per-refresh stutter or GC).
- **Crop Field hotkeys**: Copy (C), Paste (V), Expand (E), Clear Selected Crop (X),
  Salvage (T) — fire the native buttons; custom EP Planting Almanac buttons are
  left alone. Rebindable under Hotkeys — Crop Field.
- **Villager work info**: the selected-villager info window now shows Essential
  Provisions work bonuses (education from Learned Hands + Workplace Mastery) inline
  on the Education line, when EP is installed. Soft-dep via reflection.
- **Tech-tree dumper** (Ctrl+Shift+F8, dev tool): dumps every tech node's effects,
  values, ranks, and prerequisites to log + file.

### Changed
- **Overlays are click-through.** Pinned Resources, Tech Queue, Company Roster, and
  Build Queue panels no longer block clicks on the world behind their bodies — only
  the header (drag handle) and interactive controls capture clicks, so you can
  place/relocate across the whole screen. Drag is header-only.
- **Settings panel live nesting.** Toggling a master pref now shows/hides its
  conditional (VisibleWhen) sub-prefs immediately, instead of only on reopen.

## v1.2.8 (2026-06-09) — Building Variety, more hotkeys, pet-DLC build menu

### Added
- **Building Color Variety** (off by default). Each structure gets a subtle,
  deterministic weathered tint (seeded by map position — stable across reloads,
  nothing saved) so identical building types don't look clone-stamped. Applied
  per-instance via MaterialPropertyBlock on solid meshes (no assets, no shared
  material touched). Warm-only hue band (terracotta→straw, no green/red outliers).
  - **Variety Intensity** slider (0–1, default 0.6): 0 = identical, 1 = deliberately
    too much so you can see the extreme and dial back. Applies live.
  - **Scope:** all structures EXCEPT Town Center, Temple, Academy, Trading Post,
    Guild Hall, the three Monuments, walls, gates, and decorations/fences. Roads
    are unaffected. Perf: uses the game's building list (not FindObjectsOfType),
    caches renderers, budgets new-building work, and recolors-only on slider change.
- **Move Work Area hotkey** (`Q`): with a building selected, start moving its work
  area (hunters, foresters, herbalists, etc.) — fires the native retarget button.
- **Tree / stone / ruins hotkeys**: Harvest / Delete / Prioritize now also work on
  trees, stone deposits, and excavated stone ruins (previously forageables only).
  No Relocate (those can't be relocated).
- **Fruit-tree hotkeys**: `C` = Cull For Wood, `P` = Prioritize (FruitTreeResource
  subclasses TreeResource, so it gets its own detection).
- **Building inspector** (Ctrl+Shift+F9, dev tool): dumps a selected building's
  renderers, shaders, colour properties, and material sharing to log + file.

### Fixed
- **Pet-DLC buildings** (Dog/Cat Kennel) now get the build-menu count + ◀▶ cycle
  arrows like every other building. They were missed because DLC/mod buildings are
  added after the window's Awake (via FFModAddBuilding); the count widget now also
  attaches when the build window opens (idempotent).

## v1.2.7 (2026-06-05) — Crisp Mode

### Added
- **Crisp Mode** (off by default). A native, single-pass post-process that gives
  the world a sharper, more vivid look — a lightweight, built-in alternative to
  running a ReShade CAS preset. No external injector, no 8 GB texture pack.
  - **CAS sharpen + vibrance** in one fullscreen shader (AMD FidelityFX Contrast
    Adaptive Sharpening for low-halo edge definition, plus a saturation boost
    weighted toward less-saturated pixels for the color "pop").
  - **World camera only** — applied to `CameraManager.mainCamera`, so the HUD /
    UI (which renders on the separate widget camera) is never touched. No crunchy
    UI text, unlike a full-frame ReShade pass.
  - Two live sliders under a new **Crisp Mode** panel category: **Sharpness**
    (0–1, default 0.75) and **Vibrance** (0–1, default 0.6). Both read every
    frame in `OnRenderImage`, so changes apply instantly — no reload.
  - Zero render cost when off (the image-effect component is disabled, so Unity
    skips it entirely). Guards against the world camera's offscreen render passes
    (minimap / screenshot capture).
- **Shader delivery:** the effect ships as a Unity AssetBundle (built in
  2022.3.62f3 to match the game) **embedded in the DLL** — KC stays a single-file
  mod, no loose bundle to manage. Loaded once via `AssetBundle.LoadFromMemory`.
- Source shader + bundle-build project kept in `_handoffs/crisp-mode/` for
  regeneration.

## v1.2.6 (2026-05-29) — Bridges Anywhere

### Added
- **Bridges Anywhere** (off by default). Lifts vanilla's restrictive bridge
  placement rules so you can span dry ravines and high-bank rivers without
  terraforming:
  - The "start cell must be adjacent to water" requirement is dropped.
  - The "snap end cell to the first non-water cell from start" pass is skipped,
    so the bridge end stays at your cursor.
  - The full-validity pass no longer requires inner/end cells to be water or
    water-adjacent.
  - The mid-section parent (arches, pillars, mid-pathway) is held at bank
    height instead of `seaLevel + bridgeHeightAboveWater`, so high-bank /
    ravine spans don't sag down to water level. The whole deck sits at
    `max(seaLevel + bridgeHeightAboveWater, max(startCell.y, endCell.y))` —
    normal river bridges are unaffected (sea-level term wins).
  - When the two banks differ in height, the deck stays flat at the higher
    bank's Y and the lower end naturally appears as a pier extending over the
    lower ground.
- **Patches:** four Harmony patches on `PlaceableBridge.PeformBridgeStartCellValidityChecks`
  (typo intentional — game's spelling), `PlaceableBridge.TryToSnapToValidPosition`,
  `PlacementValidityHelper.UpdateBridgeValidity`, and
  `BridgeContainer.AssignStartAndEndCells`.
- Toggle is live — placement re-reads the pref on every attempt. New "Bridges
  Anywhere (no water / any height)" entry under **Game and Map Settings**.

### Known limitations
- Uneven start/end heights produce a flat deck at the higher bank's height —
  the deck doesn't slope between them.
- Pillars don't extend down to the ground under raised spans. Would require a
  prefab/mesh change, not just a code patch.

---

## v1.2.5 (2026-05-28) — Tech queue reliability, reload indicator, TW handoff

### Fixed
- **Tech-tree queue markers vanishing after a load.** For a beat after loading a save, the active save name is blank, which made the per-save queue load as empty and flicker the markers/auto-spend off until it resolved. The queue now waits for a real save name before (re)loading, the tech tree ensures the queue is loaded before numbering markers, and markers/overlay refresh the instant the queue resolves.
- **Mod-manager "!" indicators were static.** The amber (restart) and cyan (reload) per-setting markers showed whenever the flag was set, so they never cleared. They're now a live "changed vs. baseline" signal: amber shows only when a value differs from its process-start value (clears after a restart); cyan only when it differs from the value at the last save load (clears after a reload).

### Added
- **Tended Wilds rank-cap handoff.** KC's auto-research queue now respects sibling-mod rank reductions via a reflective soft-dep (`TendedWilds.TechRankCaps`), so it won't over-research a tech past the cap a mod like Tended Wilds applies.

## v1.2.4 (2026-05-22) — Pinnable Dogs & Cats

- **Dogs and Cats are pinnable again** (Cats & Dogs DLC). DogKennel/CatKennel are herd buildings like barns, so pet counts are summed from `dogKennelsRO`/`catKennelsRO` herds the same way as other livestock. (v1.2.3 removed them after the storage-based count read 0; the kennel-herd source gives the real population.)

## v1.2.3 (2026-05-22) — Overlay polish + fixes

### Fixed
- **Overlay z-order / collision** — pinned, tech queue, and company overlays now sit just above the top bar and minimap but below building/villager windows, so they no longer cover those panels. They also collide with the top bar (can't be dragged underneath it), matching FF's native panels.
- **Collapsed pane no longer blocks the map** — reverted to header-only dragging; the panel body is no longer a giant invisible click-blocker, so the area is clickable when collapsed.
- **Collapsed tab flips with grow direction** — when an overlay grows up, its collapsed tab now sits on the header's edge instead of hanging into the minimap.
- **Livestock counts now show** — Cattle/Goats/Chickens/Horses are summed from their actual herds (barns/stables/coops). The previous reading only counted animals in storage (always 0 for placed herds). Dogs/Cats removed from the pin list — FF tracks pets outside the resource system, so they had no countable value.

### Changed
- **Predator alert tint is set once** when the alert appears (removed the per-frame re-evaluation that caused lag spikes). Severity still reflects the threat at the moment it's raised.

## v1.2.2 (2026-05-22) — Overlay controls, grow direction, predator alerts

### Overlays
- **Per-overlay scale sliders** — independent size multipliers for Pinned Resources, Tech Queue, and Company overlays (was one combined slider; existing value is migrated).
- **Per-overlay opacity sliders** — same split for chrome opacity.
- **Grow direction (Up/Down)** — each overlay can grow its list upward from a bottom-anchored header instead of downward (e.g. put the header just above the minimap and grow up). The pinned resource-selection panel flips to match.
- **Higher z-order** — overlays now render above the HUD (top bar / minimap) so their drag handles can't get lost behind them.
- **Whole-header drag** for the company overlay (was banner-only).
- **Per-company position memory + cascade** — each company panel remembers where you put it, and newly opened panels cascade instead of stacking.
- Pinned list sizes to its content (capped to the screen) and grows back to full length; Dogs + Cats added to the Livestock pin list.
- Company roster: cleaner per-class icons (FF's banner weapon icons), crisp native font, opaque header.

### New: FF sprite exporter (Ctrl+Shift+F10)
- Dumps every loaded UI sprite to PNG plus a self-contained searchable HTML gallery, for offline reference when matching FF's UI styling.

### New: Predator alert severity tint
- Tints the "Predators are attacking!" bar by live threat severity — amber for a fox/boar that's merely sighted or fleeing (chased away), red for wolves/bears or an actively engaging fox/boar — and updates live as the threat escalates or backs off. (Pairs with Warden of the Wilds' per-animal icons.)

### Fixed
- Mod-manager UI dump (Shift+F10) no longer aborts on input fields whose caret material isn't initialized.

## v1.2.1 (2026-05-20) — Pinned resources + mod-manager caret fixes

### Fixed
- **Pinned resources showing `0` for items you owned.** Several catalog entries used item IDs that didn't match FF's internal `Item.name` (e.g. `ItemMushrooms`→`ItemMushroom`, `ItemWoodPlanks`→`ItemPlanks`, `ItemCattle`→`ItemCow`), so the lookup returned null and rendered a bare `0`. Two of the default pins (Heavy Tools, Clothing) were broken out of the box. All IDs corrected, and a one-time migration auto-remaps existing saved pins.
- **Mod-manager text fields had invisible caret + selection highlight.** Three stacked bugs: (1) slider numeric readouts added `TMP_InputField` to an already-active object, killing TMP's caret subsystem so no caret was ever created; (2) the scroll viewport's `RectMask2D` left lazily-created carets stuck culled; (3) `customCaretColor` was off so the caret color was ignored. The caret and selection highlight now render reliably on every field, including the first field on first open and after switching mods.

### Changed
- **Per-tier military/equipment pins.** FF tracks weapons/armor/clothing per tier, not as aggregates, so the catalog now lists real items: Simple/Standard/Heavy Weapons, Shields/Hauberks/Platemail, Clothing (Linen Clothes), Hide Coats, Tools, plus Pottery, Books, and Horses. Removed the non-existent Linen/Leather entries.
- Pinned-resource scroll pane is 30% taller.

## v1.2.0 (2026-05-17) — Company Overlay polish

Follow-up release focused on the Company Roster Overlay introduced in v1.1.1.

### Fixed
- **HP bars now visualize health %.** Previously the whole bar shifted color uniformly (no width feedback) — `Image.Type.Filled` was being used without a sprite, which silently ignored `fillAmount`. Bars now shrink in width as HP drops, exposing the dark row background behind them.
- **Right-click move orders work from row-click selection.** Clicking a soldier row used to route through `SelectGameObject`, whose input state didn't accept move/attack orders — the soldier looked selected but right-clicks just deselected. Now routes through `SelectVillager`, the same state the game uses when you click a soldier in the world.

### Changed
- **Full-row HP bar.** The thin bottom strip is gone — the HP bar now fills the entire row height, with name + status text overlaid.
- **HP color gradient.** Green at full → yellow at 50% → red at low, matching the width feedback.
- **Status text per row.** Each row shows the soldier's current activity (Attacking / Retreating / Moving To Destination / Waiting for Command etc.) on the right side, same source FF's barracks UI uses.
- White text with dark outline for clean reads on any HP color.

## v1.1.1 (2026-05-15) — Mod Manager + UI polish

The first full feature release since v1.0.0 (v1.1.0 was a version-bump-only tag).

### New: In-game Mod Settings Panel (F10)
- **Polished UGUI panel** matching FF's native styling — header / mod list / detail / footer with FF sprites, fonts, accent colors. Zoom-in/out animation from the top-right corner over ~1s.
- **Auto-discovery** — finds every MelonLoader mod's preferences automatically. Mods that don't ship an integration still show up with usable controls.
- **KC SettingsAPI** — soft-dep integration pattern. Sister mods (Warden of the Wilds, Manifest Delivery, Tended Wilds, Forageable Transplantation, Rivers Restored, Sovereign Boons, Essential Provisions) register rich metadata (labels, tooltips, min/max ranges, category groupings, visibility predicates) when KC is installed; everything still works standalone when it isn't.
- **Mod list**: alphabetical with display-order overrides, FF-style row sprites, accent stripes, search bar, "Only Changed" filter.
- **Detail panel**: sections, indented sub-settings, scroll position preserved on refresh, per-entry reset arrow that reverts to the value held at panel-open time (not the hard-coded default).
- **Controls**: toggles, sliders with editable numeric inputs (clamped to range), TMP dropdowns for enums, keybind capture buttons, text inputs styled to match FF's Trading Post fields.
- **Tooltips** on hover, on-top z-order (no panel-occlusion).
- **Save & Close vs Close**: Save & Close stays green after save; subsequent edits flip it back to white. Close on a dirty panel prompts "Unsaved changes — close anyway?".
- **Restart-required banner**: amber footer banner appears when a flagged setting changes; reads "Changes have been made that require a restart of Farthest Frontier to take effect."
- **Reload** button re-runs discovery without restarting (useful when iterating on a sibling mod).
- **Legacy IMGUI fallback**: hold Ctrl+F10 (or flip `UseLegacyImguiPanel`) for the original prototype if the UGUI panel misbehaves.
- **Shift+F10** dumps the active UI hierarchy to log — diagnostic tool used for sprite/style discovery.

### New: Company Roster Overlay
- **Shift+Left-Click a company banner** at the bottom of the screen to open a draggable roster panel with one row per soldier.
- HP bar per soldier; single-click selects, double-click centers the camera on them.
- Position persists between sessions.

### New game / map QoL
- **Keep Map Type on Reroll** — dice button rerolls the seed within your selected biome instead of forcing Random.
- **Remember Custom Settings** — Custom Settings panel selections are snapshotted on Confirm and restored on next open.
- **Skip Start-of-Game Cinematic** — go straight to map load; no video, no narration.
- **Sync Map Type with Rivers Restored Preset** — bidirectional sync between FF's terrain selector and RR's RiverPreset.
- **Custom Population Cap** — override the slider stops (200/500/1000/2000) with any value, including in-between (e.g. 250, 750).
- **Ignore Upgrade Population Requirement** — bypass population gates on Town Center tier ups so low-pop saves can still progress.

### Overlay improvements
- Pinned and Tech Queue overlays are now **movable and scalable** — drag the header to reposition; positions persist across sessions and resolutions.
- **Overlay Opacity** and **Overlay UI Scale** sliders (apply live, independent of FF's UI Scale).
- Single **Toggle Overlays** hotkey (default F5) shows/hides both overlays together.
- Right-click on a panel header resets its position.
- FF-native reskin: headers, fonts, accents match the rest of the game.

### Tech tree
- **Per-save tech queue persistence** — each save carries its own queue; loading a save swaps in the right one.
- **Auto-spend banked KP retroactively** — if you accumulate knowledge points before queueing, they spend immediately when a tech is queued.

### Hotkey / input changes
- **Salvage Building (T)** replaces the old Demolish on Delete. Delete still works as a hardcoded fallback that can't be rebound. One-shot migration resets existing installs to T.
- **Delete Build Site (T)** matches the same convention — Delete remains a fixed fallback.
- **Forageable hotkeys**: Harvest (H), Delete (Del), Prioritize (P), Relocate (R — shares the building Relocate key).
- **Pause + F2–F5 allowlist** while a modal/info window is open, so menu/help shortcuts still work.

### Top bar
- **Dismissible resource alerts** — click a "!" warning to silence it until the next month change.
- Staggered + throttled producer-tooltip rebuilds (less stutter when hovering across the top bar).

### Fixes & polish
- Overlays hide correctly on the main menu (gameplay scene is "Frontier", not "Map").
- Cursor no longer disappears after Skip Start-of-Game Cinematic.
- External Custom Settings button syncs on restore.
- Missing-sprite re-probe + chevron retry assignment (handles FF asset-init race conditions).
- Removed obsolete diagnostic logs; pause-on-load delay is now configurable (default 2.5s).

---

## v1.0.0 (2026-04-30) — initial release

### Hotkeys
- Building info window: U / R / E / Del / ← / →
- Build/deconstruction site: Del cancel, P prioritize, O construction-enabled, -/= builder count
- Modal Y/N/Enter/Esc
- Q to queue hovered tech node for auto-research
- Vanilla-shortcut suppression while building/site/modal is open, with Pause + F2–F5 allowlist

### Pinned Resource Overlay
- Pinnable list of any resources, color-coded by category, red on critical
- Settlement-wide max quota display: `X/N` or `X/∞`
- Collapsible to a tab; "All" / "None" bulk select in config
- Selections persist across sessions

### Auto-Research Tech Queue
- Right-click-style Q hotkey adds techs to a queue
- Auto-spend on knowledge-point gain
- Auto-walks prereqs to research the chain back to a `PrereqsMet` ancestor
- Numbered pin on each queued node + active-prereq pin on the node currently being researched
- Main-screen queue panel (collapsible)

### Top-Bar Additions
- Sand / Glass / Coal / Iron resource entries with low-resource alerts
- Laborer / Builder count next to villagers (red when below recommended)
- "PLAN" button linking to the Farthest Frontier Planner web tool
- Producer-breakdown tooltips with monthly production rate

### Build Menu
- Per-tile placed-count badge with `◀` / `▶` cycle arrows that lerp the camera to the next/previous instance
- Auto vertical spacing on tier grids

### Other
- Pause-on-load (configurable, 2.5s post-load delay so the world finishes rendering)
- Trader departure warning
- Manufacturing-time on production tooltips
- Villager and top-bar tooltip enhancements
