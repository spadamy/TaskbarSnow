# Changelog

All notable changes to **TaskbarSnow** are documented in this file.

## [1.0.0] - 2026-12-06

### Added
- Falling multi-depth anti-aliased snowflakes strictly bounded to the Windows taskbar overlay.
- Organic tiny snowdrifts (*malutkie zaspy*) with Gaussian snow accumulation, angle-of-repose slope relaxation, subtle 3D shading, and light/dark taskbar contrast rim.
- Ultra-lightweight Win32 `UpdateLayeredWindow` + `CreateDIBSection` premultiplied ARGB32 software renderer with **zero heap allocations per frame**.
- Multi-monitor taskbar support (`Shell_TrayWnd` + `Shell_SecondaryTrayWnd`) and Per-Monitor V2 DPI awareness.
- Native Win32 system tray icon and context menu:
  - Pause / Resume snow (also via double-click on tray icon)
  - Clear snowdrifts
  - Snow intensity presets (Light / Normal / Blizzard)
  - Snowdrift height presets (Tiny / Small / Medium)
  - Performance mode (20 FPS Ultra-Eco / 30 FPS Balanced)
  - Interactive cursor breeze effect toggle
  - Auto-pause on fullscreen apps/games toggle
  - All-monitor taskbars toggle
  - Start with Windows toggle (`HKCU\...\Run`)
- Smart power & context awareness: auto-pauses on session lock, sleep/suspend, auto-hidden taskbar, and fullscreen applications; automatically steps down to 20 FPS on battery.
- Automatic recovery after `explorer.exe` restarts (`TaskbarCreated`).
- Zero-dependency Windows build scripts (`build.bat`, `build.ps1`) and GitHub Actions CI/Release workflow.
