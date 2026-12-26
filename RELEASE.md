## Controller response, a simpler dashboard and Advanced options

Extract **GTA-K-Mode-3.7.2-Windows-x64.zip** and run **GTA K Mode Setup.exe** with the hub and game closed. The app requires 64-bit Windows 10 or 11 with .NET Framework 4.8. The package is unsigned. Compare the ZIP with its SHA-256 checksum.

- Choose **Responsive** to keep Reflex on and skip both generated frames and Neural Rendering. You can change image quality independently.
- **Picture → Faster controls** skips VODKA’s optional frame smoothing on direct launches. Set it separately for each screen. Check the controller connection under **Sound & input**.
- Try **Balanced** image quality to reduce GPU load. The surface detail slider now uses VODKA’s supported values.
- Session reports use estimated base FPS from the game window when frame intervals are missing. This estimate excludes generated frames and does not drive automatic tuning.
- Home now summarizes the picture and pre-launch actions. Pick Responsive, Natural, Smooth motion or Everyday under **Picture**.
- **Advanced options** groups detailed graphics, memory, shader and game file settings. Press Escape to return to the list.
- **DLSS 5** distinguishes configured generation from reported frame presentation.
- The optional timed offline test launches the game without closing apps and restores Wi-Fi after three minutes or at game exit.
- In GTA 6 Game Mode, choose a display under **DLSS 5**. **Neural + 2×** requests a single neural pass with native 2× frame generation. Changing to 3× or 4× leaves Neural Rendering off to avoid a known openNR conflict.
- Tune style, strength, surface and skin detail, local tone, foreground masking and the model. The classic hub reads the same per-display look.
- Review the previous log for neural frame evaluation and frame generation status. VODKA decides which effects actually run.
- **Game files** can link a game folder, test connected profiles without opening the game and select Smooth play or Quick start separately on each screen.
- **Shaders** counts unique pipeline records and reports pauses during compilation. Keep the existing shader cache.

Review app cleanup and Wi-Fi before starting. The original launcher integrations, saved profiles and recovery shortcuts remain available. No third-party game files, models or runtimes are included.

Created by [Sheikh Mamoon Ijaz](https://github.com/SheikhMamoonIjaz). [Credits](CREDITS.md) · [MIT license](LICENSE)
