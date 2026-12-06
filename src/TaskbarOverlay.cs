using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Manages a single click-through, per-pixel transparent layered overlay window
    /// bound to one Windows taskbar (primary Shell_TrayWnd or secondary Shell_SecondaryTrayWnd).
    /// Automatically adapts to dynamic taskbar size changes, DPI changes, auto-hide,
    /// and IN-taskbar vs ON-taskbar placement.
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

        private NativeMethods.RECT _lastTaskbarRect;
        private NativeMethods.RECT _lastOverlayRect;
        private SnowPlacement _placement;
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
            _placement = config.Placement;
            _engine = new SnowEngine(seed);
            _engine.Configure(config);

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
            bool placementChanged = (_placement != config.Placement);
            _placement = config.Placement;
            _engine.Configure(config);

            if (placementChanged)
                SyncBoundsAndBuffer(true);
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

            // Checked every tick (~1 us) so any dynamic taskbar resize, DPI change, or auto-hide is tracked instantly
            if (!SyncBoundsAndBuffer(false))
            {
                SetHidden();
                return;
            }

            bool cursorInside = false;
            float localCursorX = 0f;
            float localCursorY = 0f;
            if (mouseBreeze && hasCursor)
            {
                if (cursorPt.X >= _lastOverlayRect.Left && cursorPt.X < _lastOverlayRect.Right &&
                    cursorPt.Y >= _lastOverlayRect.Top && cursorPt.Y < _lastOverlayRect.Bottom)
                {
                    cursorInside = true;
                    localCursorX = cursorPt.X - _lastOverlayRect.Left;
                    localCursorY = cursorPt.Y - _lastOverlayRect.Top;
                }
            }

            _engine.Update(dt, mouseBreeze, cursorInside, localCursorX, localCursorY);
            _engine.Render(_dibBits);

            NativeMethods.POINT ptDst = new NativeMethods.POINT(_lastOverlayRect.Left, _lastOverlayRect.Top);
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
                    _lastOverlayRect.Left, _lastOverlayRect.Top, _bufferWidth, _bufferHeight,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                _visible = true;
                _zOrderTickCounter = 0;
            }
            else
            {
                _zOrderTickCounter++;
                if (_zOrderTickCounter >= 18)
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

            NativeMethods.RECT tbRect;
            if (!NativeMethods.GetWindowRect(_taskbarHwnd, out tbRect))
                return false;

            if (tbRect.Width <= 4 || tbRect.Height <= 4)
                return false;

            NativeMethods.RECT monRect = tbRect;
            bool hasMonitor = false;
            IntPtr hMon = NativeMethods.MonitorFromWindow(_taskbarHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (hMon != IntPtr.Zero)
            {
                NativeMethods.MONITORINFO mi = new NativeMethods.MONITORINFO();
                mi.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.MONITORINFO));
                if (NativeMethods.GetMonitorInfoW(hMon, ref mi))
                {
                    monRect = mi.rcMonitor;
                    hasMonitor = true;

                    // Detect auto-hidden taskbar slid off the monitor edge
                    int visLeft = Math.Max(tbRect.Left, monRect.Left);
                    int visTop = Math.Max(tbRect.Top, monRect.Top);
                    int visRight = Math.Min(tbRect.Right, monRect.Right);
                    int visBottom = Math.Min(tbRect.Bottom, monRect.Bottom);
                    if ((visRight - visLeft) <= 4 || (visBottom - visTop) <= 4)
                        return false;
                }
            }

            if (!force && tbRect.EqualsRect(_lastTaskbarRect) && _dibBits != IntPtr.Zero)
                return true;

            int refTaskbarHeight;
            NativeMethods.RECT targetRect = ComputeOverlayRect(tbRect, monRect, hasMonitor, _placement, out refTaskbarHeight);
            int w = targetRect.Width;
            int h = targetRect.Height;
            if (w <= 4 || h <= 4)
                return false;

            _lastTaskbarRect = tbRect;
            bool rectChanged = force || !targetRect.EqualsRect(_lastOverlayRect);
            _lastOverlayRect = targetRect;

            if (w != _bufferWidth || h != _bufferHeight || _dibBitmap == IntPtr.Zero)
            {
                RecreateDibBuffer(w, h);
                _engine.Resize(w, h, refTaskbarHeight);
            }
            else if (rectChanged)
            {
                _engine.Resize(w, h, refTaskbarHeight);
            }

            if (rectChanged && _visible)
            {
                NativeMethods.SetWindowPos(
                    _overlayHwnd, NativeMethods.HWND_TOPMOST,
                    targetRect.Left, targetRect.Top, w, h,
                    NativeMethods.SWP_NOACTIVATE);
            }

            return _dibBits != IntPtr.Zero;
        }

        private static NativeMethods.RECT ComputeOverlayRect(
            NativeMethods.RECT tbRect,
            NativeMethods.RECT monRect,
            bool hasMonitor,
            SnowPlacement placement,
            out int refTaskbarHeight)
        {
            bool isHorizontal = tbRect.Width >= tbRect.Height;
            if (!isHorizontal)
            {
                // Vertical left/right taskbar (Windows 10)
                refTaskbarHeight = Math.Max(36, Math.Min(tbRect.Width, 96));
                return tbRect;
            }

            refTaskbarHeight = tbRect.Height;

            if (placement == SnowPlacement.InTaskbar)
                return tbRect;

            // SnowPlacement.OnTaskbar: fall onto the TOP edge of a bottom taskbar
            bool isTopEdge = hasMonitor && (tbRect.Top <= monRect.Top + 4);
            if (isTopEdge)
            {
                // If taskbar is docked to top edge of screen, keep snow cleanly inside it
                return tbRect;
            }

            int fallHeight = tbRect.Height * 2;
            if (fallHeight < 64) fallHeight = 64;
            if (fallHeight > 144) fallHeight = 144;
            if (hasMonitor)
            {
                int maxAllowed = Math.Max(48, monRect.Height / 3);
                if (fallHeight > maxAllowed) fallHeight = maxAllowed;
            }

            NativeMethods.RECT r = new NativeMethods.RECT();
            r.Left = tbRect.Left;
            r.Right = tbRect.Right;
            // Overlap bottom 1px onto taskbar's upper border so snowdrifts rest seamlessly ON the taskbar
            r.Bottom = tbRect.Top + 1;
            r.Top = r.Bottom - fallHeight;
            if (hasMonitor && r.Top < monRect.Top)
                r.Top = monRect.Top;

            return r;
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
                bmi.bmiHeader.biHeight = -height;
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
