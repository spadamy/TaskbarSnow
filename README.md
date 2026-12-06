# TaskbarSnow

[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)](#requirements)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Free to Use](https://img.shields.io/badge/Free%20to%20Use-100%25%20Open%20Source-success)](LICENSE)
[![Zero Dependencies](https://img.shields.io/badge/Dependencies-None-brightgreen)](#why-so-lightweight)
[![Size](https://img.shields.io/badge/Binary-~130%20KB-informational)](#performance-benchmarks)

> 🌐 **Language:** **English** | [Polski (README.pl.md)](README.pl.md)

**TaskbarSnow** is an ultra-lightweight Windows utility that renders gentle falling snow directly on your Windows taskbar, gradually accumulating into tiny, organic snowdrifts (*malutkie zaspy*) along the bottom edge — while staying 100% click-through and using practically zero CPU and RAM.

![TaskbarSnow Preview (Dark & Light Windows 11 Taskbar)](assets/preview.png)

---

## Features

- **Christmas Lights Mode (`Snow` / `Lights` / `Both`)** — Festive draped catenary garland casting realistic, Reinhard tone-mapped pools of light across the taskbar, with **4 palettes** (`Classic`, `Warm`, `Icy`, `Neon`), **4 animations** (`Twinkle`, `Wave`, `Alternate`, `Steady`), and precision sliders for **Light Brightness**, **Bulb Density**, and **Animation Speed**. Can run standalone or combined with snow & frost!
- **Taskbar Frost / Freeze Effect (0% CPU)** — Procedural frozen-glass ice crystals, branching corner dendrites, and fine crystalline frost grain clinging organically to the taskbar edges (`0% – 100%` slider). Rendered once on a static layered surface for **0.00 ms/frame** animation cost!
- **4 Visual Snow Styles** — Switch live between **Soft** (smooth anti-aliased flakes), **Pixel** (crisp retro pixel flakes & stepped drifts), **Crystal** (twinkling snow stars), and **Powder** (fine fast-drifting snow dust).
- **In Taskbar or On Taskbar Placement** — Choose whether snow falls **inside** the taskbar (accumulating along its bottom edge) or **onto** the taskbar from above (accumulating along its top edge).
- **Dynamic Taskbar Size Tracking** — Automatically adapts and rescales snowdrifts smoothly whenever your taskbar grows, shrinks, changes DPI, or switches between compact/multi-row sizes.
- **12 Built-In Languages** — Instant live switching (with automatic Windows locale detection) across **Polish, English, Russian, Ukrainian, German, French, Spanish, Portuguese, Chinese (Simplified), Taiwanese (Traditional Chinese), Japanese, and Hindi**.
- **Sharp-Edged Minimalist Settings Window** — Pure native Win32 settings UI with zero rounded corners (`DWMWCP_DONOTROUND` on Windows 11), continuous sliders for **Drift Thickness (0–100%)**, **Fall Height (Auto – 100% Full Screen)**, **Taskbar Frost (0–100%)**, and **Smoothness (10–120 FPS)**, with instant live preview.
- **100% Click-Through & Non-Intrusive** — Uses `WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`. Never steals focus, never blocks clicks, hovers, or drag-and-drop, and never shows up in `Alt+Tab`.
- **Optional Cursor Breeze** — Moving your mouse across the taskbar gently swirls nearby snowflakes and puffs a tiny bit of snow off the drifts.
- **Smart Power & Context Awareness**:
  - Automatically pauses and hides during fullscreen apps, games, or videos.
  - Automatically pauses on lock screen (`Win+L`) and system sleep/suspend.
  - Automatically hides when the taskbar is auto-hidden off-screen.
  - Optional automatic step-down to 20 FPS on laptop battery power.
  - Automatically recovers if `explorer.exe` restarts.
- **Multi-Monitor & HiDPI Ready** — Supports primary (`Shell_TrayWnd`) and secondary (`Shell_SecondaryTrayWnd`) taskbars with Per-Monitor DPI Awareness V2.

### Christmas Lights & Full Winter Combo

Festive draped Christmas lights garland with occasional bright star-flash sparkles (standalone `Lights` mode and combined `Both` mode with snow + frost):

![TaskbarSnow Christmas Lights Mode](assets/lights-preview.png)

### Frozen Taskbar Effect

Procedural frost crystals & dendrites rendered once onto a static zero-CPU layer (shown at `45%` and `85%` frost with falling snow & drifts):

![TaskbarSnow Frozen Taskbar Effect](assets/frost-preview.png)

### Settings Window

Click the snowflake tray icon (or run `TaskbarSnow.exe` again while running) to open the minimalist sharp-edged settings window:

<p align="center">
  <img src="assets/settings-preview.png" alt="TaskbarSnow Settings Window" width="380" />
</p>

---

## Performance Benchmarks

Because TaskbarSnow renders **only** the narrow taskbar strip (e.g., `1920 × 48` = 92,160 pixels instead of a full 2M+ pixel screen) using direct Win32 `CreateDIBSection` + `UpdateLayeredWindow` with **zero per-frame heap allocations**, its footprint is tiny:

| Metric (1920 × 48 In-Taskbar / 1920 × 96 On-Taskbar) | Measured Result |
| --- | --- |
| Executable size (`TaskbarSnow.exe`) | **~130 KB** (single file, icon, UI, snow, lights, frost & 12 languages) |
| Avg frame time (`Snow` / `Pixel` / `Wide-Glow Lights` / `100%` Height) | **0.11–0.18 ms** / **0.07 ms** / **0.97 ms** / **0.11 ms** |
| CPU usage @ 30 FPS (single-core / 8-core total) | **~0.34–0.53% / ~0.04–0.07%** |
| GC Gen0 collections during rendering | **0** |
| Managed heap allocation per frame | **0 bytes** |
| Memory usage (Private Bytes) | **~10 MB** (pure Win32 + `mscorlib`, no WPF/WinForms) |

---

## Quick Start

### Option 1: Download Prebuilt Binary
Download `TaskbarSnow.exe` from the [Releases](../../releases) page and double-click it. No installer or runtime downloads required.

### Option 2: Build from Source (Zero Dependencies!)
Every Windows 10 and Windows 11 PC already includes the compiler needed to build TaskbarSnow — no Visual Studio or SDK downloads required:

```powershell
git clone https://github.com/spadamy/TaskbarSnow.git
cd TaskbarSnow
.\build.ps1
```

Or simply double-click `build.bat` (or run `build.bat` in Command Prompt).
The compiled binary will be created at `dist\TaskbarSnow.exe`.

> **Optional (.NET 8 SDK):** If you prefer building with the .NET SDK, a standard `TaskbarSnow.csproj` is also included (`dotnet build -c Release`).

---

## How to Open Settings & Controls

TaskbarSnow starts quietly with **snow only** by default. You can open the **Settings window** in any of 3 ways:

1. **Left-click** the blue snowflake icon in the Windows system tray (near the clock — if hidden, click the `^` arrow first).
2. **Right-click** the snowflake icon → **Settings...**
3. **Run `TaskbarSnow.exe` a second time** while it is already running (or launch it with `TaskbarSnow.exe --settings`).

> All changes apply **live** and are automatically saved to `%APPDATA%\TaskbarSnow\config.ini`. Closing the settings window (`X`, `Close`, or `Esc`) keeps the effect running in the background — to exit completely, right-click the tray icon and choose **Exit TaskbarSnow**.

### Settings Overview

| Section | Options |
| --- | --- |
| **Language** | 12 languages: `PL` · `EN` · `RU` · `UK` · `DE` · `FR` · `ES` · `PT` · `CN` · `TW` · `JP` · `HI` |
| **Effect Mode** | `Snow` (default) · `Lights` · `Both` (with dedicated Snow/Lights sub-tabs) |
| **Snow Options** | Placement (`In Taskbar` / `On Taskbar`), Style (`Soft` / `Pixel` / `Crystal` / `Powder`), Intensity (`Light` / `Normal` / `Heavy` / `Blizzard`), Drift Thickness (`0–100%`), Fall Height (`Auto – 100% Full Screen`) |
| **Lights Options** | Palette (`Classic` / `Warm` / `Icy` / `Neon`), Animation (`Twinkle` / `Wave` / `Alternate` / `Steady`), Light Brightness (`10–100%`), Bulb Density (`10–100%`), Animation Speed (`10–100%`) |
| **Taskbar Frost** | `0% (Off) – 100%` frozen-glass edge frost (0% CPU during animation) |
| **Smoothness (FPS)** | `10 – 120 FPS` (1-unit precision via drag, `[-]`/`[+]` buttons, or mouse wheel) |
| **System Options** | Cursor breeze, Fullscreen auto-pause, All monitors, Eco 20 FPS on battery, Start with Windows |

---

## Why So Lightweight?

- **Direct Win32 Layered Rendering**: Writes premultiplied 32-bit ARGB pixels directly into a pre-allocated `CreateDIBSection` pointer (`uint*`) and commits via `UpdateLayeredWindow`.
- **No UI Framework Bloat**: Does not load WPF, WinForms, GDI+, WebView2, or Electron — only `mscorlib` and native Windows DLLs (`user32`, `gdi32`, `shell32`, `kernel32`, `wtsapi32`).
- **Value-Type Particle Pool**: All snowflakes live in a flat pre-allocated `struct[]` array, avoiding garbage collector spikes completely.
- **Taskbar-Only Surface**: Only updates the ~48 px tall taskbar rectangle rather than compositing a full-screen transparent window.

---

## Project Structure

```text
TaskbarSnow/
├── src/
│   ├── Program.cs          # Entry point, single-instance mutex, Win32 message loop & power/fullscreen guards
│   ├── NativeMethods.cs    # Win32 P/Invoke definitions
│   ├── SnowEngine.cs       # Zero-allocation snow physics, Gaussian drift accumulation & ARGB32 renderer
│   ├── FrostRenderer.cs    # Procedural frozen-glass edge frost, ice grain & dendritic branches (0% anim CPU)
│   ├── LightsEngine.cs     # Festive draped Christmas lights garland with breathing glow & star-flash sparkles
│   ├── TaskbarOverlay.cs   # Per-taskbar layered click-through window & dynamic resize tracker
│   ├── SettingsWindow.cs   # Minimalist sharp-edged native Win32 settings UI (DWMWCP_DONOTROUND)
│   ├── TrayManager.cs      # Native Win32 system tray icon & context menu
│   ├── Localization.cs     # Built-in 12-language UI tables & OS language auto-detection
│   ├── Config.cs           # Lightweight INI config persistence & Windows Startup toggle
│   ├── AppIcon.cs          # Procedural crisp snowflake HICON generator
│   ├── AssemblyInfo.cs     # File version metadata
│   └── app.manifest        # Per-Monitor V2 DPI awareness manifest
├── assets/
│   ├── icon.ico            # Multi-size application icon
│   ├── preview.png         # Real SnowEngine render preview (Dark & Light taskbar)
│   ├── lights-preview.png  # Christmas lights 4-palette wide-glow preview
│   ├── frost-preview.png   # Procedural taskbar frost preview
│   └── settings-preview.png# Settings UI preview
├── .github/workflows/
│   └── build.yml           # Automated Windows CI build & tagged GitHub Releases
├── SECURITY.md             # Security architecture & vulnerability reporting policy
├── build.bat               # One-click Windows build (zero external tools)
├── build.ps1               # PowerShell build script
└── TaskbarSnow.csproj      # Optional .NET SDK project file
```

---

## Requirements

- **OS:** Windows 10 or Windows 11 (x64 / x86 / ARM64 via AnyCPU)
- **Runtime:** Built-in Windows .NET Framework 4.x (preinstalled on all Windows 10/11 systems)

---

## License

**TaskbarSnow is 100% free to use, modify, and share** (no ads, no paywalls, no telemetry) under the [MIT License](LICENSE).
