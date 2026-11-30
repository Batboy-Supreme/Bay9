# Bay9 - MW5 Mod Scanner & Native Save Editor

**Author:** Batboy Supreme
**Copyright:** Copyright (c) 2026 Batboy Supreme
**Version:** 1.0.1
**Platform:** Windows 10 / 11 (x64, standalone single-file `Bay9.exe`, 100% offline, zero external dependencies)
**Compatibility:** MechWarrior 5: Mercenaries (Steam, Epic Games, GOG, Xbox/Game Pass, Custom Installs), Base Game + DLC 1 through DLC 9 (Heroes of the Inner Sphere, Kestrel Lancers, Call to Arms, Rise of Rasalhague, The Dragon's Gambit, Solaris Showdown, Shadow of Kerensky, Chaos Reign, Ashes & Ascension), YAML, YAW / YAW-CE, YAEC, Zatara, ZuluEquipment, PilotOverhaul - Eternal, Mech Delivery, and custom mod load orders.

## Why Bay9?

Traditional MW5 save editors rely on static vanilla item lists and break or miss modded assets. **Bay9** (`Bay9.exe`) reads your **actual installed Base Game, DLC, and Mod `.pak` files** directly using `CUE4Parse` (UE 4.26) and pairs that live catalog with a native surgical `.sav` editor designed around **YAML** and heavily modded load orders.

### Key Features

1. **Direct `.pak` Mod Scanner + Smart Delta Scan**

   * Extracts real in-game `DisplayName`, full mod-author `Description`, `[Auto-Summary]` stat fallbacks, Weapon Tiers (`0-6`), and exact internal variable names across Weapons, Ammo, Equipment, Mechs, and stock Cantina Upgrades.

   * Automatically strips unusable/non-equippable assets (`WeaponSize: Invalid`, `bMechEquippable: False`).

   * **Smart Delta Scan** fingerprints your `.pak` files so repeat scans only re-scan newly added or updated mods in seconds.

2. **Native Surgical `.sav` Editor (Mandatory Auto-Backup)**

   * **C-Bills, Weapons, Equipment & Ammo:** Browse your scanned mod catalog side-by-side with your loaded save inventory, add items directly, adjust quantities, or delete items cleanly.

   * **Visual 9-Slot Active MechBay Hangar & Cold Storage:** Displays Active Bays #1 through #9 as a tactical hangar grid alongside your Cold Storage table (automatically filtering out planet market Mechs for sale). Move existing Mechs between Active Bay and Cold Storage with all YAML gear, Engine Cores, Quirks, and Paint intact (safe 16-byte slot swap), delete unwanted Mechs, add painted stripped chassis straight to Cold Storage, or copy 1-click `addmech <ID>` commands for in-game YAML `F10` full-stock spawning.

   * **Reputation & Factions:** Safe 4-byte in-place editor for Mercenary Company Reputation and all Faction Standings (with Hero / Neutral / Sworn Enemy presets and live MW5 tier badges).

   * **Pilot Roster Skills (Mod-Safe):** In-place editor for numeric Pilot Skill Levels (`1-10`) and Caps (`1-20` for `PilotOverhaul - Eternal`), leaving `PilotOverhaul - Eternal` and `Zatara's Pilot Traits` completely untouched.

   * **Progression-Gated Cantina Upgrades:** Reads your save's `bAreCantinasLocked` flag so global stock Cantina Upgrade checkboxes stay safely locked until you finish starter missions and unlock Cantinas in-game.

   * **Interactive Read-Only DLC 1-9 Flowchart & Quest Guide:** Tracks your exact in-game BattleTech date across a clickable 10-node timeline (`Base Game` + `DLC 1` through `DLC 9`), shows live day/month/year countdowns and approaching-deadline alerts (`<= 180 days`), and lets you click any DLC to inspect its Main Questline, High Reward Side Quests, StarMap regions, and recommended Rep levels (strictly read-only to prevent soft-locking saves).

3. **Built-In Safety & Customization**

   * **One-Click Save Backup Manager (`Backups`):** Automatic `<save>.bak_YYYYMMDD_HHMMSS.sav` backups before every write, plus in-app 1-click **Restore** and **Keep Latest 3** cleanup.

   * **Live MW5 File-Lock Protection:** Detects when `MechWarrior-Win64-Shipping.exe` is running or locking your `.sav` file and prevents partial writes.

   * **Customizable MechLab UI:** 8 color themes + custom accent picker, 8-color rotating Bay9 Mech emblem (with SLDF Green static `.exe` icon), full Windows Installed Font picker, true `pt` font scaling (`8pt-14pt`), Hover Tooltips ON/OFF toggle, weight-class Mech SVG silhouettes, and draggable column/split dividers.

## Installation & Quick Start

1. Extract **`Bay9.exe`** to any folder on your PC (no installer required).

2. Double-click **`Bay9.exe`** (it opens in a clean desktop window and shuts down automatically when closed).

3. **Step 1 (Platform & Scan):** Confirm your MW5 install/mods folder and run **Full Scan** once (use **Smart Delta Scan** whenever you add or update mods).

4. **Step 2 (Save Editor):** Close MW5 (or return to the Main Menu), pick your `.sav` file, click **Load Save**, make your edits, and click **Save Changes (Auto-Backup)**.

## Verification & Security

* **VirusTotal Report:** `[Paste your VirusTotal URL here]`

* **SHA-256 Hash (`Bay9.exe`):** `[Paste SHA-256 printed by build.bat here]`

## Third-Party Open-Source Credits

* **CUE4Parse** (Apache License 2.0) for UE 4.26 `.pak` / `.uasset` asset reading.

* **Newtonsoft.Json** (MIT License) for JSON serialization.

## Changelog

### v1.0.1
- Fixed Pilot Roster parsing so recruiting-center pilots under `PilotsForHire` are excluded and only hired pilots appear.
- Fixed story pilot name resolution so hired story pilots display their real names instead of voice-bank labels like `Male_Ally_4`.
- Fixed idle `Failed to fetch` timeout errors when leaving Bay9 open in a background Edge or Chrome tab by switching keep-alive tracking to an `/api/events` SSE stream.
- Added Subtype, Weapon Tier, Weight Class, and Source Mod filter dropdowns (plus quick search clear and reset) to the Loaded Savegame panel for Weapons, Equipment, and Mechs.
- Added ascending/descending and multi-field sorting (In-Game Name, Variable/Chassis ID, Quantity, Subtype, Weapon Tier, Tonnage, Location, Source Mod, and Category) plus clickable column headers to the Loaded Savegame panel.
