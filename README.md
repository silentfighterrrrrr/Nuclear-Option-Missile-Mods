# Manta-09 and Kestrel-07 for Nuclear Option

| Mod | Version | Release downloads |
| --- | --- | --- |
| Manta-09 | 0.1.7 | Manta09.dll |
| Kestrel-07 | 0.1.2 | Kestrel07.dll and kestrel07-visuals.bundle |

## Install

1. Install [BepInEx 5.4.23.6 Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) beside NuclearOption.exe. Start and close the game once.
2. Set HideManagerGameObject to true in the Chainloader section of BepInEx/config/BepInEx.cfg.
3. Put Manta09.dll in BepInEx/plugins/Manta09/. Put both Kestrel files in BepInEx/plugins/Kestrel07/. Remove duplicate older copies before starting the game.
4. In the offline loadout, select the A-19 Brawler and check Inner Fuselage Pylons.

## Build

Run Build.ps1 with PowerShell and pass -GameDirectory followed by the path to your installed Nuclear Option 0.34.6 with BepInEx. The script uses the .NET SDK compiler and the locally installed game and BepInEx assemblies. Outputs go to bin/.

To rebuild the Kestrel visual bundle, open KestrelVisuals with Unity 2022.3.62f2 and select Tools > Kestrel-07 > Build and Verify Visual Bundle. Copy the resulting Builds/kestrel07-visuals.bundle alongside Kestrel07.dll when installing.

## Release notes

Manta-09 0.1.7 despawns the parent with a brief debris effect after the three rounds spawn. Kestrel-07 0.1.2 and Manta-09 0.1.7 include a fix for registration cleanup when both plugins are installed. Both DLLs were compiled against the game assemblies. Live testing of these two versions together remains pending.

This project is an unofficial community modification and is not affiliated with, sponsored by, or endorsed by Shockfront Studios Pty Ltd. Original Nuclear Option assets, vehicle designs, audio, and code are Copyright (c) 2026 Shockfront Studios Pty Ltd. All rights reserved. Nuclear Option and Shockfront Studios are trademarks or registered trademarks of Shockfront Studios Pty Ltd. Original mod content and all other trademarks belong to their respective owners.
