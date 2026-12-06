using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace TaskbarSnow
{
    internal sealed class TaskbarSnowApp : IDisposable
    {
        private const string ControllerClassName = "TaskbarSnow_ControllerWnd";
        private const string OverlayClassName = "TaskbarSnow_OverlayWnd";

        private static readonly IntPtr FrameTimerId = new IntPtr(1);
        private static readonly IntPtr HousekeepTimerId = new IntPtr(2);

        private readonly IntPtr _hInstance;
        private readonly NativeMethods.WndProcDelegate _controllerWndProc;
        private readonly NativeMethods.WndProcDelegate _overlayWndProc;
        private readonly NativeMethods.WinEventDelegate _winEventProc;
        private readonly AppConfig _config;
        private readonly List<TaskbarOverlay> _overlays = new List<TaskbarOverlay>();
        private readonly StringBuilder _classNameBuf = new StringBuilder(128);

        private IntPtr _controllerHwnd;
        private IntPtr _winEventHook;
        private TrayManager _tray;
        private SettingsWindow _settingsWindow;
        private uint _wmTaskbarCreated;
        private uint _wmShowSettings;

        private long _qpcFreq;
        private long _lastQpc;
        private uint _activeFrameMs;
        private bool _userPaused;
        private bool _sessionLocked;
        private bool _systemSuspended;
        private bool _onBattery;
        private int _overlaySeed = 1337;
        private bool _disposed;

        [STAThread]
        private static int Main(string[] args)
        {
            EnableDpiAwareness();

            bool openSettings = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--settings", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(args[i], "/settings", StringComparison.OrdinalIgnoreCase))
                        openSettings = true;
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\TaskbarSnow_SingleInstance_v1", out createdNew))
            {
                if (!createdNew)
                {
                    // If user launches TaskbarSnow.exe again while already running, open its Settings window!
                    IntPtr existing = NativeMethods.FindWindowW(ControllerClassName, "TaskbarSnowController");
                    if (existing != IntPtr.Zero)
                    {
                        uint msgShow = NativeMethods.RegisterWindowMessageW("TaskbarSnow_ShowSettings");
                        if (msgShow != 0)
                            PostShowSettings(existing, msgShow);
                    }
                    return 0;
                }

                using (TaskbarSnowApp app = new TaskbarSnowApp())
                {
                    if (!app.Initialize())
                        return 1;

                    if (openSettings)
                        app.OpenSettings();

                    app.RunMessageLoop();
                }
            }
            return 0;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static void PostShowSettings(IntPtr hwnd, uint msg)
        {
            PostMessageW(hwnd, msg, IntPtr.Zero, IntPtr.Zero);
        }

        private static void EnableDpiAwareness()
        {
            try
            {
                if (!NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                    NativeMethods.SetProcessDPIAware();
            }
            catch
            {
                try { NativeMethods.SetProcessDPIAware(); } catch { }
            }
        }

        private TaskbarSnowApp()
        {
            _hInstance = NativeMethods.GetModuleHandleW(null);
            _config = AppConfig.Load();
            _controllerWndProc = ControllerWndProc;
            _overlayWndProc = OverlayWndProc;
            _winEventProc = OnSystemWinEvent;
            NativeMethods.QueryPerformanceFrequency(out _qpcFreq);
            if (_qpcFreq <= 0) _qpcFreq = 10000000;
            NativeMethods.QueryPerformanceCounter(out _lastQpc);
        }

        private bool Initialize()
        {
            _wmTaskbarCreated = NativeMethods.RegisterWindowMessageW("TaskbarCreated");
            _wmShowSettings = NativeMethods.RegisterWindowMessageW("TaskbarSnow_ShowSettings");

            if (!RegisterWindowClass(ControllerClassName, _controllerWndProc))
                return false;
            if (!RegisterWindowClass(OverlayClassName, _overlayWndProc))
                return false;

            _controllerHwnd = NativeMethods.CreateWindowExW(
                NativeMethods.WS_EX_TOOLWINDOW,
                ControllerClassName,
                "TaskbarSnowController",
                NativeMethods.WS_POPUP,
                0, 0, 0, 0,
                IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);

            if (_controllerHwnd == IntPtr.Zero)
                return false;

            NativeMethods.WTSRegisterSessionNotification(_controllerHwnd, NativeMethods.NOTIFY_FOR_THIS_SESSION);

            // Lightweight out-of-context WinEventHook: immediately keeps snow overlay above taskbar
            // whenever user clicks the taskbar, switches focus, or opens/closes popups (0% idle CPU)
            _winEventHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_CAPTUREEND,
                IntPtr.Zero,
                _winEventProc,
                0, 0,
                NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);

            _tray = new TrayManager(_controllerHwnd, _config.Language);
            _settingsWindow = new SettingsWindow(
                _hInstance,
                _config,
                OnConfigChangedLive,
                ClearAllDrifts,
                TogglePause,
                delegate { return _userPaused; });

            CheckBatteryStatus();
            RefreshTaskbarOverlays();
            UpdateFrameTimer();

            NativeMethods.SetTimer(_controllerHwnd, HousekeepTimerId, 2000, IntPtr.Zero);
            return true;
        }

        private bool RegisterWindowClass(string className, NativeMethods.WndProcDelegate wndProc)
        {
            NativeMethods.WNDCLASSEX wc = new NativeMethods.WNDCLASSEX();
            wc.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.WNDCLASSEX));
            wc.lpfnWndProc = wndProc;
            wc.hInstance = _hInstance;
            wc.lpszClassName = className;
            return NativeMethods.RegisterClassExW(ref wc) != 0;
        }

        private void RunMessageLoop()
        {
            NativeMethods.MSG msg;
            while (NativeMethods.GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                NativeMethods.TranslateMessage(ref msg);
                NativeMethods.DispatchMessageW(ref msg);
            }
        }

        private void OpenSettings()
        {
            if (_settingsWindow != null)
                _settingsWindow.ShowAndFocus();
        }

        private void OnConfigChangedLive()
        {
            RefreshTaskbarOverlays();
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].ApplyConfig(_config);
            if (_tray != null)
                _tray.AddOrUpdateIcon(_userPaused, _config.Language);
            UpdateFrameTimer();
        }

        private void ClearAllDrifts()
        {
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].ClearDrifts();
        }

        private void OnSystemWinEvent(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (IsEffectivelyPaused()) return;
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].EnsureAboveTaskbar();
        }

        private IntPtr OverlayWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == NativeMethods.WM_NCHITTEST)
                return NativeMethods.HTTRANSPARENT;
            if (msg == NativeMethods.WM_MOUSEACTIVATE)
                return NativeMethods.MA_NOACTIVATE;
            return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private IntPtr ControllerWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (_wmTaskbarCreated != 0 && msg == _wmTaskbarCreated)
            {
                if (_tray != null) _tray.ReAddAfterExplorerRestart(_userPaused, _config.Language);
                RefreshTaskbarOverlays();
                return IntPtr.Zero;
            }

            if (_wmShowSettings != 0 && msg == _wmShowSettings)
            {
                OpenSettings();
                return IntPtr.Zero;
            }

            switch (msg)
            {
                case NativeMethods.WM_TIMER:
                    if (wParam == FrameTimerId)
                    {
                        OnFrameTick();
                        return IntPtr.Zero;
                    }
                    if (wParam == HousekeepTimerId)
                    {
                        OnHousekeepTick();
                        return IntPtr.Zero;
                    }
                    break;

                case NativeMethods.WM_TRAYICON:
                    uint trayEvent = (uint)(lParam.ToInt64() & 0xFFFF);
                    if (trayEvent == NativeMethods.WM_RBUTTONUP || trayEvent == NativeMethods.WM_CONTEXTMENU)
                    {
                        if (_tray != null) _tray.ShowContextMenu(_config, _userPaused);
                        return IntPtr.Zero;
                    }
                    if (trayEvent == NativeMethods.WM_LBUTTONUP || trayEvent == NativeMethods.WM_LBUTTONDBLCLK)
                    {
                        OpenSettings();
                        return IntPtr.Zero;
                    }
                    break;

                case NativeMethods.WM_COMMAND:
                    int cmdId = (int)(wParam.ToInt64() & 0xFFFF);
                    HandleMenuCommand(cmdId);
                    return IntPtr.Zero;

                case NativeMethods.WM_DISPLAYCHANGE:
                case NativeMethods.WM_SETTINGCHANGE:
                case NativeMethods.WM_DPICHANGED:
                    RefreshTaskbarOverlays();
                    break;

                case NativeMethods.WM_WTSSESSION_CHANGE:
                    int wtsCode = wParam.ToInt32();
                    if (wtsCode == NativeMethods.WTS_SESSION_LOCK)
                    {
                        _sessionLocked = true;
                        HideAllOverlays();
                        UpdateFrameTimer();
                    }
                    else if (wtsCode == NativeMethods.WTS_SESSION_UNLOCK)
                    {
                        _sessionLocked = false;
                        NativeMethods.QueryPerformanceCounter(out _lastQpc);
                        UpdateFrameTimer();
                    }
                    break;

                case NativeMethods.WM_POWERBROADCAST:
                    int pbt = wParam.ToInt32();
                    if (pbt == NativeMethods.PBT_APMSUSPEND)
                    {
                        _systemSuspended = true;
                        HideAllOverlays();
                        UpdateFrameTimer();
                    }
                    else if (pbt == NativeMethods.PBT_APMRESUMEAUTOMATIC)
                    {
                        _systemSuspended = false;
                        NativeMethods.QueryPerformanceCounter(out _lastQpc);
                        RefreshTaskbarOverlays();
                        UpdateFrameTimer();
                    }
                    break;

                case NativeMethods.WM_CLOSE:
                    NativeMethods.DestroyWindow(hWnd);
                    return IntPtr.Zero;

                case NativeMethods.WM_DESTROY:
                    NativeMethods.PostQuitMessage(0);
                    return IntPtr.Zero;
            }

            return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void HandleMenuCommand(int cmdId)
        {
            if (cmdId >= TrayManager.CmdLangBase && cmdId < TrayManager.CmdLangBase + 12)
            {
                _config.Language = (AppLanguage)(cmdId - TrayManager.CmdLangBase);
                _config.Save();
                OnConfigChangedLive();
                if (_settingsWindow != null) _settingsWindow.RefreshIfVisible();
                return;
            }

            switch (cmdId)
            {
                case TrayManager.CmdOpenSettings:
                    OpenSettings();
                    break;

                case TrayManager.CmdTogglePause:
                    TogglePause();
                    break;

                case TrayManager.CmdClearDrifts:
                    ClearAllDrifts();
                    break;

                case TrayManager.CmdModeSnow:
                    SetMode(EffectMode.Snow);
                    break;
                case TrayManager.CmdModeLights:
                    SetMode(EffectMode.Lights);
                    break;
                case TrayManager.CmdModeBoth:
                    SetMode(EffectMode.Both);
                    break;

                case TrayManager.CmdPlaceIn:
                    _config.Placement = SnowPlacement.InTaskbar;
                    _config.Save();
                    OnConfigChangedLive();
                    if (_settingsWindow != null) _settingsWindow.RefreshIfVisible();
                    break;

                case TrayManager.CmdPlaceOn:
                    _config.Placement = SnowPlacement.OnTaskbar;
                    _config.Save();
                    OnConfigChangedLive();
                    if (_settingsWindow != null) _settingsWindow.RefreshIfVisible();
                    break;

                case TrayManager.CmdStyleSoft:
                    SetStyle(SnowStyle.Soft);
                    break;
                case TrayManager.CmdStylePixel:
                    SetStyle(SnowStyle.Pixel);
                    break;
                case TrayManager.CmdStyleCrystal:
                    SetStyle(SnowStyle.Crystal);
                    break;
                case TrayManager.CmdStylePowder:
                    SetStyle(SnowStyle.Powder);
                    break;

                case TrayManager.CmdToggleStartup:
                    AppConfig.SetStartupEnabled(!AppConfig.IsStartupEnabled());
                    if (_settingsWindow != null) _settingsWindow.RefreshIfVisible();
                    break;

                case TrayManager.CmdExit:
                    NativeMethods.DestroyWindow(_controllerHwnd);
                    break;
            }
        }

        private void SetMode(EffectMode mode)
        {
            _config.Mode = mode;
            _config.Save();
            OnConfigChangedLive();
            if (_settingsWindow != null) _settingsWindow.RefreshIfVisible();
        }

        private void SetStyle(SnowStyle style)
        {
            _config.Style = style;
            _config.Save();
            OnConfigChangedLive();
            if (_settingsWindow != null) _settingsWindow.RefreshIfVisible();
        }

        private void TogglePause()
        {
            _userPaused = !_userPaused;
            if (_userPaused)
                HideAllOverlays();
            else
                NativeMethods.QueryPerformanceCounter(out _lastQpc);

            if (_tray != null)
                _tray.AddOrUpdateIcon(_userPaused, _config.Language);
            if (_settingsWindow != null)
                _settingsWindow.RefreshIfVisible();

            UpdateFrameTimer();
        }

        private bool IsEffectivelyPaused()
        {
            return _userPaused || _sessionLocked || _systemSuspended;
        }

        private void UpdateFrameTimer()
        {
            if (_controllerHwnd == IntPtr.Zero) return;

            if (IsEffectivelyPaused())
            {
                if (_activeFrameMs != 0)
                {
                    NativeMethods.KillTimer(_controllerHwnd, FrameTimerId);
                    _activeFrameMs = 0;
                }
                return;
            }

            int effectiveFps = _config.TargetFps;
            if (_config.EcoOnBattery && _onBattery && effectiveFps > 20)
                effectiveFps = 20;

            uint intervalMs = (uint)Math.Max(8, (int)Math.Round(1000.0 / Math.Max(10, effectiveFps)));
            if (intervalMs != _activeFrameMs)
            {
                NativeMethods.SetTimer(_controllerHwnd, FrameTimerId, intervalMs, IntPtr.Zero);
                _activeFrameMs = intervalMs;
            }
        }

        private void OnHousekeepTick()
        {
            CheckBatteryStatus();
            UpdateFrameTimer();
            RefreshTaskbarOverlays();
        }

        private void CheckBatteryStatus()
        {
            NativeMethods.SYSTEM_POWER_STATUS sps;
            if (NativeMethods.GetSystemPowerStatus(out sps))
                _onBattery = (sps.ACLineStatus == NativeMethods.ACLINE_OFFLINE);
            else
                _onBattery = false;
        }

        private void OnFrameTick()
        {
            if (IsEffectivelyPaused() || _overlays.Count == 0)
                return;

            long now;
            NativeMethods.QueryPerformanceCounter(out now);
            float dt = (float)(now - _lastQpc) / (float)_qpcFreq;
            _lastQpc = now;

            IntPtr fullscreenMonitor = IntPtr.Zero;
            bool globalFullscreenBlock = false;
            if (_config.PauseOnFullscreen)
                DetectFullscreenState(out globalFullscreenBlock, out fullscreenMonitor);

            NativeMethods.POINT cursorPt = new NativeMethods.POINT();
            bool hasCursor = _config.MouseBreeze && NativeMethods.GetCursorPos(out cursorPt);

            for (int i = 0; i < _overlays.Count; i++)
            {
                TaskbarOverlay ov = _overlays[i];
                bool blocked = globalFullscreenBlock;
                if (!blocked && fullscreenMonitor != IntPtr.Zero)
                {
                    IntPtr tbMon = NativeMethods.MonitorFromWindow(ov.TaskbarHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
                    if (tbMon == fullscreenMonitor)
                        blocked = true;
                }

                ov.Tick(dt, _config.MouseBreeze, hasCursor, cursorPt, blocked);
            }
        }

        private void DetectFullscreenState(out bool globalBlock, out IntPtr fullscreenMonitor)
        {
            globalBlock = false;
            fullscreenMonitor = IntPtr.Zero;

            int quns;
            if (NativeMethods.SHQueryUserNotificationState(out quns) == 0)
            {
                if (quns == NativeMethods.QUNS_RUNNING_D3D_FULL_SCREEN ||
                    quns == NativeMethods.QUNS_PRESENTATION_MODE)
                {
                    globalBlock = true;
                    return;
                }
            }

            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;

            _classNameBuf.Length = 0;
            int len = NativeMethods.GetClassNameW(fg, _classNameBuf, _classNameBuf.Capacity);
            if (len > 0)
            {
                string cls = _classNameBuf.ToString();
                if (cls == "Progman" || cls == "WorkerW" ||
                    cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
                    cls == "Windows.UI.Core.CoreWindow" ||
                    cls == "Xaml_WindowedPopupClass" ||
                    cls == "TopLevelWindowForOverflowXamlIsland" ||
                    cls == "TaskListThumbnailWnd" ||
                    cls == "NotifyIconOverflowWindow" ||
                    cls == "TaskbarSnow_RawSettingsWnd")
                    return;
            }

            NativeMethods.RECT fgRect;
            if (!NativeMethods.GetWindowRect(fg, out fgRect))
                return;

            IntPtr hMon = NativeMethods.MonitorFromWindow(fg, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (hMon == IntPtr.Zero) return;

            NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
            mi.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
            if (NativeMethods.GetMonitorInfoW(hMon, ref mi))
            {
                if (fgRect.Left <= mi.rcMonitor.Left &&
                    fgRect.Top <= mi.rcMonitor.Top &&
                    fgRect.Right >= mi.rcMonitor.Right &&
                    fgRect.Bottom >= mi.rcMonitor.Bottom)
                {
                    fullscreenMonitor = hMon;
                }
            }
        }

        private void RefreshTaskbarOverlays()
        {
            List<IntPtr> currentTaskbars = FindTaskbars(_config.MultiMonitor);

            for (int i = _overlays.Count - 1; i >= 0; i--)
            {
                TaskbarOverlay ov = _overlays[i];
                if (!ov.IsTaskbarStillValid() || !currentTaskbars.Contains(ov.TaskbarHwnd))
                {
                    ov.Dispose();
                    _overlays.RemoveAt(i);
                }
            }

            for (int i = 0; i < currentTaskbars.Count; i++)
            {
                IntPtr tbHwnd = currentTaskbars[i];
                bool exists = false;
                for (int j = 0; j < _overlays.Count; j++)
                {
                    if (_overlays[j].TaskbarHwnd == tbHwnd)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    _overlaySeed = unchecked(_overlaySeed * 1664525 + 1013904223);
                    TaskbarOverlay ov = new TaskbarOverlay(tbHwnd, OverlayClassName, _hInstance, _config, _overlaySeed);
                    _overlays.Add(ov);
                }
            }
        }

        private List<IntPtr> FindTaskbars(bool includeSecondary)
        {
            List<IntPtr> list = new List<IntPtr>(2);
            IntPtr primary = NativeMethods.FindWindowW("Shell_TrayWnd", null);
            if (primary != IntPtr.Zero)
                list.Add(primary);

            if (includeSecondary)
            {
                NativeMethods.EnumWindows(delegate (IntPtr hWnd, IntPtr lParam)
                {
                    _classNameBuf.Length = 0;
                    if (NativeMethods.GetClassNameW(hWnd, _classNameBuf, _classNameBuf.Capacity) > 0)
                    {
                        if (_classNameBuf.ToString() == "Shell_SecondaryTrayWnd")
                            list.Add(hWnd);
                    }
                    return true;
                }, IntPtr.Zero);
            }

            return list;
        }

        private void HideAllOverlays()
        {
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].SetHidden();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_winEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_winEventHook);
                _winEventHook = IntPtr.Zero;
            }

            if (_controllerHwnd != IntPtr.Zero)
            {
                NativeMethods.KillTimer(_controllerHwnd, FrameTimerId);
                NativeMethods.KillTimer(_controllerHwnd, HousekeepTimerId);
                NativeMethods.WTSUnRegisterSessionNotification(_controllerHwnd);
            }

            if (_settingsWindow != null)
            {
                _settingsWindow.Dispose();
                _settingsWindow = null;
            }

            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].Dispose();
            _overlays.Clear();

            if (_tray != null)
            {
                _tray.Dispose();
                _tray = null;
            }
        }
    }
}
