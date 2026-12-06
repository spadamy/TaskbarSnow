# Changelog

All notable changes to **TaskbarSnow** are documented in this file.

## [1.6.0] - 2026-12-06

### Added
- **Photographic Wide-Cast Light Emission** in `LightsEngine.cs`:
  - Dual-layer squared-distance LUT (`WideLightLut` + `HotCoreLut`) with smooth **Reinhard optical tone-mapping** so bulbs cast genuine wide pools of warm/colored light across the taskbar surface without flat-disc clipping (`< 1 ms/frame`, `0` GC).
- **Full Christmas Lights Customization** (localized in all 12 languages, with contextual Snow/Lights tabs in `Both` mode):
  - **4 Color Palettes**: `Classic`, `Warm White`, `Icy`, `Neon`
  - **4 Animations**: `Twinkle` (breathing + periodic star-flashes), `Wave`, `Alternate`, `Steady`
  - **3 Precision Sliders (`10% – 100%`, 1% step + `[-]`/`[+]` + mouse wheel)**: `Light Brightness`, `Bulb Density`, and `Animation Speed`

## [1.5.0] - 2026-12-06

### Added
- **Christmas Lights Mode (`01 / Tryb efektu`: `Snow` / `Lights` / `Both`)** ([LightsEngine.cs](src/LightsEngine.cs)):
  - Festive draped dark-pine catenary cord along the top of the Windows taskbar with glowing multi-color hanging glass bulbs and sockets.
  - Cozy breathing glow animation with periodic bright **star-flash sparkles** on random bulbs, plus subtle shimmer when brushing the cursor across the garland.
  - Works standalone (`Lights`, ~`0.17 ms/frame`, `0` GC) or combined with falling snow, snowdrifts, and taskbar frost (`Both`).
  - Fully localized across all 12 languages in both Settings window and System Tray menu.

## [1.4.0] - 2026-12-06

### Added
- **Taskbar Frost / Freeze Effect (`06 / Zamrożenie paska`)** (`0% – 100%`, 1% precision + `[-]`/`[+]` buttons) — procedural frozen-glass ice haze, fine crystalline frost grain, and branching frost dendrites creeping organically from the taskbar's corners and edges.
- Dedicated static click-through layered frost window (`FrostRenderer.cs`) rendered **once** on resize or slider change — **0.00 ms CPU per animation frame**, works in both **In Taskbar** and **On Taskbar** modes!
- 1-unit precision (`1%` / `1 FPS`), sharp `[-]`/`[+]` step buttons, mouse wheel nudging, and expanded `10 – 120 FPS` range across all sliders.
- Security hardening: `DefaultDllImportSearchPaths(DllImportSearchPath.System32)` DLL-hijacking protection, least-privilege GitHub Actions workflow, DIB bounds caps, config size limits, and `SECURITY.md`.

## [1.3.0] - 2026-12-06

### Added
- **Fall Height (`Wysokość opadu`) slider** (`0%` Auto/Bar up to `100%` Full Screen) in all 12 languages — control how high above the taskbar the snow begins falling in both **In Taskbar** and **On Taskbar** modes.
- **Sparse dirty-rect erasure renderer** for tall fall zones (`> 140 px`), keeping `Update + Render` at **~0.11 ms/frame** with **0 GC allocations** even at 100% full-screen fall height (`1920 × 1032`).

### Fixed
- Fixed an issue on Windows 11 where clicking the taskbar or switching windows caused the snow to briefly gray out (rendered behind the translucent acrylic taskbar) or disappear for ~0.6s. Added an out-of-context Win32 `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND`..`EVENT_SYSTEM_CAPTUREEND`) + instant per-frame Z-order check (`GW_HWNDPREV`), explicit `HTTRANSPARENT`/`MA_NOACTIVATE` handling, and taskbar flyout class exclusions.

## [1.2.0] - 2026-12-06

### Added
- Built-in **12-language localization** (`PL`, `EN`, `RU`, `UK`, `DE`, `FR`, `ES`, `PT`, `ZH-CN`, `ZH-TW`, `JA`, `HI`) with automatic Windows UI language detection on first launch.
- Raw 6×2 ISO language grid in the Settings window + Language submenu in the System Tray menu, switching UI text, window title, and tray menu live.
- Script-aware Windows GDI font selection (`Consolas`, `Microsoft YaHei UI`, `Microsoft JhengHei UI`, `Yu Gothic UI`, `Nirmala UI`) and UTF-8 compilation (`/codepage:65001`).

## [1.1.0] - 2026-12-06

### Added
- Raw, sharp-edged native Win32 **Settings Window** (zero rounded corners — explicitly disables Windows 11 DWM corner rounding via `DWMWCP_DONOTROUND`, double-buffered GDI, zero UI frameworks).
- **4 Snow Styles**: `Soft` (anti-aliased fluffy), `Pixel` (retro square pixels & stepped drifts), `Crystal` (sparkling star crystals), and `Powder` (fine fast-drifting winter dust).
- **Snow Placement Mode**: switch live between **In Taskbar** (`W pasku`, snow falls inside taskbar) and **On Taskbar** (`NA pasku`, snow falls from above onto the taskbar's top edge).
- **Continuous Drift Thickness slider** (`0% – 100%`, including `0%` to disable drifts) dynamically scaled to the current taskbar height.
- **Smoothness / FPS slider** (`15 – 60 FPS`) with live CPU/power mode feedback and optional 20 FPS battery-eco toggle.
- **Dynamic Taskbar Resize Tracking**: automatically rescales overlay buffer, flakes, and existing snowdrifts smoothly whenever the taskbar grows, shrinks, changes DPI, or moves.
- Clicking the tray icon (or launching `TaskbarSnow.exe` while already running) opens the Settings window immediately.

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
