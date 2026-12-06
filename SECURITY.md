# Security Policy

## Security Architecture

TaskbarSnow is designed with a minimal attack surface:

- **Zero Network Access**: Makes no HTTP/socket requests, collects no telemetry, and never contacts external servers.
- **Standard User Privileges (`asInvoker`)**: Never requires or requests Administrator / UAC elevation.
- **DLL Hijacking Protection**: Enforces `[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` so all Win32 P/Invoke libraries (`user32`, `gdi32`, `shell32`, `kernel32`, `dwmapi`, `wtsapi32`) are loaded strictly from `System32`.
- **No Process Injection**: Uses out-of-context `SetWinEventHook` (`WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS`) — never injects DLLs into Explorer or other processes.
- **Scoped Persistence**: Settings are stored strictly in `%APPDATA%\TaskbarSnow\config.ini` (size-capped), and optional autostart touches only `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Reporting a Vulnerability

If you discover a security vulnerability in TaskbarSnow, please report it privately via **GitHub Security Advisories** ("Report a vulnerability" under the Security tab) rather than opening a public issue. We will investigate and respond promptly.
