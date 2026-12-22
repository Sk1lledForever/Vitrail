# Vitrail

![Vitrail's widgets](docs/preview.png)

macOS-style desktop widgets for Windows, in Liquid Glass. .NET 10, WPF, no third-party dependencies.

## Install
1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).
2. Download `Vitrail.exe` from the [latest release](https://github.com/Sk1lledForever/Vitrail/releases/latest) and put it in a folder of your own, such as `Documents\Vitrail`.

The file is not signed, so Windows may show a warning the first time you open it.
After that, Vitrail updates itself (you can turn this off in Settings › Updates).

## Run from source
`dotnet run -c Release`

## Use
- **Add**: open the gallery, pick a size, click “Add”. The icon near the clock reopens the window.
- **Move**: drag the widget; it snaps to the grid.
- **Edit**: right-click it, or use the “My widgets” page (size, material, options, the widget's own style).
- **Remove**: “Undo” brings it back with its content; after that, use “Restore” in the icon's menu until Vitrail closes.

## Customise
Auto, Light, Dark, Tinted, Clear and Solid materials; tint, accent, blur, refraction, edge thickness,
dispersion, highlights, saturation, corner radius, shadow, font and text colour.

## Add a widget
Without coding: a JSON file, see [WIDGETS.md](WIDGETS.md). In C#:
create a class derived from `Widget` (`Build` creates the content, `Tick` refreshes it), then add it to `WidgetCatalog.BuiltIn`.

## Command-line options
| Option | Effect |
|---|---|
| `--version` | Prints the version |
| `--silent` | Starts without opening the window |
| `--data <folder>` | Uses another settings folder (default: `%APPDATA%\Vitrail`) |
| `--render <folder>` | Produces check sheets without touching the desktop |
| `--only sheets\|pages\|editors` | With `--render`, produces one part only (they can run in parallel) |

## Publish a version
Increase `<Version>` in `Vitrail.csproj`, commit, then run `powershell -ExecutionPolicy Bypass -File release.ps1`.
Installed copies pick up the new version within six hours.
