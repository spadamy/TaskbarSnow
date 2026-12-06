using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Manages a single click-through, per-pixel transparent layered overlay window
    /// bound to one Windows taskbar (primary Shell_TrayWnd or secondary Shell_SecondaryTrayWnd).
    /// </summary>
    internal sealed class TaskbarOverlay : IDisposable
    {
        private readonly IntPtr _taskbarHwnd;
        private readonly SnowEngine _engine;

        private IntPtr _overlayHwnd;
        private IntPtr _memDc;
        private IntPtr _dibBitmap;
        private IntPtr _oldBitmap;
        private IntPtr _dibBits;

        private NativeMethods.RECT _lastRect;
        private int _bufferWidth;
        private int _bufferHeight;
        private bool _visible;
        private int _zOrderTickCounter;
        private bool _disposed;

        public IntPtr TaskbarHwnd { get { return _taskbarHwnd; } }
        public IntPtr OverlayHwnd { get { return _overlayHwnd; } }
        public bool IsVisible { get { return _visible; } }

        public TaskbarOverlay(IntPtr taskbarHwnd, string overlayClassName, IntPtr hInstance, AppConfig config, int seed)
        {
            _taskbarHwnd = taskbarHwnd;
            _engine = new SnowEngine(seed);
            _engine.Configure(config.Intensity, config.DriftSize);

            uint exStyle =
                NativeMethods.WS_EX_LAYERED |
                NativeMethods.WS_EX_TRANSPARENT |
                NativeMethods.WS_EX_TOOLWINDOW |
                NativeMethods.WS_EX_NOACTIVATE |
                NativeMethods.WS_EX_TOPMOST;

            _overlayHwnd = NativeMethods.CreateWindowExW(
                exStyle,
                overlayClassName,
                "TaskbarSnowOverlay",
                NativeMethods.WS_POPUP,
                0, 0, 1, 1,
                IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);

            SyncBoundsAndBuffer(true);
        }

        public void ApplyConfig(AppConfig config)
        {
            _engine.Configure(config.Intensity, config.DriftSize);
        }

        public void ClearDrifts()
        {
            _engine.ClearDrifts();
        }

        public void SetHidden()
        {
            if (_visible && _overlayHwnd != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(_overlayHwnd, NativeMethods.SW_HIDE);
                _visible = false;
            }
        }

        public bool IsTaskbarStillValid()
        {
            return _taskbarHwnd != IntPtr.Zero && NativeMethods.IsWindow(_taskbarHwnd);
        }

        public void Tick(float dt, bool mouseBreeze, bool hasCursor, NativeMethods.POINT cursorPt, bool monitorBlocked)
        {
            if (_disposed || _overlayHwnd == IntPtr.Zero || !IsTaskbarStillValid())
                return;

            if (monitorBlocked)
            {
                SetHidden();
                return;
            }

            if (!SyncBoundsAndBuffer(false))
            {
                // Taskbar is auto-hidden or collapsed
                SetHidden();
                return;
            }

            bool cursorInside = false;
            float localCursorX = 0f;
            float localCursorY = 0f;
            if (mouseBreeze && hasCursor)
            {
                if (cursorPt.X >= _lastRect.Left && cursorPt.X < _lastRect.Right &&
                    cursorPt.Y >= _lastRect.Top && cursorPt.Y < _lastRect.Bottom)
                {
                    cursorInside = true;
                    localCursorX = cursorPt.X - _lastRect.Left;
                    localCursorY = cursorPt.Y - _lastRect.Top;
                }
            }

            _engine.Update(dt, mouseBreeze, cursorInside, localCursorX, localCursorY);
            _engine.Render(_dibBits);

            // Push premultiplied ARGB DIB to layered window
            NativeMethods.POINT ptDst = new NativeMethods.POINT(_lastRect.Left, _lastRect.Top);
            NativeMethods.SIZE size = new NativeMethods.SIZE(_bufferWidth, _bufferHeight);
            NativeMethods.POINT ptSrc = new NativeMethods.POINT(0, 0);
            NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
            blend.BlendOp = NativeMethods.AC_SRC_OVER;
            blend.BlendFlags = 0;
            blend.SourceConstantAlpha = 255;
            blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

            NativeMethods.UpdateLayeredWindow(
                _overlayHwnd, IntPtr.Zero, ref ptDst, ref size,
                _memDc, ref ptSrc, 0, ref blend, NativeMethods.ULW_ALPHA);

            if (!_visible)
            {
                NativeMethods.SetWindowPos(
                    _overlayHwnd, NativeMethods.HWND_TOPMOST,
                    _lastRect.Left, _lastRect.Top, _bufferWidth, _bufferHeight,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                _visible = true;
                _zOrderTickCounter = 0;
            }
            else
            {
                // Periodically re-assert topmost above taskbar (e.g., after Start menu / taskbar click)
                _zOrderTickCounter++;
                if (_zOrderTickCounter >= 18) // roughly every ~0.6s at 30 FPS
                {
                    _zOrderTickCounter = 0;
                    NativeMethods.SetWindowPos(
                        _overlayHwnd, NativeMethods.HWND_TOPMOST,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
            }
        }

        private bool SyncBoundsAndBuffer(bool force)
        {
            if (!NativeMethods.IsWindowVisible(_taskbarHwnd))
                return false;

            NativeMethods.RECT rect;
            if (!NativeMethods.GetWindowRect(_taskbarHwnd, out rect))
                return false;

            int w = rect.Width;
            int h = rect.Height;
            if (w <= 4 || h <= 4)
                return false;

            // Detect auto-hidden taskbar slid off the monitor edge
            IntPtr hMon = NativeMethods.MonitorFromWindow(_taskbarHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (hMon != IntPtr.Zero)
            {
                NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
                mi.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
                if (NativeMethods.GetMonitorInfoW(hMon, ref mi))
                {
                    int visLeft = Math.Max(rect.Left, mi.rcMonitor.Left);
                    int visTop = Math.Max(rect.Top, mi.rcMonitor.Top);
                    int visRight = Math.Min(rect.Right, mi.rcMonitor.Right);
                    int visBottom = Math.Min(rect.Bottom, mi.rcMonitor.Bottom);
                    if ((visRight - visLeft) <= 4 || (visBottom - visTop) <= 4)
                        return false;
                }
            }

            if (force || !rect.EqualsRect(_lastRect))
            {
                _lastRect = rect;
                if (w != _bufferWidth || h != _bufferHeight || _dibBitmap == IntPtr.Zero)
                {
                    RecreateDibBuffer(w, h);
                    _engine.Resize(w, h);
                }

                if (_visible)
                {
                    NativeMethods.SetWindowPos(
                        _overlayHwnd, NativeMethods.HWND_TOPMOST,
                        rect.Left, rect.Top, w, h,
                        NativeMethods.SWP_NOACTIVATE);
                }
            }

            return _dibBits != IntPtr.Zero;
        }

        private void RecreateDibBuffer(int width, int height)
        {
            ReleaseGdiResources();

            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            try
            {
                _memDc = NativeMethods.CreateCompatibleDC(screenDc);
                if (_memDc == IntPtr.Zero) return;

                NativeMethods.BITMAPINFO bmi = new NativeMethods.BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = width;
                bmi.bmiHeader.biHeight = -height; // negative = top-down DIB
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = NativeMethods.BI_RGB;

                IntPtr bits;
                _dibBitmap = NativeMethods.CreateDIBSection(
                    screenDc, ref bmi, NativeMethods.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);

                if (_dibBitmap != IntPtr.Zero && bits != IntPtr.Zero)
                {
                    _oldBitmap = NativeMethods.SelectObject(_memDc, _dibBitmap);
                    _dibBits = bits;
                    _bufferWidth = width;
                    _bufferHeight = height;
                }
            }
            finally
            {
                if (screenDc != IntPtr.Zero)
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private void ReleaseGdiResources()
        {
            if (_memDc != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(_memDc, _oldBitmap);
                    _oldBitmap = IntPtr.Zero;
                }
                NativeMethods.DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }
            if (_dibBitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(_dibBitmap);
                _dibBitmap = IntPtr.Zero;
            }
            _dibBits = IntPtr.Zero;
            _bufferWidth = 0;
            _bufferHeight = 0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            ReleaseGdiResources();
            if (_overlayHwnd != IntPtr.Zero)
            {
                NativeMethods.DestroyWindow(_overlayHwnd);
                _overlayHwnd = IntPtr.Zero;
            }
        }
    }
}
