using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Manages a single click-through, per-pixel transparent layered overlay window
    /// bound to one Windows taskbar. Tracks dynamic taskbar resizing, Fall Height,
    /// IN-taskbar vs ON-taskbar placement, and maintains instant Z-order above the taskbar
    /// so clicking the taskbar never dims or hides the snow behind Windows 11 acrylic.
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
        private int _fallHeightPercent;
        private int _bufferWidth;
        private int _bufferHeight;
        private bool _visible;
        private bool _disposed;

        public IntPtr TaskbarHwnd { get { return _taskbarHwnd; } }
        public IntPtr OverlayHwnd { get { return _overlayHwnd; } }
        public bool IsVisible { get { return _visible; } }

        public TaskbarOverlay(IntPtr taskbarHwnd, string overlayClassName, IntPtr hInstance, AppConfig config, int seed)
        {
            _taskbarHwnd = taskbarHwnd;
            _placement = config.Placement;
            _fallHeightPercent = config.FallHeightPercent;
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
            bool geometryChanged = (_placement != config.Placement) || (_fallHeightPercent != config.FallHeightPercent);
            _placement = config.Placement;
            _fallHeightPercent = config.FallHeightPercent;
            _engine.Configure(config);

            if (geometryChanged)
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

        /// <summary>
        /// Immediately checks if Windows raised the taskbar above our overlay (e.g. on taskbar click
        /// or focus change) and restores our topmost Z-order on the spot so snow never grays out
        /// behind Windows 11's translucent acrylic taskbar or vanishes between ticks.
        /// </summary>
        public void EnsureAboveTaskbar()
        {
            if (_disposed || !_visible || _overlayHwnd == IntPtr.Zero || _taskbarHwnd == IntPtr.Zero)
                return;

            if (IsTaskbarAboveOverlay())
            {
                NativeMethods.SetWindowPos(
                    _overlayHwnd, NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSENDCHANGING);
            }
        }

        private bool IsTaskbarAboveOverlay()
        {
            // Walk windows strictly ABOVE our overlay in Z-order (GW_HWNDPREV).
            // Typically 0..6 topmost windows -> ~1-2 microseconds, zero allocations.
            IntPtr cur = NativeMethods.GetWindow(_overlayHwnd, NativeMethods.GW_HWNDPREV);
            int steps = 0;
            while (cur != IntPtr.Zero && steps < 64)
            {
                if (cur == _taskbarHwnd)
                    return true;
                cur = NativeMethods.GetWindow(cur, NativeMethods.GW_HWNDPREV);
                steps++;
            }
            return false;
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
            }
            else
            {
                // Instant per-frame Z-order guard: only calls SetWindowPos if taskbar actually jumped above us
                EnsureAboveTaskbar();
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
            NativeMethods.RECT targetRect = ComputeOverlayRect(tbRect, monRect, hasMonitor, _placement, _fallHeightPercent, out refTaskbarHeight);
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
            int fallHeightPercent,
            out int refTaskbarHeight)
        {
            bool isHorizontal = tbRect.Width >= tbRect.Height;
            if (!isHorizontal)
            {
                refTaskbarHeight = Math.Max(36, Math.Min(tbRect.Width, 96));
                return tbRect;
            }

            refTaskbarHeight = tbRect.Height;
            bool isTopEdge = hasMonitor && (tbRect.Top <= monRect.Top + 4);
            if (isTopEdge)
                return tbRect;

            int monH = hasMonitor ? Math.Max(200, monRect.Height) : 1080;

            if (placement == SnowPlacement.InTaskbar)
            {
                if (fallHeightPercent <= 0)
                    return tbRect;

                // Extend upward from bottom edge of taskbar by chosen percentage of screen height
                int desiredH = (int)Math.Round(monH * (fallHeightPercent / 100.0));
                if (desiredH < tbRect.Height) desiredH = tbRect.Height;

                NativeMethods.RECT ri = new NativeMethods.RECT();
                ri.Left = tbRect.Left;
                ri.Right = tbRect.Right;
                ri.Bottom = tbRect.Bottom;
                ri.Top = ri.Bottom - desiredH;
                if (hasMonitor && ri.Top < monRect.Top)
                    ri.Top = monRect.Top;
                return ri;
            }

            // SnowPlacement.OnTaskbar: snow falls onto the TOP edge of the taskbar
            int availableAbove = hasMonitor ? Math.Max(48, (tbRect.Top + 1) - monRect.Top) : 1000;
            int fallHeight;
            if (fallHeightPercent <= 0)
            {
                // Auto / compact low-CPU band directly above taskbar
                fallHeight = tbRect.Height * 2;
                if (fallHeight < 64) fallHeight = 64;
                if (fallHeight > 144) fallHeight = 144;
                if (fallHeight > availableAbove) fallHeight = availableAbove;
            }
            else
            {
                fallHeight = (int)Math.Round(availableAbove * (fallHeightPercent / 100.0));
                int minOnH = Math.Max(40, tbRect.Height);
                if (fallHeight < minOnH) fallHeight = minOnH;
                if (fallHeight > availableAbove) fallHeight = availableAbove;
            }

            NativeMethods.RECT r = new NativeMethods.RECT();
            r.Left = tbRect.Left;
            r.Right = tbRect.Right;
            r.Bottom = tbRect.Top + 1;
            r.Top = r.Bottom - fallHeight;
            if (hasMonitor && r.Top < monRect.Top)
                r.Top = monRect.Top;

            return r;
        }

        private void RecreateDibBuffer(int width, int height)
        {
            ReleaseGdiResources();
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
                return;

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
