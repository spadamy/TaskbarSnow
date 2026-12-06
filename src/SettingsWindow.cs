using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Raw, sharp-edged native Win32 settings window with zero rounded corners
    /// (explicitly disables Windows 11 DWM corner rounding) and zero UI framework dependencies.
    /// </summary>
    internal sealed class SettingsWindow : IDisposable
    {
        private const string WindowClassName = "TaskbarSnow_RawSettingsWnd";
        private const int BaseClientWidth = 440;
        private const int BaseClientHeight = 528;

        // Raw monochrome palette (COLORREF = 0x00BBGGRR)
        private const uint ColBg = 0x00121212;
        private const uint ColPanel = 0x001A1A1A;
        private const uint ColBorder = 0x003A3A3A;
        private const uint ColBorderHi = 0x00787878;
        private const uint ColBtnIdle = 0x001F1F1F;
        private const uint ColBtnHover = 0x002E2E2E;
        private const uint ColBtnActive = 0x00ECECEC;
        private const uint ColTextMain = 0x00F0F0F0;
        private const uint ColTextDim = 0x00969696;
        private const uint ColTextDark = 0x00101010;
        private const uint ColTrackBg = 0x000D0D0D;
        private const uint ColTrackFill = 0x00D8D8D8;
        private const uint ColThumb = 0x00FFFFFF;

        private const int DragNone = 0;
        private const int DragDrift = 1;
        private const int DragFps = 2;

        private readonly IntPtr _hInstance;
        private readonly AppConfig _config;
        private readonly NativeMethods.WndProcDelegate _wndProc;
        private readonly Action _onConfigChanged;
        private readonly Action _onClearDrifts;
        private readonly Action _onTogglePause;
        private readonly Func<bool> _getPausedState;

        private IntPtr _hwnd;
        private IntPtr _hFontTitle;
        private IntPtr _hFontLabel;
        private IntPtr _hFontBody;
        private IntPtr _hCursorArrow;
        private IntPtr _hCursorHand;

        private float _dpiScale = 1.0f;
        private int _hoverId = -1;
        private int _dragSlider = DragNone;
        private bool _trackingLeave;
        private bool _classRegistered;
        private bool _disposed;

        // Hit-test rectangles (recomputed on layout)
        private struct ControlRect
        {
            public int Id;
            public NativeMethods.RECT Rect;
        }

        private readonly ControlRect[] _hitRects = new ControlRect[24];
        private int _hitCount;
        private NativeMethods.RECT _rcDriftSlider;
        private NativeMethods.RECT _rcFpsSlider;

        // Control IDs
        private const int IdPlaceIn = 1;
        private const int IdPlaceOn = 2;
        private const int IdStyleSoft = 10;
        private const int IdStylePixel = 11;
        private const int IdStyleCrystal = 12;
        private const int IdStylePowder = 13;
        private const int IdIntLight = 20;
        private const int IdIntNormal = 21;
        private const int IdIntHeavy = 22;
        private const int IdIntBlizzard = 23;
        private const int IdDriftSlider = 30;
        private const int IdFpsSlider = 31;
        private const int IdChkBreeze = 40;
        private const int IdChkFullscreen = 41;
        private const int IdChkMultiMon = 42;
        private const int IdChkEcoBattery = 43;
        private const int IdChkStartup = 44;
        private const int IdBtnClear = 50;
        private const int IdBtnPause = 51;
        private const int IdBtnClose = 52;

        public IntPtr Handle { get { return _hwnd; } }

        public SettingsWindow(
            IntPtr hInstance,
            AppConfig config,
            Action onConfigChanged,
            Action onClearDrifts,
            Action onTogglePause,
            Func<bool> getPausedState)
        {
            _hInstance = hInstance;
            _config = config;
            _onConfigChanged = onConfigChanged;
            _onClearDrifts = onClearDrifts;
            _onTogglePause = onTogglePause;
            _getPausedState = getPausedState;
            _wndProc = WndProc;
            _hCursorArrow = NativeMethods.LoadCursorW(IntPtr.Zero, NativeMethods.IDC_ARROW);
            _hCursorHand = NativeMethods.LoadCursorW(IntPtr.Zero, NativeMethods.IDC_HAND);
        }

        public void ShowAndFocus()
        {
            if (_hwnd == IntPtr.Zero)
                CreateSettingsWindow();

            if (_hwnd == IntPtr.Zero)
                return;

            NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNORMAL);
            NativeMethods.SetForegroundWindow(_hwnd);
            Invalidate();
        }

        public void RefreshIfVisible()
        {
            if (_hwnd != IntPtr.Zero && NativeMethods.IsWindowVisible(_hwnd))
                Invalidate();
        }

        private void CreateSettingsWindow()
        {
            if (!_classRegistered)
            {
                NativeMethods.WNDCLASSEX wc = new NativeMethods.WNDCLASSEX();
                wc.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.WNDCLASSEX));
                wc.style = NativeMethods.CS_HREDRAW | NativeMethods.CS_VREDRAW;
                wc.lpfnWndProc = _wndProc;
                wc.hInstance = _hInstance;
                wc.hCursor = _hCursorArrow;
                wc.lpszClassName = WindowClassName;
                wc.hIcon = AppIcon.CreateSnowflakeIcon();
                wc.hIconSm = wc.hIcon;
                NativeMethods.RegisterClassExW(ref wc);
                _classRegistered = true;
            }

            uint style = NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU | NativeMethods.WS_MINIMIZEBOX | NativeMethods.WS_BORDER;
            uint exStyle = 0;

            // Create initially hidden to query per-monitor DPI and apply sharp Win11 DWM attributes
            _hwnd = NativeMethods.CreateWindowExW(
                exStyle,
                WindowClassName,
                "TASKBARSNOW // USTAWIENIA",
                style,
                0, 0, BaseClientWidth, BaseClientHeight,
                IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);

            if (_hwnd == IntPtr.Zero)
                return;

            ApplyRawWindowChrome(_hwnd);
            UpdateDpiAndWindowSize(true);
        }

        private static void ApplyRawWindowChrome(IntPtr hwnd)
        {
            try
            {
                // Explicitly disable Windows 11 rounded window corners!
                int cornerPref = NativeMethods.DWMWCP_DONOTROUND;
                NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, 4);

                int dark = 1;
                NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);

                int captionCol = unchecked((int)0x00101010);
                NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_CAPTION_COLOR, ref captionCol, 4);

                int borderCol = unchecked((int)0x00484848);
                NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_BORDER_COLOR, ref borderCol, 4);

                int textCol = unchecked((int)0x00F0F0F0);
                NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_TEXT_COLOR, ref textCol, 4);
            }
            catch
            {
                // Older Windows 10 builds ignore newer DWM attributes safely
            }
        }

        private void UpdateDpiAndWindowSize(bool centerOnScreen)
        {
            uint dpi = 96;
            try
            {
                uint d = NativeMethods.GetDpiForWindow(_hwnd);
                if (d >= 72 && d <= 480) dpi = d;
            }
            catch { }

            _dpiScale = dpi / 96.0f;
            RecreateFonts();

            int cw = S(BaseClientWidth);
            int ch = S(BaseClientHeight);

            NativeMethods.RECT rc = new NativeMethods.RECT();
            rc.Left = 0;
            rc.Top = 0;
            rc.Right = cw;
            rc.Bottom = ch;

            uint style = NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU | NativeMethods.WS_MINIMIZEBOX | NativeMethods.WS_BORDER;
            NativeMethods.AdjustWindowRectEx(ref rc, style, false, 0);

            int winW = rc.Width;
            int winH = rc.Height;

            if (centerOnScreen)
            {
                int scrW = NativeMethods.GetSystemMetrics(0);
                int scrH = NativeMethods.GetSystemMetrics(1);
                int x = Math.Max(20, (scrW - winW) / 2);
                int y = Math.Max(20, (scrH - winH) / 2);
                NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, x, y, winW, winH, NativeMethods.SWP_NOZORDER);
            }
            else
            {
                NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, winW, winH, NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOZORDER);
            }
        }

        private void RecreateFonts()
        {
            DeleteFonts();
            _hFontTitle = CreateRawFont(-S(13), 700, "Consolas");
            _hFontLabel = CreateRawFont(-S(11), 700, "Consolas");
            _hFontBody = CreateRawFont(-S(12), 400, "Consolas");
        }

        private static IntPtr CreateRawFont(int height, int weight, string face)
        {
            return NativeMethods.CreateFontW(
                height, 0, 0, 0, weight,
                0, 0, 0, 238, // EASTEUROPE_CHARSET for crisp Polish diacritics
                0, 0, 5, 0, face);
        }

        private void DeleteFonts()
        {
            if (_hFontTitle != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontTitle); _hFontTitle = IntPtr.Zero; }
            if (_hFontLabel != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontLabel); _hFontLabel = IntPtr.Zero; }
            if (_hFontBody != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontBody); _hFontBody = IntPtr.Zero; }
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        private void Invalidate()
        {
            if (_hwnd != IntPtr.Zero)
                NativeMethods.InvalidateRect(_hwnd, IntPtr.Zero, false);
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case NativeMethods.WM_ERASEBKGND:
                    return new IntPtr(1);

                case NativeMethods.WM_PAINT:
                    OnPaint(hWnd);
                    return IntPtr.Zero;

                case NativeMethods.WM_MOUSEMOVE:
                    OnMouseMove(GetLoWord(lParam), GetHiWord(lParam));
                    return IntPtr.Zero;

                case NativeMethods.WM_MOUSELEAVE:
                    _trackingLeave = false;
                    if (_hoverId != -1)
                    {
                        _hoverId = -1;
                        Invalidate();
                    }
                    return IntPtr.Zero;

                case NativeMethods.WM_LBUTTONDOWN:
                    OnMouseDown(GetLoWord(lParam), GetHiWord(lParam));
                    return IntPtr.Zero;

                case NativeMethods.WM_LBUTTONUP:
                    if (_dragSlider != DragNone)
                    {
                        _dragSlider = DragNone;
                        NativeMethods.ReleaseCapture();
                    }
                    return IntPtr.Zero;

                case NativeMethods.WM_SETCURSOR:
                    if ((lParam.ToInt64() & 0xFFFF) == 1) // HTCLIENT
                    {
                        NativeMethods.SetCursor(_hoverId != -1 || _dragSlider != DragNone ? _hCursorHand : _hCursorArrow);
                        return new IntPtr(1);
                    }
                    break;

                case NativeMethods.WM_KEYDOWN:
                    if (wParam.ToInt32() == NativeMethods.VK_ESCAPE)
                    {
                        NativeMethods.ShowWindow(hWnd, NativeMethods.SW_HIDE);
                        return IntPtr.Zero;
                    }
                    break;

                case NativeMethods.WM_DPICHANGED:
                    UpdateDpiAndWindowSize(false);
                    Invalidate();
                    return IntPtr.Zero;

                case NativeMethods.WM_CLOSE:
                    // Hide settings instead of exiting the snow daemon
                    NativeMethods.ShowWindow(hWnd, NativeMethods.SW_HIDE);
                    return IntPtr.Zero;
            }

            return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void OnMouseMove(int x, int y)
        {
            if (!_trackingLeave && _hwnd != IntPtr.Zero)
            {
                NativeMethods.TRACKMOUSEEVENT tme = new NativeMethods.TRACKMOUSEEVENT();
                tme.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.TRACKMOUSEEVENT));
                tme.dwFlags = NativeMethods.TME_LEAVE;
                tme.hwndTrack = _hwnd;
                NativeMethods.TrackMouseEvent(ref tme);
                _trackingLeave = true;
            }

            if (_dragSlider == DragDrift)
            {
                ApplyDriftSliderFromX(x);
                return;
            }
            if (_dragSlider == DragFps)
            {
                ApplyFpsSliderFromX(x);
                return;
            }

            int hit = HitTest(x, y);
            if (hit != _hoverId)
            {
                _hoverId = hit;
                Invalidate();
            }
        }

        private void OnMouseDown(int x, int y)
        {
            int hit = HitTest(x, y);
            if (hit == -1) return;

            switch (hit)
            {
                case IdPlaceIn:
                    _config.Placement = SnowPlacement.InTaskbar;
                    NotifyChanged();
                    break;
                case IdPlaceOn:
                    _config.Placement = SnowPlacement.OnTaskbar;
                    NotifyChanged();
                    break;

                case IdStyleSoft:
                    _config.Style = SnowStyle.Soft;
                    NotifyChanged();
                    break;
                case IdStylePixel:
                    _config.Style = SnowStyle.Pixel;
                    NotifyChanged();
                    break;
                case IdStyleCrystal:
                    _config.Style = SnowStyle.Crystal;
                    NotifyChanged();
                    break;
                case IdStylePowder:
                    _config.Style = SnowStyle.Powder;
                    NotifyChanged();
                    break;

                case IdIntLight:
                    _config.Intensity = SnowIntensity.Light;
                    NotifyChanged();
                    break;
                case IdIntNormal:
                    _config.Intensity = SnowIntensity.Normal;
                    NotifyChanged();
                    break;
                case IdIntHeavy:
                    _config.Intensity = SnowIntensity.Heavy;
                    NotifyChanged();
                    break;
                case IdIntBlizzard:
                    _config.Intensity = SnowIntensity.Blizzard;
                    NotifyChanged();
                    break;

                case IdDriftSlider:
                    _dragSlider = DragDrift;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyDriftSliderFromX(x);
                    break;

                case IdFpsSlider:
                    _dragSlider = DragFps;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyFpsSliderFromX(x);
                    break;

                case IdChkBreeze:
                    _config.MouseBreeze = !_config.MouseBreeze;
                    NotifyChanged();
                    break;
                case IdChkFullscreen:
                    _config.PauseOnFullscreen = !_config.PauseOnFullscreen;
                    NotifyChanged();
                    break;
                case IdChkMultiMon:
                    _config.MultiMonitor = !_config.MultiMonitor;
                    NotifyChanged();
                    break;
                case IdChkEcoBattery:
                    _config.EcoOnBattery = !_config.EcoOnBattery;
                    NotifyChanged();
                    break;
                case IdChkStartup:
                    AppConfig.SetStartupEnabled(!AppConfig.IsStartupEnabled());
                    Invalidate();
                    break;

                case IdBtnClear:
                    if (_onClearDrifts != null) _onClearDrifts();
                    break;
                case IdBtnPause:
                    if (_onTogglePause != null) _onTogglePause();
                    Invalidate();
                    break;
                case IdBtnClose:
                    NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_HIDE);
                    break;
            }
        }

        private void ApplyDriftSliderFromX(int x)
        {
            int w = Math.Max(1, _rcDriftSlider.Width);
            float t = (x - _rcDriftSlider.Left) / (float)w;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            int val = (int)Math.Round(t * 20.0f) * 5; // crisp 5% increments (0..100%)
            if (val != _config.DriftThickness)
            {
                _config.DriftThickness = val;
                NotifyChanged();
            }
        }

        private void ApplyFpsSliderFromX(int x)
        {
            int w = Math.Max(1, _rcFpsSlider.Width);
            float t = (x - _rcFpsSlider.Left) / (float)w;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            // 15..60 FPS in clean steps of 5 (15, 20, 25, 30, 35, 40, 45, 50, 55, 60)
            int val = 15 + (int)Math.Round(t * 9.0f) * 5;
            if (val < 15) val = 15;
            else if (val > 60) val = 60;

            if (val != _config.TargetFps)
            {
                _config.TargetFps = val;
                NotifyChanged();
            }
        }

        private void NotifyChanged()
        {
            _config.Save();
            if (_onConfigChanged != null)
                _onConfigChanged();
            Invalidate();
        }

        private int HitTest(int x, int y)
        {
            for (int i = 0; i < _hitCount; i++)
            {
                NativeMethods.RECT r = _hitRects[i].Rect;
                if (x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom)
                    return _hitRects[i].Id;
            }
            return -1;
        }

        private void AddHitRect(int id, NativeMethods.RECT r)
        {
            if (_hitCount < _hitRects.Length)
            {
                _hitRects[_hitCount].Id = id;
                _hitRects[_hitCount].Rect = r;
                _hitCount++;
            }
        }

        private void OnPaint(IntPtr hWnd)
        {
            NativeMethods.PAINTSTRUCT ps;
            IntPtr hdc = NativeMethods.BeginPaint(hWnd, out ps);
            if (hdc == IntPtr.Zero) return;

            NativeMethods.RECT client;
            NativeMethods.GetClientRect(hWnd, out client);
            int w = client.Width;
            int h = client.Height;

            IntPtr memDc = NativeMethods.CreateCompatibleDC(hdc);
            IntPtr bmp = NativeMethods.CreateCompatibleBitmap(hdc, Math.Max(1, w), Math.Max(1, h));
            IntPtr oldBmp = NativeMethods.SelectObject(memDc, bmp);

            try
            {
                RenderRawUi(memDc, w, h);
                NativeMethods.BitBlt(hdc, 0, 0, w, h, memDc, 0, 0, NativeMethods.SRCCOPY);
            }
            finally
            {
                NativeMethods.SelectObject(memDc, oldBmp);
                NativeMethods.DeleteObject(bmp);
                NativeMethods.DeleteDC(memDc);
                NativeMethods.EndPaint(hWnd, ref ps);
            }
        }

        /// <summary>
        /// Renders the complete raw sharp-edged UI onto the given HDC (also callable for preview capture).
        /// </summary>
        internal void RenderRawUi(IntPtr dc, int w, int h)
        {
            if (_hFontTitle == IntPtr.Zero)
                RecreateFonts();

            _hitCount = 0;
            NativeMethods.SetBkMode(dc, NativeMethods.TRANSPARENT);

            // Background fill
            FillBox(dc, MakeRect(0, 0, w, h), ColBg);

            int pad = S(16);
            int contentW = w - pad * 2;
            int y = S(14);

            // Top raw header bar
            NativeMethods.RECT rcHdr = MakeRect(pad, y, contentW, S(26));
            FillBox(dc, rcHdr, ColPanel);
            FrameBox(dc, rcHdr, ColBorder);
            DrawTextStr(dc, _hFontTitle, "TASKBARSNOW // KONFIGURACJA", MakeRect(rcHdr.Left + S(8), rcHdr.Top, contentW - S(64), rcHdr.Height), ColTextMain, NativeMethods.DT_LEFT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE);
            DrawTextStr(dc, _hFontLabel, "RAW UI", MakeRect(rcHdr.Right - S(62), rcHdr.Top, S(54), rcHdr.Height), ColTextDim, NativeMethods.DT_RIGHT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE);
            y += S(38);

            // 1. Placement: W PASKU vs NA PASKU
            DrawSectionLabel(dc, pad, y, contentW, "01 / POŁOŻENIE ŚNIEGU",
                _config.Placement == SnowPlacement.OnTaskbar ? "PADA NA GÓRNĄ KRAWĘDŹ" : "PADA WEWNĄTRZ PASKA");
            y += S(18);
            DrawSegmentedRow(dc, pad, y, contentW, S(30),
                new string[] { "W PASKU", "NA PASKU" },
                new int[] { IdPlaceIn, IdPlaceOn },
                _config.Placement == SnowPlacement.InTaskbar ? 0 : 1);
            y += S(42);

            // 2. Snow Style
            DrawSectionLabel(dc, pad, y, contentW, "02 / STYL ŚNIEGU", _config.Style.ToString().ToUpperInvariant());
            y += S(18);
            DrawSegmentedRow(dc, pad, y, contentW, S(30),
                new string[] { "MIĘKKI", "PIKSEL", "KRYSZTAŁ", "PYŁEK" },
                new int[] { IdStyleSoft, IdStylePixel, IdStyleCrystal, IdStylePowder },
                (int)_config.Style);
            y += S(42);

            // 3. Snow Intensity
            DrawSectionLabel(dc, pad, y, contentW, "03 / INTENSYWNOŚĆ OPADÓW", _config.Intensity.ToString().ToUpperInvariant());
            y += S(18);
            DrawSegmentedRow(dc, pad, y, contentW, S(30),
                new string[] { "LEKKI", "NORMALNY", "GĘSTY", "ZAMIEĆ" },
                new int[] { IdIntLight, IdIntNormal, IdIntHeavy, IdIntBlizzard },
                (int)_config.Intensity);
            y += S(44);

            // 4. Drift Thickness Slider (0..100%)
            string driftTag = _config.DriftThickness == 0 ? "0% [WYŁ.]" : (_config.DriftThickness + "%");
            DrawSectionLabel(dc, pad, y, contentW, "04 / GRUBOŚĆ ZASP", driftTag);
            y += S(18);
            _rcDriftSlider = MakeRect(pad, y, contentW, S(24));
            DrawRawSlider(dc, _rcDriftSlider, IdDriftSlider, _config.DriftThickness / 100.0f);
            y += S(38);

            // 5. Smoothness / FPS Slider (15..60 FPS)
            string fpsMode = _config.TargetFps <= 20 ? "ECO" : (_config.TargetFps <= 35 ? "ZBALANS." : "PŁYNNY");
            DrawSectionLabel(dc, pad, y, contentW, "05 / PŁYNNOŚĆ (FPS)", _config.TargetFps + " FPS [" + fpsMode + "]");
            y += S(18);
            _rcFpsSlider = MakeRect(pad, y, contentW, S(24));
            DrawRawSlider(dc, _rcFpsSlider, IdFpsSlider, (_config.TargetFps - 15.0f) / 45.0f);
            y += S(40);

            // 6. Options panel (sharp square checkboxes)
            DrawSectionLabel(dc, pad, y, contentW, "06 / OPCJE SYSTEMOWE", "");
            y += S(18);
            int optH = S(96);
            NativeMethods.RECT rcOpt = MakeRect(pad, y, contentW, optH);
            FillBox(dc, rcOpt, ColPanel);
            FrameBox(dc, rcOpt, ColBorder);

            int colW = (contentW - S(20)) / 2;
            int col1X = pad + S(10);
            int col2X = pad + S(14) + colW;
            int row1Y = y + S(10);
            int row2Y = y + S(38);
            int row3Y = y + S(66);

            DrawRawCheckbox(dc, MakeRect(col1X, row1Y, colW, S(22)), IdChkBreeze, "Podmuch kursora", _config.MouseBreeze);
            DrawRawCheckbox(dc, MakeRect(col2X, row1Y, colW, S(22)), IdChkFullscreen, "Pauza fullscreen", _config.PauseOnFullscreen);
            DrawRawCheckbox(dc, MakeRect(col1X, row2Y, colW, S(22)), IdChkMultiMon, "Wszystkie monitory", _config.MultiMonitor);
            DrawRawCheckbox(dc, MakeRect(col2X, row2Y, colW, S(22)), IdChkEcoBattery, "Eco 20 FPS bateria", _config.EcoOnBattery);
            DrawRawCheckbox(dc, MakeRect(col1X, row3Y, contentW - S(20), S(22)), IdChkStartup, "Uruchamiaj z Windows", AppConfig.IsStartupEnabled());

            y += optH + S(16);

            // Bottom raw action buttons
            int gap = S(8);
            int btnW = (contentW - gap * 2) / 3;
            int btnH = S(32);
            bool paused = _getPausedState != null && _getPausedState();

            DrawRawButton(dc, MakeRect(pad, y, btnW, btnH), IdBtnClear, "WYCZYŚĆ ZASPY", false);
            DrawRawButton(dc, MakeRect(pad + btnW + gap, y, btnW, btnH), IdBtnPause, paused ? "WZNÓW ŚNIEG" : "PAUZA", paused);
            DrawRawButton(dc, MakeRect(pad + (btnW + gap) * 2, y, contentW - (btnW + gap) * 2, btnH), IdBtnClose, "ZAMKNIJ", false);
        }

        private void DrawSectionLabel(IntPtr dc, int x, int y, int w, string leftText, string rightText)
        {
            DrawTextStr(dc, _hFontLabel, leftText, MakeRect(x, y, w, S(16)), ColTextMain, NativeMethods.DT_LEFT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE);
            if (!string.IsNullOrEmpty(rightText))
                DrawTextStr(dc, _hFontLabel, rightText, MakeRect(x, y, w, S(16)), ColTextDim, NativeMethods.DT_RIGHT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE);
        }

        private void DrawSegmentedRow(IntPtr dc, int x, int y, int totalW, int h, string[] labels, int[] ids, int activeIndex)
        {
            int count = labels.Length;
            int segW = totalW / count;
            for (int i = 0; i < count; i++)
            {
                int sx = x + i * segW;
                int sw = (i == count - 1) ? (x + totalW - sx) : (segW + 1); // overlap 1px shared vertical borders
                NativeMethods.RECT r = MakeRect(sx, y, sw, h);
                DrawRawButton(dc, r, ids[i], labels[i], i == activeIndex);
            }
        }

        private void DrawRawButton(IntPtr dc, NativeMethods.RECT r, int id, string text, bool active)
        {
            AddHitRect(id, r);
            bool hover = (_hoverId == id);
            uint bg = active ? ColBtnActive : (hover ? ColBtnHover : ColBtnIdle);
            uint fg = active ? ColTextDark : ColTextMain;
            uint brd = active ? ColBtnActive : (hover ? ColBorderHi : ColBorder);

            FillBox(dc, r, bg);
            FrameBox(dc, r, brd);
            DrawTextStr(dc, active ? _hFontLabel : _hFontBody, text, r, fg,
                NativeMethods.DT_CENTER | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE | NativeMethods.DT_NOPREFIX);
        }

        private void DrawRawSlider(IntPtr dc, NativeMethods.RECT r, int id, float normalized)
        {
            AddHitRect(id, r);
            if (normalized < 0f) normalized = 0f;
            else if (normalized > 1f) normalized = 1f;

            bool hover = (_hoverId == id) || (_dragSlider == DragDrift && id == IdDriftSlider) || (_dragSlider == DragFps && id == IdFpsSlider);

            // Sharp outer rail
            FillBox(dc, r, ColTrackBg);
            FrameBox(dc, r, hover ? ColBorderHi : ColBorder);

            // Filled inner sharp bar
            int innerLeft = r.Left + S(2);
            int innerTop = r.Top + S(2);
            int innerW = Math.Max(1, r.Width - S(4));
            int innerH = Math.Max(1, r.Height - S(4));

            int fillW = (int)Math.Round(innerW * normalized);
            if (fillW > 0)
                FillBox(dc, MakeRect(innerLeft, innerTop, fillW, innerH), ColTrackFill);

            // Sharp rectangular thumb indicator
            int thumbW = S(8);
            int thumbX = innerLeft + fillW - thumbW / 2;
            if (thumbX < innerLeft) thumbX = innerLeft;
            if (thumbX + thumbW > innerLeft + innerW) thumbX = innerLeft + innerW - thumbW;
            NativeMethods.RECT thumb = MakeRect(thumbX, r.Top, thumbW, r.Height);
            FillBox(dc, thumb, ColThumb);
            FrameBox(dc, thumb, ColTextDark);
        }

        private void DrawRawCheckbox(IntPtr dc, NativeMethods.RECT r, int id, string text, bool isChecked)
        {
            AddHitRect(id, r);
            bool hover = (_hoverId == id);

            int boxSz = S(14);
            int boxY = r.Top + (r.Height - boxSz) / 2;
            NativeMethods.RECT box = MakeRect(r.Left, boxY, boxSz, boxSz);

            FillBox(dc, box, hover ? ColBtnHover : ColTrackBg);
            FrameBox(dc, box, hover ? ColBorderHi : ColBorder);

            if (isChecked)
            {
                int ins = Math.Max(2, S(3));
                FillBox(dc, MakeRect(box.Left + ins, box.Top + ins, boxSz - ins * 2, boxSz - ins * 2), ColBtnActive);
            }

            NativeMethods.RECT textRc = MakeRect(box.Right + S(8), r.Top, r.Right - (box.Right + S(8)), r.Height);
            DrawTextStr(dc, _hFontBody, text, textRc, hover ? ColThumb : ColTextMain,
                NativeMethods.DT_LEFT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE | NativeMethods.DT_NOPREFIX);
        }

        private static void FillBox(IntPtr dc, NativeMethods.RECT r, uint colorRef)
        {
            IntPtr br = NativeMethods.CreateSolidBrush(colorRef);
            NativeMethods.FillRect(dc, ref r, br);
            NativeMethods.DeleteObject(br);
        }

        private static void FrameBox(IntPtr dc, NativeMethods.RECT r, uint colorRef)
        {
            IntPtr br = NativeMethods.CreateSolidBrush(colorRef);
            NativeMethods.FrameRect(dc, ref r, br);
            NativeMethods.DeleteObject(br);
        }

        private static void DrawTextStr(IntPtr dc, IntPtr font, string text, NativeMethods.RECT r, uint colorRef, uint format)
        {
            IntPtr oldFont = NativeMethods.SelectObject(dc, font);
            NativeMethods.SetTextColor(dc, colorRef);
            NativeMethods.DrawTextW(dc, text, -1, ref r, format);
            NativeMethods.SelectObject(dc, oldFont);
        }

        private static NativeMethods.RECT MakeRect(int x, int y, int w, int h)
        {
            NativeMethods.RECT r = new NativeMethods.RECT();
            r.Left = x;
            r.Top = y;
            r.Right = x + w;
            r.Bottom = y + h;
            return r;
        }

        private static int GetLoWord(IntPtr lParam)
        {
            return (short)(lParam.ToInt64() & 0xFFFF);
        }

        private static int GetHiWord(IntPtr lParam)
        {
            return (short)((lParam.ToInt64() >> 16) & 0xFFFF);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_hwnd != IntPtr.Zero)
            {
                NativeMethods.DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
            }
            DeleteFonts();
        }
    }
}
