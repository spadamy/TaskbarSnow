# Contributing to TaskbarSnow

Thank you for your interest in contributing to **TaskbarSnow**!

## Design Principles

TaskbarSnow is designed around three strict principles:

1. **Ultra-low overhead** — Keep per-frame rendering under ~0.2 ms with **zero heap allocations per frame** (0 GC pressure) and minimal memory footprint.
2. **Zero external dependencies** — Only rely on built-in Windows Win32 APIs and `mscorlib`. Do not pull in WPF, WinForms, Electron, or heavy NuGet packages.
3. **One-click Windows build** — Keep C# syntax compatible with Windows' built-in `csc.exe` (C# 5) so anyone on Windows 10/11 can build `TaskbarSnow.exe` via `build.bat` or `build.ps1` without installing Visual Studio or SDKs.

## Local Development

1. Clone the repository:
   ```powershell
   git clone https://github.com/<your-username>/TaskbarSnow.git
   cd TaskbarSnow
   ```
2. Build with PowerShell or Command Prompt:
   ```powershell
   .\build.ps1
   ```
   or:
   ```cmd
   build.bat
   ```
3. Run the compiled binary:
   ```powershell
   .\dist\TaskbarSnow.exe
   ```

## Submitting Changes

1. Fork the repository and create a feature branch (`git checkout -b feat/my-feature`).
2. Keep commits focused and descriptive.
3. Verify your build succeeds cleanly with `.\build.ps1`.
4. Open a Pull Request describing your change and its performance impact.
