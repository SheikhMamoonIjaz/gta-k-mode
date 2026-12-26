## Neural Rendering and native 2× generation

Extract **GTA-K-Mode-3.6.0-Windows-x64.zip** and run **GTA K Mode Setup.exe** with the hub and game closed. The app requires 64-bit Windows 10 or 11 with .NET Framework 4.8. The package is unsigned. Compare the ZIP with its SHA-256 checksum.

- In GTA 6 Game Mode, choose a display under **DLSS 5**. **Neural + 2×** requests a single neural pass with native 2× frame generation. Changing to 3× or 4× leaves Neural Rendering off to avoid a known openNR conflict.
- Tune style, strength, surface and skin detail, local tone, foreground masking and the model. The classic hub reads the same per-display look.
- Review the previous log for neural frame evaluation and frame generation status. VODKA decides which effects actually run.
- **Game files** can link a game folder, test connected profiles without opening the game and select Smooth play or Quick start separately on each screen.
- **Shaders** counts unique pipeline records and reports pauses during compilation. Keep the existing shader cache.

Review app cleanup and Wi-Fi before starting. The original launcher integrations, saved profiles and recovery shortcuts remain available. No third-party game files, models or runtimes are included.

Created by [Sheikh Mamoon Ijaz](https://github.com/SheikhMamoonIjaz). [Credits](CREDITS.md) · [MIT license](LICENSE)
