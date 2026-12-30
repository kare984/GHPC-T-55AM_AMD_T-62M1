# T-55AM / T-55AMD / T-62M1 · Gunner, HEAT, PC!

[简体中文](README.zh-CN.md) · [Download the full package v0.1.9](https://github.com/kare984/GHPC-T-55AM_AMD_T-62M1/releases/download/v0.1.9/T-55AM-AMD-T-62M1-0.1.9-full.zip) · [Release notes](CHANGELOG.md) · [Report an issue](https://github.com/kare984/GHPC-T-55AM_AMD_T-62M1/issues)

**v0.1.9**

- Each tank now has its own seasonal net, barrel wrap and worn winter finish. The T-55AMD leaves the Drozd equipment exposed. The T-62M1 net is cut around the turret optics and lashed to the straps on the rear roll.
- Repositioned ties and keepers clear of the optics and equipment. Hems and fabric tabs sway with movement, steering and braking. The straps around the barrel stay tight.

Choose each of the three vehicles separately or see them side by side in the showcase. The T-55AM and T-55AMD have independent loadouts, both with 3D3 smoke by default. The T-55AMD carries eight Drozd countermeasures. The T-62M1 uses its own 115 mm ammunition.

[![Range lineup, open the 4K screenshot](docs/images/lineup.jpg)](docs/images/lineup-4k.jpg)

*Select the image for the original 3840 × 2160 screenshot. Tested on Windows x64 with GHPC `0.1.0-alpha+20261222` and MelonLoader `0.7.1`.*

## Install and play

Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) and use the `-full.zip` download above for both first installs and upgrades.

1. Close the game. Merge the Mods folder from the full archive into the Bin folder that contains GHPC.exe.
2. Check that Mods/TrioPack.dll sits alongside Mods/TrioPack/ and its T55AM, T55AMD and T62M1 subfolders.
3. Visit the vehicle showcase (TR01_showcase) for one of each vehicle alongside the originals. The three variants are also separate entries in mission customization.

Only the base game and MelonLoader are required. The T-72 mods, GHPC Mod Bridge and XrayInterior are optional. To uninstall, close the game and remove just the TrioPack DLL and folder. You can leave the preferences in place.

| T-55AM | T-55AMD | T-62M1 |
| :---: | :---: | :---: |
| [![T-55AM](docs/images/t55am.jpg)](docs/images/t55am.jpg) | [![T-55AMD](docs/images/t55amd.jpg)](docs/images/t55amd.jpg) | [![T-62M1](docs/images/t62m1.jpg)](docs/images/t62m1.jpg) |

## Settings

The mod writes the `[T55AM_AMD_T62M1]` section of `UserData/MelonPreferences.cfg` on startup. Edit the file with GHPC closed and restart the game. In-mission selection and restock commands are unchanged. Personal settings are excluded from the archive.

| Unit ID | Replaces | Default | Main gun load including chamber |
| --- | --- | --- | --- |
| T55AM | T55A | 100% | 22 × 3BM25, 12 × 3BK17M, 4 × 3D3, 4 × 9M117 |
| T55AMD | T55A | 100% | Same initial load, separately configurable |
| T62M1 | T62 | 100% | 20 × 3BM28, 8 × 3BK15M, 10 × 3OF27, 4 × 9M117 |

Use the unit ID above as the prefix for each profile.

- `"T55AM Ammo Mode" = "preset"` uses the four-type mix. Change `"T55AM Preset AP" = "3BM25"` to `"3BM8"` or `"BR-412D"` to swap its AP type. T55AMD has separate keys. T62M1 accepts `"3BM28"` or `"3BM21"`.
- `"T55AM Ammo Mode" = "custom"` uses per-type entries such as `"T55AM 3D3" = 4`. The mod retains these counts when switching back to preset.
- On upgrade from 0.1.0 each complete, unchanged default row switches to the new preset. Vehicles with edited quantities use custom mode. Replacement chances and AMD APS options are retained.

Each vehicle accepts 1–42 rounds. Set a type to zero to omit it. A negative count or an invalid total falls back to that vehicle's preset. Wet racks hold 18 rounds on each T-55 and 16 on the T-62M1. Each type starts with at least two rounds in the ready rack when available. A single round also goes in the ready rack. Remaining slots are filled proportionally. Native loading and restocking then take over. A full load normally shows one in the chamber and 41 in the racks.

A zero replacement rate leaves direct selection enabled. The two T-55 rolls are independent. A slot that fails both rolls keeps the stock vehicle. When both succeed the group favors a missing variant. With both rates at 100%, two or more T55A slots in one platoon request guarantee both models. Extra slots are randomized. Single spawns roll individually. T62M1 only replaces T62. Mods which change the source key earlier in the mission setup can take precedence. Check ATAC's campaign replacements if no T55A slots remain.

## Paint and seasonal netting

![Seasonal finishes on the T-55AM, T-55AMD and T-62M1](docs/images/seasonal-trio.jpg)

![Clearance in front of the T-62M1 sight](docs/images/t62-sight.jpg)

After the first launch, close GHPC before editing `UserData/MelonPreferences.cfg`. In `[T55AM_AMD_T62M1]`, prefix the setting with `T55AM `, `T55AMD ` or `T62M1 `, including the space. For example, `"T62M1 Appearance Season" = "Winter"` changes only the T-62M1.

| Setting | Default | Effect |
| --- | --- | --- |
| `Appearance Season` | `"Auto"` | Follow the scene or use `"Summer"` for spring and summer, `"Autumn"` for dry leaves or `"Winter"` for snow. |
| `Summer Camouflage Net`, `Autumn Camouflage Net`, `Winter Camouflage Net` | `true` each | Set the corresponding season to `false` to stow the net. |
| `Barrel Net` | `true` | Include the main gun wrap when the net is fitted. |
| `Winter Paint` | `true` | Use worn white camouflage in winter. The net has a separate switch. |

