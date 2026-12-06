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
        private readonly AppConfig _config;
        private readonly List<TaskbarOverlay> _overlays = new List<TaskbarOverlay>();
        private readonly StringBuilder _classNameBuf = new StringBuilder(128);

        private IntPtr _controllerHwnd;
        private TrayManager _tray;
        private uint _wmTaskbarCreated;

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

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\TaskbarSnow_SingleInstance_v1", out createdNew))
            {
                if (!createdNew)
                    return 0;

                using (TaskbarSnowApp app = new TaskbarSnowApp())
                {
                    if (!app.Initialize())
                        return 1;

                    app.RunMessageLoop();
                }
            }
            return 0;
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
            NativeMethods.QueryPerformanceFrequency(out _qpcFreq);
            if (_qpcFreq <= 0) _qpcFreq = 10000000;
            NativeMethods.QueryPerformanceCounter(out _lastQpc);
        }

        private bool Initialize()
        {
            _wmTaskbarCreated = NativeMethods.RegisterWindowMessageW("TaskbarCreated");

            if (!RegisterWindowClass(ControllerClassName, _controllerWndProc))
                return false;
            if (!RegisterWindowClass(OverlayClassName, _overlayWndProc))
                return false;

            // Hidden top-level message window (receives WM_DISPLAYCHANGE, WM_POWERBROADCAST, WTS session notifications, tray events)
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

            _tray = new TrayManager(_controllerHwnd);
            CheckBatteryStatus();
            RefreshTaskbarOverlays();
            UpdateFrameTimer();

            // Low-frequency housekeeping timer (every 2 seconds): detects new/removed monitors, explorer restarts, power changes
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

        private IntPtr OverlayWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private IntPtr ControllerWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (_wmTaskbarCreated != 0 && msg == _wmTaskbarCreated)
            {
                if (_tray != null) _tray.ReAddAfterExplorerRestart(_userPaused);
                RefreshTaskbarOverlays();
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
                    if (trayEvent == NativeMethods.WM_LBUTTONDBLCLK)
                    {
                        TogglePause();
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
            switch (cmdId)
            {
                case TrayManager.CmdTogglePause:
                    TogglePause();
                    break;

                case TrayManager.CmdClearDrifts:
                    for (int i = 0; i < _overlays.Count; i++)
                        _overlays[i].ClearDrifts();
                    break;

                case TrayManager.CmdIntensityLight:
                    SetIntensity(SnowIntensity.Light);
                    break;
                case TrayManager.CmdIntensityNormal:
                    SetIntensity(SnowIntensity.Normal);
                    break;
                case TrayManager.CmdIntensityBlizzard:
                    SetIntensity(SnowIntensity.Blizzard);
                    break;

                case TrayManager.CmdDriftTiny:
                    SetDriftSize(DriftSize.Tiny);
                    break;
                case TrayManager.CmdDriftSmall:
                    SetDriftSize(DriftSize.Small);
                    break;
                case TrayManager.CmdDriftMedium:
                    SetDriftSize(DriftSize.Medium);
                    break;

                case TrayManager.CmdFps20:
                    _config.TargetFps = 20;
                    _config.Save();
                    UpdateFrameTimer();
                    break;
                case TrayManager.CmdFps30:
                    _config.TargetFps = 30;
                    _config.Save();
                    UpdateFrameTimer();
                    break;

                case TrayManager.CmdToggleMouseBreeze:
                    _config.MouseBreeze = !_config.MouseBreeze;
                    _config.Save();
                    break;

                case TrayManager.CmdToggleFullscreenPause:
                    _config.PauseOnFullscreen = !_config.PauseOnFullscreen;
                    _config.Save();
                    break;

                case TrayManager.CmdToggleMultiMonitor:
                    _config.MultiMonitor = !_config.MultiMonitor;
                    _config.Save();
                    RefreshTaskbarOverlays();
                    break;

                case TrayManager.CmdToggleStartup:
                    AppConfig.SetStartupEnabled(!AppConfig.IsStartupEnabled());
                    break;

                case TrayManager.CmdExit:
                    NativeMethods.DestroyWindow(_controllerHwnd);
                    break;
            }
        }

        private void TogglePause()
        {
            _userPaused = !_userPaused;
            if (_userPaused)
                HideAllOverlays();
            else
                NativeMethods.QueryPerformanceCounter(out _lastQpc);

            if (_tray != null)
                _tray.AddOrUpdateIcon(_userPaused);

            UpdateFrameTimer();
        }

        private void SetIntensity(SnowIntensity intensity)
        {
            _config.Intensity = intensity;
            _config.Save();
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].ApplyConfig(_config);
        }

        private void SetDriftSize(DriftSize driftSize)
        {
            _config.DriftSize = driftSize;
            _config.Save();
            for (int i = 0; i < _overlays.Count; i++)
                _overlays[i].ApplyConfig(_config);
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

            // Automatically step down to 20 FPS on battery for extra power savings
            int effectiveFps = _config.TargetFps;
            if (_onBattery && effectiveFps > 20)
                effectiveFps = 20;

            uint intervalMs = (uint)(1000 / Math.Max(15, effectiveFps));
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

            // Check fullscreen pause state once per tick (very cheap)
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

            // Ignore desktop & shell windows
            _classNameBuf.Length = 0;
            int len = NativeMethods.GetClassNameW(fg, _classNameBuf, _classNameBuf.Capacity);
            if (len > 0)
            {
                string cls = _classNameBuf.ToString();
                if (cls == "Progman" || cls == "WorkerW" ||
                    cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
                    cls == "Windows.UI.Core.CoreWindow")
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

            // Remove overlays whose taskbar no longer exists or is no longer enabled
            for (int i = _overlays.Count - 1; i >= 0; i--)
            {
                TaskbarOverlay ov = _overlays[i];
                if (!ov.IsTaskbarStillValid() || !currentTaskbars.Contains(ov.TaskbarHwnd))
                {
                    ov.Dispose();
                    _overlays.RemoveAt(i);
                }
            }

            // Create overlays for newly discovered taskbars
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

            if (_controllerHwnd != IntPtr.Zero)
            {
                NativeMethods.KillTimer(_controllerHwnd, FrameTimerId);
                NativeMethods.KillTimer(_controllerHwnd, HousekeepTimerId);
                NativeMethods.WTSUnRegisterSessionNotification(_controllerHwnd);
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
