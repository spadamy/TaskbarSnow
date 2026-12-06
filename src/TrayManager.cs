using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Native Win32 system tray icon and context menu manager.
    /// Zero WinForms/WPF overhead.
    /// </summary>
    internal sealed class TrayManager : IDisposable
    {
        // Menu Command IDs
        public const int CmdTogglePause = 1001;
        public const int CmdClearDrifts = 1002;
        public const int CmdIntensityLight = 1010;
        public const int CmdIntensityNormal = 1011;
        public const int CmdIntensityBlizzard = 1012;
        public const int CmdDriftTiny = 1020;
        public const int CmdDriftSmall = 1021;
        public const int CmdDriftMedium = 1022;
        public const int CmdFps20 = 1030;
        public const int CmdFps30 = 1031;
        public const int CmdToggleMouseBreeze = 1040;
        public const int CmdToggleFullscreenPause = 1041;
        public const int CmdToggleMultiMonitor = 1042;
        public const int CmdToggleStartup = 1050;
        public const int CmdExit = 1099;

        private const uint TrayIconId = 1;

        private readonly IntPtr _ownerHwnd;
        private IntPtr _hIcon;
        private bool _added;
        private bool _disposed;

        public TrayManager(IntPtr ownerHwnd)
        {
            _ownerHwnd = ownerHwnd;
            _hIcon = AppIcon.CreateSnowflakeIcon();
            AddOrUpdateIcon(false);
        }

        public void AddOrUpdateIcon(bool paused)
        {
            if (_ownerHwnd == IntPtr.Zero) return;

            NativeMethods.NOTIFYICONDATA nid = new NativeMethods.NOTIFYICONDATA();
            nid.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.NOTIFYICONDATA));
            nid.hWnd = _ownerHwnd;
            nid.uID = TrayIconId;
            nid.uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP;
            nid.uCallbackMessage = NativeMethods.WM_TRAYICON;
            nid.hIcon = _hIcon;
            nid.szTip = paused ? "TaskbarSnow (Paused)" : "TaskbarSnow - Falling Snow";

            if (!_added)
            {
                _added = NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_ADD, ref nid);
            }
            else
            {
                NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_MODIFY, ref nid);
            }
        }

        public void ReAddAfterExplorerRestart(bool paused)
        {
            _added = false;
            AddOrUpdateIcon(paused);
        }

        public void ShowContextMenu(AppConfig config, bool userPaused)
        {
            IntPtr hMenu = NativeMethods.CreatePopupMenu();
            if (hMenu == IntPtr.Zero) return;

            IntPtr hIntensityMenu = NativeMethods.CreatePopupMenu();
            IntPtr hDriftMenu = NativeMethods.CreatePopupMenu();
            IntPtr hPerfMenu = NativeMethods.CreatePopupMenu();

            try
            {
                // Intensity submenu
                AppendItem(hIntensityMenu, CmdIntensityLight, "Light", config.Intensity == SnowIntensity.Light);
                AppendItem(hIntensityMenu, CmdIntensityNormal, "Normal", config.Intensity == SnowIntensity.Normal);
                AppendItem(hIntensityMenu, CmdIntensityBlizzard, "Blizzard", config.Intensity == SnowIntensity.Blizzard);

                // Drift height submenu
                AppendItem(hDriftMenu, CmdDriftTiny, "Tiny (Subtle)", config.DriftSize == DriftSize.Tiny);
                AppendItem(hDriftMenu, CmdDriftSmall, "Small (Default)", config.DriftSize == DriftSize.Small);
                AppendItem(hDriftMenu, CmdDriftMedium, "Medium (Cozy)", config.DriftSize == DriftSize.Medium);

                // Performance submenu
                AppendItem(hPerfMenu, CmdFps20, "20 FPS (Ultra-Eco)", config.TargetFps == 20);
                AppendItem(hPerfMenu, CmdFps30, "30 FPS (Balanced)", config.TargetFps == 30);

                // Main menu
                AppendItem(hMenu, CmdTogglePause, userPaused ? "Resume Snow" : "Pause Snow", false);
                AppendItem(hMenu, CmdClearDrifts, "Clear Snowdrifts", false);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hIntensityMenu.ToInt64(), "Snow Intensity");
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hDriftMenu.ToInt64(), "Snowdrift Height");
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hPerfMenu.ToInt64(), "Performance Mode");
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdToggleMouseBreeze, "Cursor Breeze Effect", config.MouseBreeze);
                AppendItem(hMenu, CmdToggleFullscreenPause, "Auto-Pause on Fullscreen", config.PauseOnFullscreen);
                AppendItem(hMenu, CmdToggleMultiMonitor, "All Monitor Taskbars", config.MultiMonitor);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdToggleStartup, "Start with Windows", AppConfig.IsStartupEnabled());
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdExit, "Exit TaskbarSnow", false);

                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);

                // Required by Win32 so menu dismisses cleanly when clicking outside
                NativeMethods.SetForegroundWindow(_ownerHwnd);
                NativeMethods.TrackPopupMenu(
                    hMenu,
                    NativeMethods.TPM_LEFTALIGN | NativeMethods.TPM_BOTTOMALIGN | NativeMethods.TPM_RIGHTBUTTON,
                    pt.X, pt.Y, 0, _ownerHwnd, IntPtr.Zero);
            }
            finally
            {
                // DestroyMenu recursively frees attached submenus
                NativeMethods.DestroyMenu(hMenu);
            }
        }

        private static void AppendItem(IntPtr hMenu, int id, string text, bool isChecked)
        {
            uint flags = NativeMethods.MF_STRING | (isChecked ? NativeMethods.MF_CHECKED : 0U);
            NativeMethods.AppendMenuW(hMenu, flags, (UIntPtr)(uint)id, text);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_added && _ownerHwnd != IntPtr.Zero)
            {
                NativeMethods.NOTIFYICONDATA nid = new NativeMethods.NOTIFYICONDATA();
                nid.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.NOTIFYICONDATA));
                nid.hWnd = _ownerHwnd;
                nid.uID = TrayIconId;
                NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_DELETE, ref nid);
                _added = false;
            }

            if (_hIcon != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_hIcon);
                _hIcon = IntPtr.Zero;
            }
        }
    }
}