The nets are cosmetic. They add no hit surfaces or armor. Install the full package to include the new paint files.

## Hit surfaces and Drozd

- The IR searchlights on the T-55AM, T-55AMD and T-62M1 now have individual hit surfaces that follow the moving lamp and pass damage on to the correct spotlight.
- Realigned the hull, turret, mantlet, barrel, skirts and tracks to each vehicle’s model. Track hit surfaces move with the suspension. Composite ratings are unchanged.
- Drozd expends one round per incoming projectile, even if several T-55AMDs detect it. A miss, repeat detection by another T-55AMD or fragments from the same shot cannot trigger a second launch. Separate projectiles are still handled independently, even in one frame. Existing `AMD APS` settings still apply.
- Press **Reticle Illumination** (default `I`) in the active sight to switch between dark and illuminated red markings. Illumination starts on at night and off by day. Each sight remembers its own setting and uses your GHPC key binding.

## Controls and optics

The mantlet cover stays attached at the turret edge and follows the cradle at the collar. The fabric and laces deform between these attachments while the barrel recoils independently.

- Use the game's weapon cycle (F by default). The main gun, coax and DShKM follow the same cycle. Shift enters the selected sight. There is no additional emergency camera on C.
- For the DShKM, hold the game's Smooth Aim action in the external commander's view and move the aim point, or use the K-10T. The unstabilized mount holds its angle when you release control or switch back. One 50-round belt is loaded and six are in reserve.
- T-55s use the TShSM-32PV, the T-62M1 uses the TShSM-41U. Use the game's laser range control with working stabilization and fire control. The three red digits read tens of metres. The drum reads hundreds. A range of 1100 m shows 110 and aligns the selected row at 11. The green window on the right is the loading indicator. The small green dot on the lower panel signals a valid range.
- With the main gun selected, open the in-game context menu and choose the vehicle's Ammo submenu. It also offers types beyond the first four slots. Counts refer to the ready rack. The submenu is hidden while restocking.
- Selecting the next round leaves the current scale in place until the load changes. Some types share a row. The coax has a dedicated row. Loading 9M117 selects the 1K13 display. Night vision uses the game's IR spotlight control. The beam is visible in intensifier mode.
- Use Lights → Convoy Lights for two green front markers, two amber side markers and two red rear markers. The upper red marker and the backlit number follow the turret. The digits come from the current vehicle. These lamps follow the original power circuit and hide during X-ray and after-action review. Headlights and the IR spotlight retain separate controls.
- Each vehicle carries eight smoke grenades in two salvos of four. The corresponding tubes empty after launch. Only the T-62M1 opens its rear ejection port during cycling.

## Protection in the game

| Model | Hull composite KE / CE | Turret composite KE / CE | Parts in the supplied armor assembly |
| --- | --- | --- | --- |
| T-55AM | 410 / 380 | 380 / 450 | 193 |
| T-55AMD | 410 / 380 | No composite brows | 29 |
| T-62M1 | 450 / 500 | 400 / 450 | 177 |

Values refer to full stacks in the designated regions. Only intersected layers count. Edges that project past the filler retain their outer casing and any underlying base armor. Each vehicle uses its own crew and internal meshes, ammunition rack layout and nine fuel sections. Separate material treatment keeps rubber, glass, mesh, fabric and timber distinct from painted metal.

The T-55AMD has eight visible, individually tracked interceptors. Coverage follows the modeled tubes. A damaged round, launcher or sensor affects availability. The AMD APS Enabled setting controls the system, while Effects toggles the visual sequence.

- Mode = "Bands" uses three game speed bands by default. The first covers 70 to below 180 at 80%, the second 180 to below 450 at 90%, and the last 450 through 700 at 65%. Speeds are in game metres per second. The first matching band wins.
- Mode = "Range" uses MinSpeed, MaxSpeed and Chance, preset to 70, 700 and 90%.
- HorizontalHalfAngle and VerticalHalfAngle are measured around each model axis. VerticalCenterElevation offsets the elevation center. All settings are independent game presets.

![T-55AMD in X-ray view](docs/images/amd-inside.jpg)

## Credits and limits

Exterior, internal, composite and K-10T artwork comes from the project assets. The supplied BLK files credit MAR1989. The mod builds the day and 1K13 scales from those files and draws the instrument panel, digits and indicators in the game. Raw art projects, game files and test plugins are excluded.

The ammunition and protection values are game adaptations. 3BM25 and 3BK17M build on GHPC's 3BM20 and 3BK5M. 3D3 uses a modified 3OF412 with the game's smoke system. 9M117 uses the native 9M112M or 9M112 guidance template. The DShKM reuses GHPC's 12.7 mm equipment, belt pattern and audio. 3D3 and 3OF27 use the closest available reticle rows. These settings are for this mod only.

## Building from source

Install the .NET 8 SDK. In PowerShell, run the following from the repository root with the path to your game installation.

```powershell
.\build.ps1 -Bin "D:\Games\Gunner HEAT PC\Bin"
```

The build reads GHPC and MelonLoader references from that folder and writes `Staging/Mods/TrioPack.dll`. Install the matching [full ZIP](https://github.com/kare984/GHPC-T-55AM_AMD_T-62M1/releases/download/v0.1.9/T-55AM-AMD-T-62M1-0.1.9-full.zip) for meshes and textures, then replace the DLL in `Bin/Mods`. GitHub source archives contain the build inputs only.

An unofficial GHPC mod by KARE. Game and third-party assets belong to their respective owners.
