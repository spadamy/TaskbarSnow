using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Manages click-through, per-pixel transparent layered overlays for one Windows taskbar:
    /// 1) Dynamic snow &amp; snowdrift overlay (_overlayHwnd)
    /// 2) Static zero-CPU-per-frame frozen-glass frost overlay (_frostHwnd) strictly on the taskbar
    /// </summary>
    internal sealed class TaskbarOverlay : IDisposable
    {
        private readonly IntPtr _taskbarHwnd;
        private readonly string _overlayClassName;
        private readonly IntPtr _hInstance;
        private readonly int _frostSeed;
        private readonly SnowEngine _engine;
        private readonly LightsEngine _lights;

        // Snow overlay resources
        private IntPtr _overlayHwnd;
        private IntPtr _memDc;
        private IntPtr _dibBitmap;
        private IntPtr _oldBitmap;
        private IntPtr _dibBits;

        // Static frost overlay resources (rendered only on resize / frost slider change -> 0% animation CPU!)
        private IntPtr _frostHwnd;
        private IntPtr _frostMemDc;
        private IntPtr _frostDibBitmap;
        private IntPtr _frostOldBitmap;
        private IntPtr _frostDibBits;
        private int _frostBufW;
        private int _frostBufH;
        private int _frostRenderedLevel = -1;
        private bool _frostVisible;

        private NativeMethods.RECT _lastTaskbarRect;
        private NativeMethods.RECT _lastOverlayRect;
        private EffectMode _mode;
        private SnowPlacement _placement;
        private int _fallHeightPercent;
        private int _frostLevel;
        private int _lightsTopY;
        private int _snowLandingY;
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
            _overlayClassName = overlayClassName;
            _hInstance = hInstance;
            _frostSeed = seed ^ 0x1A2B3C4D;
            _mode = config.Mode;
            _placement = config.Placement;
            _fallHeightPercent = config.FallHeightPercent;
            _frostLevel = config.FrostLevel;
            _engine = new SnowEngine(seed);
            _engine.Configure(config);
            _lights.Configure(config);
            _lights = new LightsEngine(seed);
            _lights.Configure(config);

            _overlayHwnd = CreateLayeredClickThroughWindow("TaskbarSnowOverlay");
            SyncBoundsAndBuffer(true);
        }

        private IntPtr CreateLayeredClickThroughWindow(string title)
        {
            uint exStyle =
                NativeMethods.WS_EX_LAYERED |
                NativeMethods.WS_EX_TRANSPARENT |
                NativeMethods.WS_EX_TOOLWINDOW |
                NativeMethods.WS_EX_NOACTIVATE |
                NativeMethods.WS_EX_TOPMOST;

            return NativeMethods.CreateWindowExW(
                exStyle,
                _overlayClassName,
                title,
                NativeMethods.WS_POPUP,
                0, 0, 1, 1,
                IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);
        }

        public void ApplyConfig(AppConfig config)
        {
            bool geometryChanged = (_mode != config.Mode) ||
                                   (_placement != config.Placement) ||
                                   (_fallHeightPercent != config.FallHeightPercent);
            bool frostChanged = (_frostLevel != config.FrostLevel);

            _mode = config.Mode;
            _placement = config.Placement;
            _fallHeightPercent = config.FallHeightPercent;
            _frostLevel = config.FrostLevel;
            _engine.Configure(config);
            _lights.Configure(config);

            if (geometryChanged)
                SyncBoundsAndBuffer(true);
            else if (frostChanged)
                SyncFrostOverlay(true);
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
            HideFrostWindow();
        }

        private void HideFrostWindow()
        {
            if (_frostVisible && _frostHwnd != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(_frostHwnd, NativeMethods.SW_HIDE);
                _frostVisible = false;
            }
        }

        public bool IsTaskbarStillValid()
        {
            return _taskbarHwnd != IntPtr.Zero && NativeMethods.IsWindow(_taskbarHwnd);
        }

        public void EnsureAboveTaskbar()
        {
            if (_disposed || _taskbarHwnd == IntPtr.Zero)
                return;

            bool needRaise = false;
            if (_visible && _overlayHwnd != IntPtr.Zero && IsWindowAbove(_taskbarHwnd, _overlayHwnd))
                needRaise = true;
            if (_frostVisible && _frostHwnd != IntPtr.Zero && IsWindowAbove(_taskbarHwnd, _frostHwnd))
                needRaise = true;

            if (needRaise)
            {
                // Keep exact Z-order stack: Taskbar -> Frost -> Snow
                if (_frostVisible && _frostHwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowPos(
                        _frostHwnd, NativeMethods.HWND_TOPMOST,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSENDCHANGING);
                }
                if (_visible && _overlayHwnd != IntPtr.Zero)
                {
                    NativeMethods.SetWindowPos(
                        _overlayHwnd, NativeMethods.HWND_TOPMOST,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSENDCHANGING);
                }
            }
        }

        private static bool IsWindowAbove(IntPtr candidateAbove, IntPtr targetBelow)
        {
            IntPtr cur = NativeMethods.GetWindow(targetBelow, NativeMethods.GW_HWNDPREV);
            int steps = 0;
            while (cur != IntPtr.Zero && steps < 64)
            {
                if (cur == candidateAbove)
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

            if (_frostLevel > 0 && !_frostVisible)
                SyncFrostOverlay(false);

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

            if (_mode == EffectMode.Snow)
            {
                _engine.Update(dt, mouseBreeze, cursorInside, localCursorX, localCursorY);
                _engine.Render(_dibBits);
            }
            else if (_mode == EffectMode.Lights)
            {
                ClearFullDibBuffer(_dibBits, _bufferWidth, _bufferHeight);
                _lights.Update(dt, mouseBreeze, cursorInside, localCursorX, localCursorY);
                _lights.Render(_dibBits, _bufferWidth, _bufferHeight);
            }
            else // EffectMode.Both
            {
                int lightsBandBottom = Math.Min(_bufferHeight, _lightsTopY + Math.Max(36, _lastTaskbarRect.Height));
                _engine.Update(dt, mouseBreeze, cursorInside, localCursorX, localCursorY);
                _engine.Render(_dibBits, Math.Max(0, _lightsTopY - 16), lightsBandBottom);
                _lights.Update(dt, mouseBreeze, cursorInside, localCursorX, localCursorY);
                _lights.Render(_dibBits, _bufferWidth, _bufferHeight);
            }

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
            int snowLandingY;
            int lightsTopY;
            NativeMethods.RECT targetRect = ComputeOverlayRect(
                tbRect, monRect, hasMonitor, _mode, _placement, _fallHeightPercent,
                out refTaskbarHeight, out snowLandingY, out lightsTopY);
            int w = targetRect.Width;
            int h = targetRect.Height;
            if (w <= 4 || h <= 4)
                return false;

            bool taskbarChanged = force || !tbRect.EqualsRect(_lastTaskbarRect);
            _lastTaskbarRect = tbRect;
            bool rectChanged = force || !targetRect.EqualsRect(_lastOverlayRect) || snowLandingY != _snowLandingY || lightsTopY != _lightsTopY;
            _lastOverlayRect = targetRect;
            _snowLandingY = snowLandingY;
            _lightsTopY = lightsTopY;

            if (w != _bufferWidth || h != _bufferHeight || _dibBitmap == IntPtr.Zero)
            {
                RecreateDibBuffer(w, h);
                _engine.Resize(w, h, refTaskbarHeight, snowLandingY);
                _lights.Resize(w, h, lightsTopY, refTaskbarHeight);
            }
            else if (rectChanged)
            {
                _engine.Resize(w, h, refTaskbarHeight, snowLandingY);
                _lights.Resize(w, h, lightsTopY, refTaskbarHeight);
            }

            if (rectChanged && _visible)
            {
                NativeMethods.SetWindowPos(
                    _overlayHwnd, NativeMethods.HWND_TOPMOST,
                    targetRect.Left, targetRect.Top, w, h,
                    NativeMethods.SWP_NOACTIVATE);
            }

            if (taskbarChanged)
                SyncFrostOverlay(true);

            return _dibBits != IntPtr.Zero;
        }

        private void SyncFrostOverlay(bool forceRedraw)
        {
            if (_frostLevel <= 0)
            {
                HideFrostWindow();
                ReleaseFrostGdiResources();
                _frostRenderedLevel = -1;
                return;
            }

            int fw = _lastTaskbarRect.Width;
            int fh = _lastTaskbarRect.Height;
            if (fw <= 4 || fh <= 4 || fw > 16384 || fh > 16384)
            {
                HideFrostWindow();
                return;
            }

            if (_frostHwnd == IntPtr.Zero)
                _frostHwnd = CreateLayeredClickThroughWindow("TaskbarSnowFrost");
            if (_frostHwnd == IntPtr.Zero)
                return;

            bool needRedraw = forceRedraw || _frostRenderedLevel != _frostLevel || fw != _frostBufW || fh != _frostBufH || _frostDibBits == IntPtr.Zero;
            if (needRedraw)
            {
                if (fw != _frostBufW || fh != _frostBufH || _frostDibBitmap == IntPtr.Zero)
                    RecreateFrostDibBuffer(fw, fh);

                if (_frostDibBits == IntPtr.Zero)
                    return;

                FrostRenderer.RenderFrost(_frostDibBits, fw, fh, _frostLevel, _frostSeed);
                _frostRenderedLevel = _frostLevel;
            }

            NativeMethods.POINT ptDst = new NativeMethods.POINT(_lastTaskbarRect.Left, _lastTaskbarRect.Top);
            NativeMethods.SIZE size = new NativeMethods.SIZE(fw, fh);
            NativeMethods.POINT ptSrc = new NativeMethods.POINT(0, 0);
            NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
            blend.BlendOp = NativeMethods.AC_SRC_OVER;
            blend.BlendFlags = 0;
            blend.SourceConstantAlpha = 255;
            blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

            NativeMethods.UpdateLayeredWindow(
                _frostHwnd, IntPtr.Zero, ref ptDst, ref size,
                _frostMemDc, ref ptSrc, 0, ref blend, NativeMethods.ULW_ALPHA);

            if (!_frostVisible)
            {
                NativeMethods.SetWindowPos(
                    _frostHwnd, NativeMethods.HWND_TOPMOST,
                    _lastTaskbarRect.Left, _lastTaskbarRect.Top, fw, fh,
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
                _frostVisible = true;
            }

            // Ensure snow overlay stays above the frost layer
            if (_visible && _overlayHwnd != IntPtr.Zero)
            {
                NativeMethods.SetWindowPos(
                    _overlayHwnd, NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOSENDCHANGING);
            }
        }

        private static unsafe void ClearFullDibBuffer(IntPtr dibBitsPtr, int w, int h)
        {
            if (dibBitsPtr == IntPtr.Zero || w <= 0 || h <= 0) return;
            uint* pixels = (uint*)dibBitsPtr;
            int total = w * h;
            ulong* p64 = (ulong*)pixels;
            int c64 = total >> 1;
            for (int i = 0; i < c64; i++)
                p64[i] = 0UL;
            if ((total & 1) != 0)
                pixels[total - 1] = 0U;
        }

        private static NativeMethods.RECT ComputeOverlayRect(
            NativeMethods.RECT tbRect,
            NativeMethods.RECT monRect,
            bool hasMonitor,
            EffectMode mode,
            SnowPlacement placement,
            int fallHeightPercent,
            out int refTaskbarHeight,
            out int snowLandingY,
            out int lightsTopY)
        {
            bool isHorizontal = tbRect.Width >= tbRect.Height;
            if (!isHorizontal)
            {
                refTaskbarHeight = Math.Max(36, Math.Min(tbRect.Width, 96));
                snowLandingY = tbRect.Height - 1;
                lightsTopY = 0;
                return tbRect;
            }

            refTaskbarHeight = tbRect.Height;

            // Lights-only mode: stays strictly on the taskbar itself (tiny ultra-fast buffer!)
            if (mode == EffectMode.Lights)
            {
                snowLandingY = tbRect.Height - 1;
                lightsTopY = 0;
                return tbRect;
            }

            bool isTopEdge = hasMonitor && (tbRect.Top <= monRect.Top + 4);
            if (isTopEdge)
            {
                snowLandingY = tbRect.Height - 1;
                lightsTopY = 0;
                return tbRect;
            }

            int monH = hasMonitor ? Math.Max(200, monRect.Height) : 1080;

            if (placement == SnowPlacement.InTaskbar)
            {
                if (fallHeightPercent <= 0)
                {
                    snowLandingY = tbRect.Height - 1;
                    lightsTopY = 0;
                    return tbRect;
                }

                int desiredH = (int)Math.Round(monH * (fallHeightPercent / 100.0));
                if (desiredH < tbRect.Height) desiredH = tbRect.Height;

                NativeMethods.RECT ri = new NativeMethods.RECT();
                ri.Left = tbRect.Left;
                ri.Right = tbRect.Right;
                ri.Bottom = tbRect.Bottom;
                ri.Top = ri.Bottom - desiredH;
                if (hasMonitor && ri.Top < monRect.Top)
                    ri.Top = monRect.Top;

                snowLandingY = ri.Height - 1;
                lightsTopY = Math.Max(0, tbRect.Top - ri.Top);
                return ri;
            }

            // SnowPlacement.OnTaskbar
            int availableAbove = hasMonitor ? Math.Max(48, (tbRect.Top + 1) - monRect.Top) : 1000;
            int fallHeight;
            if (fallHeightPercent <= 0)
            {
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
            r.Top = (tbRect.Top + 1) - fallHeight;
            if (hasMonitor && r.Top < monRect.Top)
                r.Top = monRect.Top;

            if (mode == EffectMode.Both)
            {
                // Extend bottom onto taskbar so lights drape cleanly along taskbar's top edge
                // while snow still lands right ON TOP of the taskbar at snowLandingY!
                r.Bottom = tbRect.Bottom;
                snowLandingY = Math.Max(8, (tbRect.Top + 1) - r.Top - 1);
                lightsTopY = Math.Max(0, tbRect.Top - r.Top);
            }
            else
            {
                r.Bottom = tbRect.Top + 1;
                snowLandingY = r.Height - 1;
                lightsTopY = 0;
            }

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

                NativeMethods.BITMAPINFO bmi = MakeBmi(width, height);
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

        private void RecreateFrostDibBuffer(int width, int height)
        {
            ReleaseFrostGdiResources();
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
                return;

            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            try
            {
                _frostMemDc = NativeMethods.CreateCompatibleDC(screenDc);
                if (_frostMemDc == IntPtr.Zero) return;

                NativeMethods.BITMAPINFO bmi = MakeBmi(width, height);
                IntPtr bits;
                _frostDibBitmap = NativeMethods.CreateDIBSection(
                    screenDc, ref bmi, NativeMethods.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);

                if (_frostDibBitmap != IntPtr.Zero && bits != IntPtr.Zero)
                {
                    _frostOldBitmap = NativeMethods.SelectObject(_frostMemDc, _frostDibBitmap);
                    _frostDibBits = bits;
                    _frostBufW = width;
                    _frostBufH = height;
                }
            }
            finally
            {
                if (screenDc != IntPtr.Zero)
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private static NativeMethods.BITMAPINFO MakeBmi(int width, int height)
        {
            NativeMethods.BITMAPINFO bmi = new NativeMethods.BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER));
            bmi.bmiHeader.biWidth = width;
            bmi.bmiHeader.biHeight = -height;
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = NativeMethods.BI_RGB;
            return bmi;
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

        private void ReleaseFrostGdiResources()
        {
            if (_frostMemDc != IntPtr.Zero)
            {
                if (_frostOldBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(_frostMemDc, _frostOldBitmap);
                    _frostOldBitmap = IntPtr.Zero;
                }
                NativeMethods.DeleteDC(_frostMemDc);
                _frostMemDc = IntPtr.Zero;
            }
            if (_frostDibBitmap != IntPtr.Zero)
            {
                NativeMethods.DeleteObject(_frostDibBitmap);
                _frostDibBitmap = IntPtr.Zero;
            }
            _frostDibBits = IntPtr.Zero;
            _frostBufW = 0;
            _frostBufH = 0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            ReleaseGdiResources();
            ReleaseFrostGdiResources();

            if (_overlayHwnd != IntPtr.Zero)
            {
                NativeMethods.DestroyWindow(_overlayHwnd);
                _overlayHwnd = IntPtr.Zero;
            }
            if (_frostHwnd != IntPtr.Zero)
            {
                NativeMethods.DestroyWindow(_frostHwnd);
                _frostHwnd = IntPtr.Zero;
            }
        }
    }
}
