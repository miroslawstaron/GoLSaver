# Verdant

[Build for macOS](macOS/README.md) · [Download Verdant 1.1 for Windows](https://github.com/miroslawstaron/GoLSaver/releases/download/v1.1/Verdant.scr)

A Windows screen saver that plays Conway’s Game of Life in green on true black. Each symbol is one live cell. The field wraps at the edges, so a glider can leave one side and return on the other.

![Green Life colonies on a black screen](docs/Preview.png)

## Try it or install it

Run `.\build.ps1` from PowerShell in the project folder to build **Verdant.scr**.

1. Keep **Verdant.scr** in a permanent folder on your PC. It runs on its own with the .NET Framework 4.8 runtime. The source files and previews can stay behind.
2. Right-click **Verdant.scr** and choose **Test** to see it full screen or **Configure** to change the look. On Windows 11, these commands may be under **Show more options**.
3. To enable it, right-click **Verdant.scr**, choose **Install**, then set the wait time and select **Apply** in Windows Screen Saver Settings.

Press a key, click, or move the mouse to leave full screen. To stop using Verdant, select another screen saver or **(None)** in Windows before removing the file.

## Reading the field

The glyphs show how many live neighbors each cell has in its eight surrounding squares.

| Live neighbors | Glyph | Next generation |
| --- | --- | --- |
| 0 | Ring | Dies |
| 1 | Single stroke | Dies |
| 2 | Two parallel strokes | Survives |
| 3 | Triangle | Survives |
| 4–6 | Diamond, pentagon or hexagon | Dies |
| 7–8 | Seven or eight rays | Dies |

An empty cell with exactly three live neighbors comes to life. In **Binary** mode a live cell shows **1** if it will survive and **0** if it will die. **Dots** uses the same round mark for every live cell. Brightness fades with age in all three modes.

## Adaptive zoom

The simulation runs beyond the visible area. When the population stays high for a second, the view gradually pulls back, revealing more of the same evolving world. Three zoom stages can show up to nine times the starting area. The minimum cell spacing is six pixels. The view holds its scale when the population falls, then resets during the fade to the next field.

[See the expanded field](docs/Expanded.png) · [See the settings window](docs/Settings.png)

## Appearance

The defaults are **Glyphs**, **Medium**, **Gentle** and **Soft**. Try **Dim** and **Slow** for a dark room. The other symbol sets are binary digits and round dots. **Full screen** in the settings window lets you try changes before saving them. **Save** stores your preferences under `HKCU\Software\VerdantSaver`.

Each monitor has its own field. New cells brighten gradually, survivors dim, and the entire field drifts diagonally even when a pattern stabilizes. A field fades to black and starts over after 65–90 seconds, or sooner if activity drops. There is no fixed text, clock, border or visible grid. These choices reduce persistent bright areas. They cannot guarantee protection from OLED burn-in. Keep Windows display sleep enabled for long periods away.

## Build and verify

Run these commands from PowerShell in this folder. The build uses the .NET Framework compiler included with Windows and requires no package downloads.

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -WindowsTest
.\build.ps1 -Record
```

The build produces **Verdant.scr**. The first test suite checks Life patterns, glyphs, zoom behavior, argument parsing, rendering, fades and restarts. The Windows suite also briefly opens the settings and full-screen windows, verifies the embedded preview, and closes the saver with Escape. The recorder produces an eight-second GIF with a short fade at the loop boundary. Generated previews and test executables go in the **artifacts** directory.

Windows invokes the saver with **/s** for full screen, **/c** or **/c:HWND** for configuration, and **/p HWND** for the embedded preview. Running the program with no arguments opens settings.
