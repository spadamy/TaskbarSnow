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
        public const int CmdOpenSettings = 1000;
        public const int CmdTogglePause = 1001;
        public const int CmdClearDrifts = 1002;
        public const int CmdPlaceIn = 1005;
        public const int CmdPlaceOn = 1006;
        public const int CmdStyleSoft = 1010;
        public const int CmdStylePixel = 1011;
        public const int CmdStyleCrystal = 1012;
        public const int CmdStylePowder = 1013;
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
            nid.szTip = paused ? "TaskbarSnow (Pauza) - Kliknij dla ustawień" : "TaskbarSnow - Kliknij dla ustawień";

            if (!_added)
                _added = NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_ADD, ref nid);
            else
                NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_MODIFY, ref nid);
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

            IntPtr hPlaceMenu = NativeMethods.CreatePopupMenu();
            IntPtr hStyleMenu = NativeMethods.CreatePopupMenu();

            try
            {
                AppendItem(hPlaceMenu, CmdPlaceIn, "W pasku (In Taskbar)", config.Placement == SnowPlacement.InTaskbar);
                AppendItem(hPlaceMenu, CmdPlaceOn, "NA pasku (On Taskbar)", config.Placement == SnowPlacement.OnTaskbar);

                AppendItem(hStyleMenu, CmdStyleSoft, "Miękki (Soft)", config.Style == SnowStyle.Soft);
                AppendItem(hStyleMenu, CmdStylePixel, "Piksel (Pixel)", config.Style == SnowStyle.Pixel);
                AppendItem(hStyleMenu, CmdStyleCrystal, "Kryształ (Crystal)", config.Style == SnowStyle.Crystal);
                AppendItem(hStyleMenu, CmdStylePowder, "Pyłek (Powder)", config.Style == SnowStyle.Powder);

                AppendItem(hMenu, CmdOpenSettings, "Ustawienia...", false);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdTogglePause, userPaused ? "Wznów śnieg" : "Pauza", false);
                AppendItem(hMenu, CmdClearDrifts, "Wyczyść zaspy", false);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hPlaceMenu.ToInt64(), "Położenie śniegu");
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hStyleMenu.ToInt64(), "Styl śniegu");
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdToggleStartup, "Uruchamiaj z Windows", AppConfig.IsStartupEnabled());
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdExit, "Zakończ TaskbarSnow", false);

                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);

                NativeMethods.SetForegroundWindow(_ownerHwnd);
                NativeMethods.TrackPopupMenu(
                    hMenu,
                    NativeMethods.TPM_LEFTALIGN | NativeMethods.TPM_BOTTOMALIGN | NativeMethods.TPM_RIGHTBUTTON,
                    pt.X, pt.Y, 0, _ownerHwnd, IntPtr.Zero);
            }
            finally
            {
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
