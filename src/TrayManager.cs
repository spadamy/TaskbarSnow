using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Native Win32 system tray icon and localized context menu manager.
    /// Zero WinForms/WPF overhead.
    /// </summary>
    internal sealed class TrayManager : IDisposable
    {
        // Menu Command IDs
        public const int CmdOpenSettings = 1000;
        public const int CmdTogglePause = 1001;
        public const int CmdClearDrifts = 1002;
        public const int CmdModeSnow = 1003;
        public const int CmdModeLights = 1004;
        public const int CmdModeBoth = 1007;
        public const int CmdPlaceIn = 1005;
        public const int CmdPlaceOn = 1006;
        public const int CmdStyleSoft = 1010;
        public const int CmdStylePixel = 1011;
        public const int CmdStyleCrystal = 1012;
        public const int CmdStylePowder = 1013;
        public const int CmdLangBase = 1100; // 1100..1111 (12 languages)
        public const int CmdToggleStartup = 1050;
        public const int CmdExit = 1099;

        private const uint TrayIconId = 1;

        private readonly IntPtr _ownerHwnd;
        private IntPtr _hIcon;
        private bool _added;
        private bool _disposed;

        public TrayManager(IntPtr ownerHwnd, AppLanguage initialLang)
        {
            _ownerHwnd = ownerHwnd;
            _hIcon = AppIcon.CreateSnowflakeIcon();
            AddOrUpdateIcon(false, initialLang);
        }

        public void AddOrUpdateIcon(bool paused, AppLanguage lang)
        {
            if (_ownerHwnd == IntPtr.Zero) return;

            LangStrings tr = Localization.Get(lang);
            NativeMethods.NOTIFYICONDATA nid = new NativeMethods.NOTIFYICONDATA();
            nid.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.NOTIFYICONDATA));
            nid.hWnd = _ownerHwnd;
            nid.uID = TrayIconId;
            nid.uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP;
            nid.uCallbackMessage = NativeMethods.WM_TRAYICON;
            nid.hIcon = _hIcon;
            nid.szTip = paused ? tr.TrayTipPaused : tr.TrayTipActive;

            if (!_added)
                _added = NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_ADD, ref nid);
            else
                NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_MODIFY, ref nid);
        }

        public void ReAddAfterExplorerRestart(bool paused, AppLanguage lang)
        {
            _added = false;
            AddOrUpdateIcon(paused, lang);
        }

        public void ShowContextMenu(AppConfig config, bool userPaused)
        {
            IntPtr hMenu = NativeMethods.CreatePopupMenu();
            if (hMenu == IntPtr.Zero) return;

            IntPtr hModeMenu = NativeMethods.CreatePopupMenu();
            IntPtr hPlaceMenu = NativeMethods.CreatePopupMenu();
            IntPtr hStyleMenu = NativeMethods.CreatePopupMenu();
            IntPtr hLangMenu = NativeMethods.CreatePopupMenu();
            LangStrings tr = Localization.Get(config.Language);

            try
            {
                AppendItem(hModeMenu, CmdModeSnow, tr.ModeSnow, config.Mode == EffectMode.Snow);
                AppendItem(hModeMenu, CmdModeLights, tr.ModeLights, config.Mode == EffectMode.Lights);
                AppendItem(hModeMenu, CmdModeBoth, tr.ModeBoth, config.Mode == EffectMode.Both);

                AppendItem(hPlaceMenu, CmdPlaceIn, tr.PlaceIn, config.Placement == SnowPlacement.InTaskbar);
                AppendItem(hPlaceMenu, CmdPlaceOn, tr.PlaceOn, config.Placement == SnowPlacement.OnTaskbar);

                AppendItem(hStyleMenu, CmdStyleSoft, tr.StyleSoft, config.Style == SnowStyle.Soft);
                AppendItem(hStyleMenu, CmdStylePixel, tr.StylePixel, config.Style == SnowStyle.Pixel);
                AppendItem(hStyleMenu, CmdStyleCrystal, tr.StyleCrystal, config.Style == SnowStyle.Crystal);
                AppendItem(hStyleMenu, CmdStylePowder, tr.StylePowder, config.Style == SnowStyle.Powder);

                for (int i = 0; i < 12; i++)
                {
                    AppLanguage lang = (AppLanguage)i;
                    LangStrings lt = Localization.Get(lang);
                    AppendItem(hLangMenu, CmdLangBase + i, Localization.ButtonCodes[i] + " - " + lt.NativeName, config.Language == lang);
                }

                AppendItem(hMenu, CmdOpenSettings, tr.TraySettings, false);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdTogglePause, userPaused ? tr.BtnResume : tr.BtnPause, false);
                AppendItem(hMenu, CmdClearDrifts, tr.BtnClear, false);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hModeMenu.ToInt64(), tr.TrayMode);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hPlaceMenu.ToInt64(), tr.TrayPlacement);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hStyleMenu.ToInt64(), tr.TrayStyle);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_POPUP, (UIntPtr)(ulong)hLangMenu.ToInt64(), tr.TrayLanguage);
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdToggleStartup, tr.OptStartup, AppConfig.IsStartupEnabled());
                NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);

                AppendItem(hMenu, CmdExit, tr.TrayExit, false);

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
