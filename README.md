# GTA K Mode

**Windows x64** · [Download v3.1.0](https://github.com/SheikhMamoonIjaz/gta-k-mode/releases/download/v3.1.0/GTA-K-Mode-3.1.0-Windows-x64.zip) · [Release notes](https://github.com/SheikhMamoonIjaz/gta-k-mode/releases) · [MIT license](LICENSE)

A Windows desktop companion for GTA 6. Choose a launcher and display, run a drive, then check real frame timing and memory pressure. The animated pixel skyline and controller artwork are drawn locally. The launcher window closes during play by default.

![GTA K Mode play screen](docs/Play.png)

Created by [Sheikh Mamoon Ijaz](https://github.com/SheikhMamoonIjaz). See [Credits](CREDITS.md) for the launcher teams and acknowledgements.

## Update first, then play

A gold notice shows which launcher has a new stable release. Select it or press **Alt+6** to see both version numbers. With notifications enabled, GTA K Mode checks at startup and every 30 minutes while open. When you press Play it checks the selected launcher again if the last successful check is over five minutes old. Failed requests use a retry delay. Windows may suppress desktop notifications. The notice inside the app stays visible.

1. **Update first** replaces Play for the affected launcher. The keyboard shortcut and controller follow the same rule.
2. Open the publisher's updater or release page. Complete the update and return to GTA K Mode. Detection runs when the window regains focus and periodically while it is open.
3. Once the installed version catches up, choose Play. Updating one launcher leaves the other launchers available.

When a feed is unavailable, the app tells you and asks whether to use the installed version. A stale response cannot create a mandatory update. Disable **Update notifications** to stop automatic requests. Use **Check all** for a manual refresh.

![Update first for Project Americas](docs/UpdateFirst.png)

## Start here

Extract the Windows x64 release to a writable folder. Run **Install.cmd** for a per-user desktop shortcut. Choose whether to start the watcher at sign-in. Portable use is also supported by opening **GTA K Mode.exe** in the extracted folder. Keep all files together. See [First drive](Read%20me.txt) for controls and recovery.

The app uses the .NET Framework 4.8, WPF and Windows PowerShell 5.1 on x64 Windows 10 or 11. It respects the machine's PowerShell policy. Some enterprise PCs restrict scripts or Windows performance counters.

### Connect launchers

**Updates** searches common local installation folders. Use **Choose folder** for a custom installation. Open each native launcher once to select your own game directory and create its settings. Only connect launchers and scripts you trust.

| Integration | What Play does | What sync covers | Update behavior |
| --- | --- | --- | --- |
| [VODKA](https://github.com/skuza-oss/vodka/releases) | Quick Play through the installed launcher | Native screen size, city detail, frames, RT, texture and launcher options | Download and verify a publisher package. Confirm installation inside VODKA. |
| [Project Americas](https://github.com/isaac-btw/AmericasLauncher/releases) | Opens Americas for runner selection | Runner, language, console, review and update settings. The runner owns rendering. | Its Auto Update option installs on a normal launcher start. |
| [LarpCity](https://github.com/larpcity/larp/releases) | Calls the installed launch script | Picture, frame settings, HUD, launch flags and supported INI options | Check the publisher feed. Updates are manual. A blocked feed leaves the installed copy usable. |

Checks query the publishers’ GitHub release feeds. Enable **Background downloads** to stage verified updates while the hub is open. A download stops when gameplay is detected. Recheck after playing to retry. ZIP checks use release SHA-256 digests and the VODKA checksum manifest when applicable. For a missing VODKA or Americas installation, download and verify the package, then choose **Install launcher** to extract a separate copy. This never runs the downloaded executable. Existing launchers keep their own update mechanisms. K Mode monitors installed versions for changes.

Launchers, runtimes and game assets are separate downloads. No third-party binaries, game files, local paths, personal preferences or save data are included. This is an independent utility.

## Pick a profile

**Display** chooses a 1920 × 1080 laptop or 2560 × 1440 monitor preset. Auto detect can prefer the monitor or follow the primary display. Other displays can use a manual profile. These profiles change game settings and leave Windows resolution alone.

**Graphics** offers Recommended, Low, Balanced, High, Ultra and Ultra RT. Recommended accounts for memory, processor threads, GPU support and screen size. Ultra RT sets VODKA's hardware ray tracing on supported GPUs. The city controls affect VODKA. A compatible GPU can use 2× frame generation. A stable 30 real FPS is the target for roughly 60 displayed frames. Actual performance depends on the scene, runner, hardware and shader preparation.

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

Personal data stays in the app folder. New setups use `%LOCALAPPDATA%\GTA-K-Mode`. Earlier installs keep `%LOCALAPPDATA%\VODKA-GameMode`. Portable installs use their extracted folder. The watcher reads the selected launch paths, manages the current account and starts KMonitor only on detected gameplay. A single watcher is supported per Windows session.

Exit the game and select **Restore now**. Keep a copy of profiles, any launcher folders under `KMode\Apps`, and `KMode\Save backups` before removing anything. To stop the watcher from the installed app directory run `.\GameMode.ps1 -Action Disable` in Windows PowerShell. To resume monitoring remove the local `disabled.flag` and reopen the app. Run setup again for optional monitoring at sign-in.

## Build from source

Use 64-bit Windows PowerShell in the source folder. The scripts call the .NET Framework compiler included with Windows.

```powershell
.\Build.ps1
.\tests\Run-Tests.ps1
.\Build.ps1 -Package
```

Tests use temporary fixtures, real desktop sensor reads, simulated controller packets and short-lived dummy processes. Config round trips use copies under the ignored build directory. No game starts. Pass `-Network` to the test runner to check public release feeds. The default suite stays offline.

To contribute a fix or report a bug, read [Contributing](CONTRIBUTING.md). The original code, scripts and artwork are released under the [MIT license](LICENSE).

The runtime ZIP in `release` comes from a file allowlist. Publish source files from this repository, never an installed copy or a full build directory. The app is unsigned. Review the scripts and build locally if preferred.
