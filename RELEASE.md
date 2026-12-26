## Video memory and shader preparation

Download **GTA-K-Mode-3.5.0-Windows-x64.zip**, extract the entire archive and run **GTA K Mode Setup.exe** with the game and hub closed. The app requires 64-bit Windows 10 or 11 and .NET Framework 4.8. The build is unsigned. Compare the ZIP with **SHA256SUMS.txt** before extracting.

### What changed since 3.2.1

- **GTA 6 Game Mode** adds a direct VODKA dashboard. Open the desktop shortcut or select **Shaders & VRAM** on the classic hub’s Play page. The classic hub still manages VODKA, Project Americas and LarpCity.
- **Video memory** lets you choose Standard, Balanced or Low VRAM per display. Low VRAM defers the fallback upscaler and reduces texture detail when automatic graphics are enabled. Memory targets are estimates. Check peak VRAM, lowest free RAM and GPU temperature after a session.
- **Shaders** reads cache counters and distinguishes misses from write errors. Balanced and Full run VODKA’s own preparation with the game closed. Your cache stays in place. **Reduce texture shimmer** is a separate option under Video memory.
- **Graphics** remembers separate 1080p and 1440p choices. Frame generation offers Off, 2×, 3× and 4× on compatible setups. Experimental single-pass Neural Rendering pauses frame generation. Actual support depends on the installed runtime and GPU.
- **Session reports** now associate direct launches with the correct display and can show long frames with pipeline waits. Logging starts enabled. Each logged launch replaces the previous local runtime log. Turn it off under Shaders. Keep raw logs private.

### Before your first drive

The dashboard starts with selected app cleanup and Wi-Fi control enabled. **Save your work first** and review the switches on Overview. App cleanup requests normal closure and respects save prompts. Bluetooth, USB and audio stay available. Use **Restore now** or the desktop recovery shortcut if a session is interrupted. **Free RAM** requests app closure once without disconnecting Wi-Fi.

[Dashboard screenshots and user guide](https://github.com/SheikhMamoonIjaz/gta-k-mode/blob/v3.5.0/README.md) · [Credits](https://github.com/SheikhMamoonIjaz/gta-k-mode/blob/v3.5.0/CREDITS.md) · [MIT license](https://github.com/SheikhMamoonIjaz/gta-k-mode/blob/v3.5.0/LICENSE)

Created by [Sheikh Mamoon Ijaz](https://github.com/SheikhMamoonIjaz). Game data, personal profiles and third-party launchers are separate.
