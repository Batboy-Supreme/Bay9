# Bay9

A savegame editor and mod catalog manager for **MechWarrior 5: Mercenaries**, built in C# and .NET. Bay9 scans your installed .pak mod files and lets you inspect, filter, and edit your .sav files side by side without breaking heavily modded careers.

**Also available on [Nexus Mods (Mod #1692)](https://www.nexusmods.com/mechwarrior5mercenaries/mods/1692).**

## Key Features

*   **Smart Delta Mod Scanning:** Uses CUE4Parse to scan your installed .pak files, including overhaul mods like Yet Another Mechlab, Zatara, and Zulu. Only rescans what changed to keep load times fast.
*   **Side-by-Side Catalog & Save Views:** Browse your full modded item catalog right next to your current save inventory.
*   **YAML-Safe Cold Storage Transfers:** Move mechs cleanly into Cold Storage without corrupting YAML-specific loadouts, with built-in guidance for Active MechBay and console workflows.
*   **Save Cleanup & Editing:** Adjust C-Bills, strip out invalid or orphaned items left behind by uninstalled mods, and filter gear accurately.
*   **DLC & Quest Progress Tracking:** View your current campaign, DLC, and quest states at a glance.
*   **Customizable UI:** Includes point-based font scaling, a classic MW5 tactical green theme, and rotating color themes.

## Getting Started

1.  Download the latest compiled release from the **Releases** section on the right side of this page.
2.  Extract the archive to a folder of your choice.
3.  Run Bay9.exe.
4.  Point Bay9 to your *MechWarrior 5: Mercenaries* installation directory and your savegame folder.

**Important:** Always back up your .sav files before making edits. While Bay9 is designed to handle modded saves safely, keeping a clean backup is the best way to protect a long-running career.

## Antivirus / Windows SmartScreen Note

Because Bay9 is an indie, unsigned .exe written in C#, Windows Defender or SmartScreen may flag it as an unrecognized app on first launch. You can inspect the full source code in this repository or compile it yourself if you prefer.

## Building from Source

*   Requires the **.NET SDK** on Windows.
*   Clone the repository, open the solution in your preferred IDE or terminal, and run dotnet build.
*   Note: I can't upload the zipped.exe to GitHub because the .exe exceeds 25mb.

## License

Copyright 2026 Batboy Supreme.  
This project is licensed under the [MIT License](LICENSE).
