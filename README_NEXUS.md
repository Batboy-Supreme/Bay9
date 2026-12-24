# Bay9 - MW5 Mod Scanner & Native Save Editor

**Author:** Batboy Supreme
**Copyright:** Copyright (c) 2026 Batboy Supreme
**Version:** 1.3.0
**License:** MIT
**Platform:** Windows 10 / 11 (x64, standalone single-file `Bay9.exe`, .NET 11, offline, zero external runtime dependencies)
**Nexus Mods:** https://www.nexusmods.com/mechwarrior5mercenaries/mods/1692
**GitHub:** https://github.com/Batboy-Supreme/Bay9
**Compatibility:** MechWarrior 5: Mercenaries (Steam, Epic Games, GOG, Xbox/Game Pass, and custom installs), Base Game + DLC 1 through DLC 9 (Heroes of the Inner Sphere, Kestrel Lancers, Call to Arms, Rise of Rasalhague, The Dragon's Gambit, Solaris Showdown, Shadow of Kerensky, Chaos Reign, Ashes & Ascension), YAML, YAW / YAW-CE, YAEC, Zatara, ZuluEquipment, PilotOverhaul - Eternal, Mech Delivery, and custom mod load orders.

## Overview

Traditional MechWarrior 5 save editors depend on static vanilla item lists and miss or break modded assets. Bay9 reads installed base game, DLC, and mod `.pak` archives directly using `CUE4Parse` (UE 4.26) to build a live local catalog, then pairs that catalog with an in-place binary GVAS (`.sav`) editor built for YAML and heavily modded load orders.

## Core Capabilities

### 1. Direct .pak Mod Scanner and Smart Delta Scan
- Reads `DisplayName`, mod-author `Description`, `[Auto-Summary]` stat fallbacks, Weapon Tiers (0-6), and internal asset identifiers across Weapons, Ammo, Equipment, Mechs, and stock Cantina Upgrades.
- Filters out non-equippable assets (`WeaponSize: Invalid`, `bMechEquippable: False`).
- Smart Delta Scan fingerprints `.pak` files so subsequent scans process only newly added or modified mods.

### 2. Native In-Place .sav Editor
- C-Bills, Weapons, Equipment, and Ammo: Browse the scanned mod catalog alongside loaded save inventory to add entries, adjust quantities, or remove items.
- 9-Slot Active MechBay Hangar and Cold Storage: Displays Active Bays 1 through 9 as a grid next to Cold Storage (excluding planet market Mechs). Moves existing Mechs between Active Bay and Cold Storage via a 16-byte slot swap with `EMechLoadoutType::ColdStorageLoadout` updates and enclosing UE4 byte-length recalculation so YAML gear, Engine Cores, quirks, and paint remain intact. Also supports deleting Mechs, adding stripped chassis to Cold Storage, and copying `addmech <ID>` commands for YAML `F10` spawning.
- Reputation and Factions: Safe 4-byte in-place editor for Mercenary Company Reputation and Faction Standings with Hero, Neutral, and Sworn Enemy presets and live MW5 tier badges.
- Pilot Roster Skills: Edits numeric Pilot Skill Levels (1-10) and Caps (1-20 for PilotOverhaul - Eternal) in place without modifying PilotOverhaul - Eternal or Zatara trait data.
- Progression-Gated Cantina Upgrades: Reads `bAreCantinasLocked` so global Cantina Upgrade toggles stay locked until Cantinas are unlocked in-game.

### 3. Read-Only DLC 1-9 Timeline, Owned DLC Filter, and Mission Progression Flowchart
- Tracks the exact in-game BattleTech date decoded from `MWTimelineModel` across Base Game and DLC 1 through DLC 9.
- Includes an Owned DLC 1-9 Filter bar with one-click Auto-Detect (scans installed DLC `.pak` files) that filters the Flowchart, Deadline Alerts, and Live In-Game Overlay to only the DLCs you own.
- Provides 365-day early warnings, countdown timers, StarMap travel-buffer alerts, a clickable 10-node progression flowchart (Done, Up Next, Remaining, Locked) with a parallel Side Quests track, a 4-card Tactical Mission Briefing with converted Rep Level (1-15), and a collapsible Raw Save Telemetry drawer. Strictly read-only to prevent soft-locking campaign progression.

### 4. Live In-Game Tactical Navigator Overlay
- Optional click-through, topmost, non-activating Windows HUD pinned to MechWarrior 5 in Borderless Windowed mode (or a second monitor) using shared read-only file access and a `FileSystemWatcher` save monitor.
- 3-mode `F9` cycle: Compact Strip (2-line current system to target, Story X/Y Done, and next timed DLC alert), Tactical Navigator (5-part telemetry card with current Star System, active destination, segmented Story/DLC chain progress bar, top 3 nearby side quests with overflow count, and 2-line Immediately After lookahead), Expanded Briefing (6-row timed DLC timeline), and Hidden.
- `F8` copies the active Tactical Navigator target (falling back to the top timed DLC target). `F10` remains free for YAML. Includes auto-hide on Alt-Tab and desktop preview mode.

### 5. Hardware-Aware UE4.26 Engine.ini Auditor, Tuner, and Passive Commit-Memory Monitor
- Reads CPU physical and logical cores, 64-bit DXGI GPU VRAM, system RAM, and scanned mod count.
- Audits existing `Engine.ini` files for stutter-inducing settings and invalid UE5 CVars, previews generated vs on-disk settings side by side, and writes updates with a one-time `.bay9_backup` and restore control.
- Optional Passive Live RAM and Windows Commit-Charge Monitor (off by default, zero background overhead) displaying System RAM, Commit Charge warning thresholds, and `MechWarrior-Win64-Shipping.exe` Working Set / Private Commit MB.

### 6. Per-Asset Mod Load-Order Conflict Inspector and modlist.json Hygiene
- Reads `modlist.json`, every installed mod's `mod.json`, and every enabled mod's `.pak` `.uasset` file index via `CUE4Parse` without full package deserialization.
- Displays Overridden By and Overriding mod pairs with exact colliding `/Game/.../*.uasset` file paths, flags 100% shadowed mods and critical core blueprint overrides (`TravelPlanner.uasset`, `MechManagementScreen.uasset`, `HUD_CrossHair.uasset`, `BattleGridWidget.uasset`), and checks `ModOptions` vs `YetAnotherMechlab` priority.
- Safe `modlist.json` hygiene controls with automatic `modlist.json.bay9_backup` and Restore: Prune Ghost Entries, Materialize Author Defaults for implicit-zero entries, and per-mod Enable/Priority edits (blocked safely while MW5 is running).

### 7. Safety and UI Controls
- Save (With Backup) and Save (No Backup) controls with a single loadable `<SaveName>_Backup.sav` registered in `Campaign.json` per loaded session, plus a Save Backup Manager supporting Restore, per-file Delete, and Prune (cleans legacy `.bak_*.sav` files).
- Live process and file-lock detection for `MechWarrior-Win64-Shipping.exe` to prevent partial writes.
- Customizable UI: 8 color themes plus custom accent color, 8-color rotating Bay9 icon, native SVG 45-degree chamfered HUD framing, Bahnschrift default font with installed Windows font selector, 8pt-14pt scaling, hover tooltip toggle, weight-class SVG silhouettes, and draggable dividers.

## Installation and Usage

1. Extract `Bay9.exe` to any local folder (no installer required).
2. Launch `Bay9.exe` (runs locally and exits when its window closes).
3. In Step 1 (Platform & Scan), confirm your MW5 install and Mods directory and run Full Scan once. Use Smart Delta Scan after adding or updating mods.
4. In Step 2 (Save Editor), close MW5 (or return to the Main Menu), select a save, click Load Save, apply edits, and save. If Steam reports a Cloud Conflict on next launch, select Local Files.

## Building from Source

Requires Windows 10/11 and the .NET 11 SDK. Run `build.bat` to compile a self-contained single-file `Bay9.exe` (prints the SHA-256 hash on completion). VirusTotal scan links and release SHA-256 checksums are published with each binary release on Nexus Mods.

## Third-Party Libraries

- **CUE4Parse** (Apache License 2.0): UE 4.26 `.pak` and `.uasset` reading.
- **Newtonsoft.Json** (MIT License): JSON serialization.

## Changelog

### v1.3.0
- Added Step 4 Per-Asset Mod Load-Order Conflict Inspector: expanded workspace reading `modlist.json`, `mod.json`, and enabled `.pak` `.uasset` indices via `CUE4Parse` with a 4-tile conflict summary strip, directional LOSES TO / WINS OVER priority cards, categorized Affected Assets pills, inline asset filtering, and Copy Paths.
- Added `modlist.json` Hygiene Check and Safe Editor: detects ghost entries, unregistered mod folders, implicit-zero priority drift, 100% shadowed mods, and `ModOptions` vs `YetAnotherMechlab` ordering, with one-click Prune Ghosts, Materialize Author Defaults, per-mod Enable/Priority editing, and automatic `modlist.json.bay9_backup` + Restore.
- Added Owned DLC 1-9 Filter bar with one-click Auto-Detect Installed DLCs, syncing across the Mission Progression Flowchart, Deadline Alerts, and Live In-Game Tactical Navigator Overlay.
- Upgraded Engine.ini Tuner with an optional Passive Live RAM and Windows Commit-Charge Monitor plus a larger resizable preview window and overlay Expand Preview / Collapse Preview toggle that keeps all other panels stationary.
- Added Pilot Traits and PilotOverhaul Quirks Editor inside the Pilot Roster tab: live-scans installed `.pak` files for `MWPilotTraitDataAsset` traits and PilotOverhaul quirk definitions with normalized descriptions and stat values, Bay9 dark searchable scrollable pickers, one-click Add, Remove, and Clear All controls, selectable 0-14 Positive Quirk Cap, skill editing up to level 20, and atomic GVAS container size updates.
- Added Visual Pilot Portrait Pack Picker inside the Pilot Roster tab: live-discovers all installed `.pak` portrait packs via `/api/portrait/list`, decodes BGRA8/RGBA8/DXT1/DXT3/DXT5/G8 textures respecting `modlist.json` override priority, renders 60x60 pilot card portraits, and safely updates `PortraitAssetId` in place.
- Upgraded `.pak` scanner progress bar with live per-pak filename display, inner asset counters, size-weighted percentage tracking, and animated scanning state.

### v1.2.0
- Rolled v1.1.0 Phase 1 upgrades into v1.2.0: Hardware-Aware UE4.26 `Engine.ini` Auditor and Tuner, DLC Early Warning Timeline Tracker with 365-day lead alerts, Gear Kit Export/Import (`bay9_kit_v1` and `bay9_mechlabs_shopping_list_v1`), Save (With Backup) / Save (No Backup) controls, Save Backup Manager with cleanup and per-file delete, `Campaign.json` friendly save names, exact `PilotRoster` GVAS bounds, accurate Cantina unlock detection, fast Browse `.sav` pre-warm, and `DOTNET_CLI_TELEMETRY_OPTOUT=1` in `build.bat`.
- Added Live In-Game Tactical Navigator Overlay with click-through Borderless Windowed pinning, 3-mode `F9` cycle (Compact Strip, 5-part Tactical Navigator, Expanded Briefing, Hidden), current Star System extraction, segmented Story/DLC mission progress bar, top nearby side quests with overflow readout, 2-line Immediately After lookahead, auto-hide on Alt-Tab, desktop preview mode, and `F9`/`F8` hotkey customization leaving `F10` free for YAML.
- Added interactive DLC 1-9 Mission Progression Flowchart, 4-card Tactical Mission Briefing with converted Rep Level (1-15), native SVG 45-degree chamfered HUD framing, Bahnschrift default font, and floating Settings popover.

### v1.0.2
- Fixed YAML mission-spawn under-map and missing-HUD glitch on Bay9-added Mechs by adding YAML's hidden CenterTorso counterweight/UAV component on new Mechs and repairing existing owned Mechs on save.
- Added Steam Cloud conflict reminder in Save Editor and post-save toast.
- Updated Recent Saves dropdown to read `Campaign.json` for in-game company and save names while filtering out 0 KB contacts and non-campaign metadata files.
- Consolidated save backups to a single loadable `<SaveName>_Backup.sav` per save registered in `Campaign.json` as `<InGameName>_Backup`.
- Added `EMechLoadoutType::ColdStorageLoadout` handling for newly added Mechs and Active Bay <-> Cold Storage moves with enclosing UE4 byte-length recalculation.
- Fixed Windows Explorer Browse dialogs across all platforms by using a centered transparent TopMost owner and single-init visual styles, opening Browse `.sav` in the active save folder.

### v1.0.1
- Excluded recruiting-center pilots under `PilotsForHire` from the Pilot Roster parser.
- Fixed story pilot name resolution so hired story pilots display their real names instead of voice-bank tags.
- Replaced idle keep-alive polling with an `/api/events` SSE stream to prevent background tab timeout errors.
- Added Subtype, Weapon Tier, Weight Class, and Source Mod filters plus multi-field sorting and clickable column headers to the Loaded Savegame panel.
