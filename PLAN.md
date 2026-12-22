# Vitrail: plan

**Idea**: macOS-style widgets on the Windows desktop, with glass that really refracts the wallpaper.

| Layer | Role | Folder |
|---|---|---|
| Glass | Styles, squircle shape, blur, refraction (Snell), dispersion, highlights, shadow | `Glass/` |
| Core | JSON settings, per-screen wallpaper, Windows APIs, start with Windows, updates | `Core/` |
| Widgets | One class per widget + a registry (`WidgetCatalog`) | `Widgets/` |
| Custom widgets | JSON widgets: definition, bindings, sources (web, file, time, system, Discord), hot reload | `Widgets/Custom/` |
| Views | Widget window; main window (`MainWindow`), pages (`Pages`), style editor, shared controls (`Controls`) | `Views/` |

## Technical choices
- **.NET 10 + WPF**: per-pixel transparent windows, built-in Fluent theme, no third-party packages.
- **Glass computed from the wallpaper**: the image if the wallpaper is still (no cost at rest), the Wallpaper Engine or Lively window if it is animated (adjustable rate, paused when the widgets are covered).
- **Widgets behind the windows**, raised when the desktop is shown (Win+D).
- **Global style + a style per widget** if wanted.

## Materials
Auto (follows Windows), Light, Dark, Tinted, Clear, Solid.

## Next ideas
- “Create” page (visual editor), widget sharing with a list of the access requested, Discord voice channel, signed installer.
