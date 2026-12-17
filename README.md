# GTA K Mode

**Windows x64** · [Download v3.2.1](https://github.com/SheikhMamoonIjaz/gta-k-mode/releases/download/v3.2.1/GTA-K-Mode-3.2.1-Windows-x64.zip) · [Release notes](https://github.com/SheikhMamoonIjaz/gta-k-mode/releases) · [MIT license](LICENSE)

A Windows desktop companion for GTA 6. Choose a launcher and display, run a drive, then check real frame timing and memory pressure. The animated pixel skyline and controller artwork are drawn locally. The launcher window closes during play by default.

![GTA K Mode play screen](docs/Play.png)

Created by [Sheikh Mamoon Ijaz](https://github.com/SheikhMamoonIjaz). See [Credits](CREDITS.md) for the launcher teams and acknowledgements.

## Update first, then play

The update popup lives inside GTA K Mode. It lists new stable releases and opens **Updates** (Alt+6). You can dismiss it with Escape or B. With checks enabled, the hub checks the publishers' GitHub feeds on startup and every 30 minutes while open. Play rechecks a selected launcher after five minutes. A confirmed update holds Play for that launcher until its installed version catches up. An unavailable feed shows a warning with an option to continue offline.

![In-app update notice](docs/UpdateNotice.png)

1. Extract the entire Windows x64 ZIP. Open **GTA K Mode Setup.exe** for a per-user install and desktop shortcuts. For portable use, keep the files together in a writable directory and open **GTA K Mode.exe**. Windows 10 or 11 with .NET Framework 4.8 is required.
2. Open **Updates**. Use **Find apps** or **Choose folder**. For a missing VODKA or Americas installation, choose **Download & verify** and then **Install launcher** when offered. Set the game folder and create settings in the native app once.
3. **Install now** updates a connected VODKA or Americas installation. To install future eligible releases on opening the hub, enable **Install updates automatically** and save. The switch starts off on a clean installation. Close the affected launcher before updating. The hub checks again on focus after external updates.
4. Choose your display and mode, review changes, then launch from the hub. Updates never launch a game. See [First drive](Read%20me.txt) for controls and recovery.

| Launcher | Start from the hub | Settings and updates |
| --- | --- | --- |
| [VODKA](https://github.com/skuza-oss/vodka/releases) | Quick Play through the installed launcher | Native profiles, city detail, textures, frame options and Quiet gameplay. Verified package installs and backups. |
| [Project Americas](https://github.com/isaac-btw/AmericasLauncher/releases) | Opens Americas or starts CNF / Community Quick Play | Reads the installed runner catalog. Syncs supported language, review and update options. Rendering belongs to the chosen runner. Verified package installs and backups. |
| [LarpCity](https://github.com/larpcity/larp/releases) | Starts the installed runner directly | Picture, frame settings, HUD and launch flags. Reads LARP_ entries in user.env. Custom user.ps1 hooks do not run. Manual updates only. A blocked feed leaves the installed copy in place. |

**How updates work.** The hub checks the fixed publisher repository, stable version, download size, SHA-256 digest and executable version. VODKA also requires its checksum manifest. Only recognized package files can replace installed files. Unknown layouts, linked folders, running games and failed checks stop installation. Replaced files are backed up under `KMode\Launcher backups`. Each backup includes a file list. A failed replacement triggers rollback. Keep your own copy of modifications to publisher files, including custom runner catalogs. A digest confirms a match to the published download and cannot establish a publisher's trustworthiness.

**Quiet gameplay** is on by default under Graphics. It hides VODKA performance advice and statistics, and requests a hidden performance panel for supported LARP runners. Startup progress has a separate control. Windows, driver and third-party warnings remain under their own controls. The hub sends no desktop notifications. Check **Live → Recovery** after play for performance advice.

GTA K Mode is independent. The release contains the companion app, original artwork and documentation. Install only launchers and games you trust. No game files, launcher binaries, personal settings or saved games are distributed.

## When loading looks stuck

In **Launchers → VODKA → Startup & style**, enable **Startup progress** and **Lighter startup**. For launches through GTA K Mode, the progress banner is scoped to startup. The first player prompt can appear over a dark background. Confirm **Player** with the controller or the displayed key. Another pipeline pass can follow the loading images. Wait for that counter to finish. Frame counts from these menus do not measure gameplay.

Keep the existing cache during the [VODKA 0.7.7 upgrade](https://github.com/skuza-oss/vodka/releases/tag/v0.7.7). With the game closed, use VODKA’s shader preparation tool to rebuild translations. **Balanced** prepares a smaller set of pipelines. Lighter startup can move some compilation to the first visit to a scene.

## Start CNF through Project Americas

Connect Project Americas 3.4.7 or later and an existing Windows LarpCity package in **Updates**. Point them at the same game directory. Choose **Launchers → Project Americas → CNF / Community**, then **Save & sync**. This changes the Americas Quick Play target and Community folder, and shares the LarpCity display profile. **Play CNF** uses the [publisher's command-line option](https://github.com/isaac-btw/AmericasLauncher/blob/v3.4.7/src/AmericasLauncher/MainWindow.CommandLine.cs). Americas runs its own package scripts. The direct LarpCity button uses the native session helper instead. Keep separate save backups for each runner.

## Pick a profile

**Display** chooses a 1920 × 1080 laptop or 2560 × 1440 monitor preset. Auto detect can prefer the monitor or follow the primary display. Other displays can use a manual profile. These profiles change game settings and leave Windows resolution alone.

**Graphics** offers Recommended, Low, Balanced, High, Ultra and Ultra RT. Recommended accounts for memory, processor threads, GPU support and screen size. VODKA manages hardware ray tracing across presets. Ultra RT uses the highest city settings on compatible hardware. The city controls affect VODKA. A compatible GPU can use 2× frame generation. A stable 30 real FPS is the target for roughly 60 displayed frames. Actual performance depends on the scene, runner, hardware and shader preparation.

**Adaptive city settings** offers a lighter city when the last VODKA drive at the same resolution lasted 90 seconds or more, had at least 12 samples and spent at least one third of them below 25 FPS. The profile is staged for review. An error, crash or thermal limit suppresses this suggestion.

Sync previews affected files. Each change has a backup. Newer external changes require review. Use **Launchers → Read settings** for edits made in another launcher. **Options → Save only** leaves native settings untouched.

## Control a session

![Live XInput test](docs/Controller.png)

- **Normal** leaves windows and networking alone. **K Mode** asks selected visible apps to close after the game starts. Save any work first. A window can refuse or stay in the tray. A journal tracks reopen requests and optional Wi-Fi reconnection. Bluetooth, the USB controller, speakers, system services and security software stay available.
- **Controller** shows XInput buttons, sticks and triggers. Hold Menu to return home. D-pad moves, A selects, B goes back and the shoulder buttons change pages. Navigation stops during play.
- **Live → Overview** shows a rolling frame graph, CPU load, GPU load, GPU temperature, RAM and VRAM. Device readings use NVIDIA NVML when available. The busiest game engine counter is a fallback. Timing depends on compatible VODKA or LarpCity logs. Unsupported readings display a dash.
- **Benchmark** queues a 60-second test. Use the same route and screen. The monitor waits up to two minutes for frame data before recording hardware alone. **Sessions** stores summaries and supported timing exports.
- **Memory** requests normal app closes using the saved list. VRAM cleanup needs dedicated GPU memory counters. The change after cleanup also reflects other running programs. Windows controls actual memory reclamation.
- **Recovery** classifies known errors and offers graphics from the last clean run of at least two minutes with 12 valid samples. Review the report before saving a local text file. It includes metrics and error categories. No reports are uploaded.

**F1** opens the guide. **F11** toggles full screen. **Alt+8** opens Controller. **Alt+9** opens Live. **Ctrl+R** restores apps and Wi-Fi early. Reopen the desktop shortcut while playing to inspect live readings.

## Data and removal

Personal data stays in the app folder. New setups use `%LOCALAPPDATA%\GTA-K-Mode`. Earlier installs keep `%LOCALAPPDATA%\VODKA-GameMode`. Portable installs use their extracted folder. KMonitor runs for launches from the hub or a requested cleanup or restore. It waits up to 15 minutes for the game, checks the executable and title path, then collects session data until exit. Games opened independently do not activate K Mode. No PowerShell host, startup watcher or service is required. Setup retires the matching legacy startup shortcut.

Exit the game and select **Restore now**. Keep a copy of profiles, any launcher folders under `KMode\Apps`, and `KMode\Save backups` before removing anything. Remove the desktop shortcuts and installed application directory when ready. Publisher applications and settings outside the directory are separate.

## Build from source

Use 64-bit Windows PowerShell in the source folder. The scripts call the .NET Framework compiler included with Windows.

```powershell
.\Build.ps1
.\tests\Run-Tests.ps1
.\Build.ps1 -Package
```

Tests use temporary fixtures, real desktop sensor reads, simulated controller packets and short-lived dummy processes. Config round trips use copies under the ignored build directory. No game starts. Pass `-Network` to the test runner to check public release feeds. The default suite stays offline.

To contribute a fix or report a bug, read [Contributing](CONTRIBUTING.md). The original code, scripts and artwork are released under the [MIT license](LICENSE).

The runtime ZIP in `release` comes from a file allowlist. Publish source files from this repository, never an installed copy or a full build directory. The app is unsigned. Review the source and build locally if preferred.
