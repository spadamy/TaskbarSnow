using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Raw, sharp-edged native Win32 settings window with zero rounded corners
    /// (explicitly disables Windows 11 DWM corner rounding), 12-language support,
    /// and zero UI framework dependencies.
    /// </summary>
    internal sealed class SettingsWindow : IDisposable
    {
        private const string WindowClassName = "TaskbarSnow_RawSettingsWnd";
        private const int BaseClientWidth = 468;
        private const int BaseClientHeight = 762;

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
        private const int DragFallHeight = 2;
        private const int DragFrost = 3;
        private const int DragFps = 4;
        private const int DragLightsGlow = 5;
        private const int DragLightsDensity = 6;
        private const int DragLightsSpeed = 7;

        private readonly IntPtr _hInstance;
        private readonly AppConfig _config;
        private readonly NativeMethods.WndProcDelegate _wndProc;
        private readonly Action _onConfigChanged;
        private readonly Action _onClearDrifts;
        private readonly Action _onTogglePause;
        private readonly Func<bool> _getPausedState;

        private IntPtr _hwnd;
        private IntPtr _hWindowIcon;
        private IntPtr _hFontTitle;
        private IntPtr _hFontLabel;
        private IntPtr _hFontBody;
        private IntPtr _hFontMono;
        private IntPtr _hFontMonoBold;
        private string _activeFontFace;
        private int _activeFontAdjust;
        private IntPtr _hCursorArrow;
        private IntPtr _hCursorHand;

        private float _dpiScale = 1.0f;
        private int _hoverId = -1;
        private int _dragSlider = DragNone;
        private bool _showLightsTab;
        private bool _trackingLeave;
        private bool _classRegistered;
        private bool _disposed;

        private struct ControlRect
        {
            public int Id;
            public NativeMethods.RECT Rect;
        }

        private readonly ControlRect[] _hitRects = new ControlRect[64];
        private int _hitCount;
        private NativeMethods.RECT _rcDriftSlider;
        private NativeMethods.RECT _rcFallHeightSlider;
        private NativeMethods.RECT _rcFrostSlider;
        private NativeMethods.RECT _rcFpsSlider;
        private NativeMethods.RECT _rcLightsGlowSlider;
        private NativeMethods.RECT _rcLightsDensitySlider;
        private NativeMethods.RECT _rcLightsSpeedSlider;

        // Control IDs
        private const int IdLangBase = 100; // 100..111 (12 languages)
        private const int IdModeSnow = 60;
        private const int IdModeLights = 61;
        private const int IdModeBoth = 62;
        private const int IdTabSnow = 63;
        private const int IdTabLights = 64;
        private const int IdPalClassic = 70;
        private const int IdPalWarm = 71;
        private const int IdPalIcy = 72;
        private const int IdPalNeon = 73;
        private const int IdAnimTwinkle = 74;
        private const int IdAnimWave = 75;
        private const int IdAnimAlt = 76;
        private const int IdAnimSteady = 77;
        private const int IdLGlowSlider = 80;
        private const int IdLGlowDec = 81;
        private const int IdLGlowInc = 82;
        private const int IdLDensSlider = 83;
        private const int IdLDensDec = 84;
        private const int IdLDensInc = 85;
        private const int IdLSpdSlider = 86;
        private const int IdLSpdDec = 87;
        private const int IdLSpdInc = 88;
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
        private const int IdDriftDec = 33;
        private const int IdDriftInc = 34;
        private const int IdFallHeightSlider = 31;
        private const int IdFallDec = 35;
        private const int IdFallInc = 36;
        private const int IdFrostSlider = 39;
        private const int IdFrostDec = 45;
        private const int IdFrostInc = 46;
        private const int IdFpsSlider = 32;
        private const int IdFpsDec = 37;
        private const int IdFpsInc = 38;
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

            SyncWindowTitle();
            NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNORMAL);
            NativeMethods.SetForegroundWindow(_hwnd);
            Invalidate();
        }

        public void RefreshIfVisible()
        {
            if (_hwnd != IntPtr.Zero)
            {
                SyncWindowTitle();
                if (NativeMethods.IsWindowVisible(_hwnd))
                    Invalidate();
            }
        }

        private void SyncWindowTitle()
        {
            if (_hwnd != IntPtr.Zero)
                NativeMethods.SetWindowTextW(_hwnd, Localization.Get(_config.Language).WindowTitle);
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
                if (_hWindowIcon == IntPtr.Zero)
                    _hWindowIcon = AppIcon.CreateSnowflakeIcon();
                wc.hIcon = _hWindowIcon;
                wc.hIconSm = _hWindowIcon;
                NativeMethods.RegisterClassExW(ref wc);
                _classRegistered = true;
            }

            uint style = NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU | NativeMethods.WS_MINIMIZEBOX | NativeMethods.WS_BORDER;
            LangStrings tr = Localization.Get(_config.Language);

            _hwnd = NativeMethods.CreateWindowExW(
                0,
                WindowClassName,
                tr.WindowTitle,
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
            EnsureFontsForCurrentLanguage(true);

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

        private void EnsureFontsForCurrentLanguage(bool force)
        {
            LangStrings tr = Localization.Get(_config.Language);
            if (!force && _hFontTitle != IntPtr.Zero &&
                _activeFontFace == tr.FontFace && _activeFontAdjust == tr.FontAdjust)
                return;

            DeleteFonts();
            _activeFontFace = tr.FontFace;
            _activeFontAdjust = tr.FontAdjust;

            int adj = tr.FontAdjust;
            _hFontTitle = CreateRawFont(-S(13 + adj), 700, tr.FontFace);
            _hFontLabel = CreateRawFont(-S(11 + adj), 700, tr.FontFace);
            _hFontBody = CreateRawFont(-S(12 + adj), 400, tr.FontFace);
            _hFontMono = CreateRawFont(-S(11), 400, "Consolas");
            _hFontMonoBold = CreateRawFont(-S(11), 700, "Consolas");
        }

        private static IntPtr CreateRawFont(int height, int weight, string face)
        {
            // DEFAULT_CHARSET (1) allows full Unicode rendering for Latin, Cyrillic, CJK, and Devanagari
            return NativeMethods.CreateFontW(
                height, 0, 0, 0, weight,
                0, 0, 0, 1,
                0, 0, 5, 0, face);
        }

        private void DeleteFonts()
        {
            if (_hFontTitle != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontTitle); _hFontTitle = IntPtr.Zero; }
            if (_hFontLabel != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontLabel); _hFontLabel = IntPtr.Zero; }
            if (_hFontBody != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontBody); _hFontBody = IntPtr.Zero; }
            if (_hFontMono != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontMono); _hFontMono = IntPtr.Zero; }
            if (_hFontMonoBold != IntPtr.Zero) { NativeMethods.DeleteObject(_hFontMonoBold); _hFontMonoBold = IntPtr.Zero; }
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

                case NativeMethods.WM_MOUSEWHEEL:
                    OnMouseWheel(GetHiWord(wParam));
                    return IntPtr.Zero;

                case NativeMethods.WM_SETCURSOR:
                    if ((lParam.ToInt64() & 0xFFFF) == 1)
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
            if (_dragSlider == DragFallHeight)
            {
                ApplyFallHeightSliderFromX(x);
                return;
            }
            if (_dragSlider == DragFrost)
            {
                ApplyFrostSliderFromX(x);
                return;
            }
            if (_dragSlider == DragFps)
            {
                ApplyFpsSliderFromX(x);
                return;
            }
            if (_dragSlider == DragLightsGlow)
            {
                ApplyLightsGlowFromX(x);
                return;
            }
            if (_dragSlider == DragLightsDensity)
            {
                ApplyLightsDensityFromX(x);
                return;
            }
            if (_dragSlider == DragLightsSpeed)
            {
                ApplyLightsSpeedFromX(x);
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

            if (hit >= IdLangBase && hit < IdLangBase + 12)
            {
                _config.Language = (AppLanguage)(hit - IdLangBase);
                SyncWindowTitle();
                NotifyChanged();
                return;
            }

            switch (hit)
            {
                case IdModeSnow:
                    _config.Mode = EffectMode.Snow;
                    _showLightsTab = false;
                    NotifyChanged();
                    break;
                case IdModeLights:
                    _config.Mode = EffectMode.Lights;
                    _showLightsTab = true;
                    NotifyChanged();
                    break;
                case IdModeBoth:
                    _config.Mode = EffectMode.Both;
                    NotifyChanged();
                    break;
                case IdTabSnow:
                    _showLightsTab = false;
                    Invalidate();
                    break;
                case IdTabLights:
                    _showLightsTab = true;
                    Invalidate();
                    break;

                case IdPalClassic:
                    _config.LightsPalette = LightsPalette.Classic;
                    NotifyChanged();
                    break;
                case IdPalWarm:
                    _config.LightsPalette = LightsPalette.WarmWhite;
                    NotifyChanged();
                    break;
                case IdPalIcy:
                    _config.LightsPalette = LightsPalette.Icy;
                    NotifyChanged();
                    break;
                case IdPalNeon:
                    _config.LightsPalette = LightsPalette.Neon;
                    NotifyChanged();
                    break;

                case IdAnimTwinkle:
                    _config.LightsAnimation = LightsAnimation.Twinkle;
                    NotifyChanged();
                    break;
                case IdAnimWave:
                    _config.LightsAnimation = LightsAnimation.Wave;
                    NotifyChanged();
                    break;
                case IdAnimAlt:
                    _config.LightsAnimation = LightsAnimation.Alternate;
                    NotifyChanged();
                    break;
                case IdAnimSteady:
                    _config.LightsAnimation = LightsAnimation.Steady;
                    NotifyChanged();
                    break;

                case IdLGlowSlider:
                    _dragSlider = DragLightsGlow;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyLightsGlowFromX(x);
                    break;
                case IdLGlowDec:
                    NudgeLightsGlow(-1);
                    break;
                case IdLGlowInc:
                    NudgeLightsGlow(1);
                    break;

                case IdLDensSlider:
                    _dragSlider = DragLightsDensity;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyLightsDensityFromX(x);
                    break;
                case IdLDensDec:
                    NudgeLightsDensity(-1);
                    break;
                case IdLDensInc:
                    NudgeLightsDensity(1);
                    break;

                case IdLSpdSlider:
                    _dragSlider = DragLightsSpeed;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyLightsSpeedFromX(x);
                    break;
                case IdLSpdDec:
                    NudgeLightsSpeed(-1);
                    break;
                case IdLSpdInc:
                    NudgeLightsSpeed(1);
                    break;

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
                case IdDriftDec:
                    NudgeDrift(-1);
                    break;
                case IdDriftInc:
                    NudgeDrift(1);
                    break;

                case IdFallHeightSlider:
                    _dragSlider = DragFallHeight;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyFallHeightSliderFromX(x);
                    break;
                case IdFallDec:
                    NudgeFallHeight(-1);
                    break;
                case IdFallInc:
                    NudgeFallHeight(1);
                    break;

                case IdFrostSlider:
                    _dragSlider = DragFrost;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyFrostSliderFromX(x);
                    break;
                case IdFrostDec:
                    NudgeFrost(-1);
                    break;
                case IdFrostInc:
                    NudgeFrost(1);
                    break;

                case IdFpsSlider:
                    _dragSlider = DragFps;
                    NativeMethods.SetCapture(_hwnd);
                    ApplyFpsSliderFromX(x);
                    break;
                case IdFpsDec:
                    NudgeFps(-1);
                    break;
                case IdFpsInc:
                    NudgeFps(1);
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

        private void OnMouseWheel(int delta)
        {
            int step = delta > 0 ? 1 : (delta < 0 ? -1 : 0);
            if (step == 0) return;

            if (_hoverId == IdDriftSlider || _hoverId == IdDriftDec || _hoverId == IdDriftInc)
                NudgeDrift(step);
            else if (_hoverId == IdFallHeightSlider || _hoverId == IdFallDec || _hoverId == IdFallInc)
                NudgeFallHeight(step);
            else if (_hoverId == IdFrostSlider || _hoverId == IdFrostDec || _hoverId == IdFrostInc)
                NudgeFrost(step);
            else if (_hoverId == IdFpsSlider || _hoverId == IdFpsDec || _hoverId == IdFpsInc)
                NudgeFps(step);
            else if (_hoverId == IdLGlowSlider || _hoverId == IdLGlowDec || _hoverId == IdLGlowInc)
                NudgeLightsGlow(step);
            else if (_hoverId == IdLDensSlider || _hoverId == IdLDensDec || _hoverId == IdLDensInc)
                NudgeLightsDensity(step);
            else if (_hoverId == IdLSpdSlider || _hoverId == IdLSpdDec || _hoverId == IdLSpdInc)
                NudgeLightsSpeed(step);
        }

        private void NudgeDrift(int delta)
        {
            int val = _config.DriftThickness + delta;
            if (val < 0) val = 0;
            else if (val > 100) val = 100;
            if (val != _config.DriftThickness)
            {
                _config.DriftThickness = val;
                NotifyChanged();
            }
        }

        private void NudgeFallHeight(int delta)
        {
            int val = _config.FallHeightPercent + delta;
            if (val < 0) val = 0;
            else if (val > 100) val = 100;
            if (val != _config.FallHeightPercent)
            {
                _config.FallHeightPercent = val;
                NotifyChanged();
            }
        }

        private void NudgeFrost(int delta)
        {
            int val = _config.FrostLevel + delta;
            if (val < 0) val = 0;
            else if (val > 100) val = 100;
            if (val != _config.FrostLevel)
            {
                _config.FrostLevel = val;
                NotifyChanged();
            }
        }

        private void NudgeFps(int delta)
        {
            int val = _config.TargetFps + delta;
            if (val < 10) val = 10;
            else if (val > 120) val = 120;
            if (val != _config.TargetFps)
            {
                _config.TargetFps = val;
                NotifyChanged();
            }
        }

        private void NudgeLightsGlow(int delta)
        {
            int val = _config.LightsGlow + delta;
            if (val < 10) val = 10; else if (val > 100) val = 100;
            if (val != _config.LightsGlow) { _config.LightsGlow = val; NotifyChanged(); }
        }

        private void NudgeLightsDensity(int delta)
        {
            int val = _config.LightsDensity + delta;
            if (val < 10) val = 10; else if (val > 100) val = 100;
            if (val != _config.LightsDensity) { _config.LightsDensity = val; NotifyChanged(); }
        }

        private void NudgeLightsSpeed(int delta)
        {
            int val = _config.LightsSpeed + delta;
            if (val < 10) val = 10; else if (val > 100) val = 100;
            if (val != _config.LightsSpeed) { _config.LightsSpeed = val; NotifyChanged(); }
        }

        private void ApplyLightsGlowFromX(int x)
        {
            int w = Math.Max(1, _rcLightsGlowSlider.Width);
            float t = (x - _rcLightsGlowSlider.Left) / (float)w;
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            int val = 10 + (int)Math.Round(t * 90.0f);
            if (val != _config.LightsGlow) { _config.LightsGlow = val; NotifyChanged(); }
        }

        private void ApplyLightsDensityFromX(int x)
        {
            int w = Math.Max(1, _rcLightsDensitySlider.Width);
            float t = (x - _rcLightsDensitySlider.Left) / (float)w;
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            int val = 10 + (int)Math.Round(t * 90.0f);
            if (val != _config.LightsDensity) { _config.LightsDensity = val; NotifyChanged(); }
        }

        private void ApplyLightsSpeedFromX(int x)
        {
            int w = Math.Max(1, _rcLightsSpeedSlider.Width);
            float t = (x - _rcLightsSpeedSlider.Left) / (float)w;
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            int val = 10 + (int)Math.Round(t * 90.0f);
            if (val != _config.LightsSpeed) { _config.LightsSpeed = val; NotifyChanged(); }
        }

        private void ApplyDriftSliderFromX(int x)
        {
            int w = Math.Max(1, _rcDriftSlider.Width);
            float t = (x - _rcDriftSlider.Left) / (float)w;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            int val = (int)Math.Round(t * 100.0f); // exact 1% precision (0..100%)
            if (val != _config.DriftThickness)
            {
                _config.DriftThickness = val;
                NotifyChanged();
            }
        }

        private void ApplyFallHeightSliderFromX(int x)
        {
            int w = Math.Max(1, _rcFallHeightSlider.Width);
            float t = (x - _rcFallHeightSlider.Left) / (float)w;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            int val = (int)Math.Round(t * 100.0f); // exact 1% precision (0..100%)
            if (val != _config.FallHeightPercent)
            {
                _config.FallHeightPercent = val;
                NotifyChanged();
            }
        }

        private void ApplyFrostSliderFromX(int x)
        {
            int w = Math.Max(1, _rcFrostSlider.Width);
            float t = (x - _rcFrostSlider.Left) / (float)w;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            int val = (int)Math.Round(t * 100.0f); // exact 1% precision (0..100%)
            if (val != _config.FrostLevel)
            {
                _config.FrostLevel = val;
                NotifyChanged();
            }
        }

        private void ApplyFpsSliderFromX(int x)
        {
            int w = Math.Max(1, _rcFpsSlider.Width);
            float t = (x - _rcFpsSlider.Left) / (float)w;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;
            int val = 10 + (int)Math.Round(t * 110.0f); // exact 1 FPS precision (10..120 FPS)
            if (val < 10) val = 10;
            else if (val > 120) val = 120;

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

        internal void RenderRawUi(IntPtr dc, int w, int h)
        {
            EnsureFontsForCurrentLanguage(false);
            LangStrings tr = Localization.Get(_config.Language);

            _hitCount = 0;
            NativeMethods.SetBkMode(dc, NativeMethods.TRANSPARENT);
            FillBox(dc, MakeRect(0, 0, w, h), ColBg);

            int pad = S(16);
            int contentW = w - pad * 2;
            int y = S(12);

            // Top header bar
            NativeMethods.RECT rcHdr = MakeRect(pad, y, contentW, S(26));
            FillBox(dc, rcHdr, ColPanel);
            FrameBox(dc, rcHdr, ColBorder);
            DrawTextStr(dc, _hFontTitle, tr.HeaderTitle, MakeRect(rcHdr.Left + S(8), rcHdr.Top, contentW - S(16), rcHdr.Height), ColTextMain, NativeMethods.DT_LEFT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE);
            y += S(36);

            // 00. Language Selector (6x2 sharp ISO button grid)
            DrawSectionLabel(dc, pad, y, contentW, tr.SecLanguage, tr.NativeName);
            y += S(17);
            DrawLanguageGrid(dc, pad, y, contentW, S(23));
            y += S(54);

            // 01. Effect Mode: SNOW / LIGHTS / BOTH
            DrawSectionLabel(dc, pad, y, contentW, tr.SecMode, Localization.GetModeName(tr, _config.Mode));
            y += S(17);
            DrawSegmentedRow(dc, pad, y, contentW, S(26),
                new string[] { tr.ModeSnow, tr.ModeLights, tr.ModeBoth },
                new int[] { IdModeSnow, IdModeLights, IdModeBoth },
                (int)_config.Mode);
            y += S(33);

            bool showingLightsPanel = (_config.Mode == EffectMode.Lights) || (_config.Mode == EffectMode.Both && _showLightsTab);

            // In BOTH mode, show compact sharp sub-tab bar to configure either Snow or Lights cleanly
            if (_config.Mode == EffectMode.Both)
            {
                DrawSegmentedRow(dc, pad, y, contentW, S(22),
                    new string[] { tr.TabSnowOpts, tr.TabLightsOpts },
                    new int[] { IdTabSnow, IdTabLights },
                    showingLightsPanel ? 1 : 0);
                y += S(30);
            }

            if (!showingLightsPanel)
            {
                // 02. Placement: IN TASKBAR vs ON TASKBAR
                DrawSectionLabel(dc, pad, y, contentW, tr.SecPlacement,
                    _config.Placement == SnowPlacement.OnTaskbar ? tr.HintOnTaskbar : tr.HintInTaskbar);
                y += S(17);
                DrawSegmentedRow(dc, pad, y, contentW, S(26),
                    new string[] { tr.PlaceIn, tr.PlaceOn },
                    new int[] { IdPlaceIn, IdPlaceOn },
                    _config.Placement == SnowPlacement.InTaskbar ? 0 : 1);
                y += S(35);

                // 03. Snow Style
                DrawSectionLabel(dc, pad, y, contentW, tr.SecStyle, Localization.GetStyleName(tr, _config.Style));
                y += S(17);
                DrawSegmentedRow(dc, pad, y, contentW, S(26),
                    new string[] { tr.StyleSoft, tr.StylePixel, tr.StyleCrystal, tr.StylePowder },
                    new int[] { IdStyleSoft, IdStylePixel, IdStyleCrystal, IdStylePowder },
                    (int)_config.Style);
                y += S(35);

                // 04. Snow Intensity
                DrawSectionLabel(dc, pad, y, contentW, tr.SecIntensity, Localization.GetIntensityName(tr, _config.Intensity));
                y += S(17);
                DrawSegmentedRow(dc, pad, y, contentW, S(26),
                    new string[] { tr.IntLight, tr.IntNormal, tr.IntHeavy, tr.IntBlizzard },
                    new int[] { IdIntLight, IdIntNormal, IdIntHeavy, IdIntBlizzard },
                    (int)_config.Intensity);
                y += S(36);

                // 05. Drift Thickness Slider (0..100%)
                string driftTag = _config.DriftThickness == 0
                    ? ("0% [" + tr.OffTag + "]")
                    : (_config.DriftThickness + "%");
                DrawSectionLabel(dc, pad, y, contentW, tr.SecDrift, driftTag);
                y += S(17);
                _rcDriftSlider = DrawRawSliderRow(dc, pad, y, contentW, S(21), IdDriftDec, IdDriftSlider, IdDriftInc, _config.DriftThickness / 100.0f);
                y += S(31);

                // 06. Fall Height Slider (0..100%)
                int scrH = Math.Max(200, NativeMethods.GetSystemMetrics(1));
                int approxPx = (int)Math.Round(scrH * (_config.FallHeightPercent / 100.0));
                string fallTag = _config.FallHeightPercent == 0
                    ? tr.FallAuto
                    : (_config.FallHeightPercent == 100
                        ? ("100% [" + tr.FallFull + "]")
                        : (_config.FallHeightPercent + "% (~" + approxPx + "px)"));
                DrawSectionLabel(dc, pad, y, contentW, tr.SecFallHeight, fallTag);
                y += S(17);
                _rcFallHeightSlider = DrawRawSliderRow(dc, pad, y, contentW, S(21), IdFallDec, IdFallHeightSlider, IdFallInc, _config.FallHeightPercent / 100.0f);
                y += S(31);
            }
            else
            {
                // 02. Lights Color Palette
                DrawSectionLabel(dc, pad, y, contentW, tr.SecLightsPalette, Localization.GetPaletteName(tr, _config.LightsPalette));
                y += S(17);
                DrawSegmentedRow(dc, pad, y, contentW, S(26),
                    new string[] { tr.PalClassic, tr.PalWarm, tr.PalIcy, tr.PalNeon },
                    new int[] { IdPalClassic, IdPalWarm, IdPalIcy, IdPalNeon },
                    (int)_config.LightsPalette);
                y += S(35);

                // 03. Lights Animation Mode
                DrawSectionLabel(dc, pad, y, contentW, tr.SecLightsAnim, Localization.GetAnimName(tr, _config.LightsAnimation));
                y += S(17);
                DrawSegmentedRow(dc, pad, y, contentW, S(26),
                    new string[] { tr.AnimTwinkle, tr.AnimWave, tr.AnimAlt, tr.AnimSteady },
                    new int[] { IdAnimTwinkle, IdAnimWave, IdAnimAlt, IdAnimSteady },
                    (int)_config.LightsAnimation);
                y += S(36);

                // 04. Light Brightness / Emitted Glow Slider (10..100%)
                DrawSectionLabel(dc, pad, y, contentW, tr.SecLightsGlow, _config.LightsGlow + "%");
                y += S(17);
                _rcLightsGlowSlider = DrawRawSliderRow(dc, pad, y, contentW, S(21), IdLGlowDec, IdLGlowSlider, IdLGlowInc, (_config.LightsGlow - 10.0f) / 90.0f);
                y += S(34);

                // 05. Bulb Density Slider (10..100%)
                DrawSectionLabel(dc, pad, y, contentW, tr.SecLightsDensity, _config.LightsDensity + "%");
                y += S(17);
                _rcLightsDensitySlider = DrawRawSliderRow(dc, pad, y, contentW, S(21), IdLDensDec, IdLDensSlider, IdLDensInc, (_config.LightsDensity - 10.0f) / 90.0f);
                y += S(34);

                // 06. Animation Speed Slider (10..100%)
                DrawSectionLabel(dc, pad, y, contentW, tr.SecLightsSpeed, _config.LightsSpeed + "%");
                y += S(17);
                _rcLightsSpeedSlider = DrawRawSliderRow(dc, pad, y, contentW, S(21), IdLSpdDec, IdLSpdSlider, IdLSpdInc, (_config.LightsSpeed - 10.0f) / 90.0f);
                y += S(34);
            }

            // 07. Taskbar Frost Effect Slider (0..100%, 1% precision + [-]/[+] buttons)
            string frostTag = _config.FrostLevel == 0
                ? ("0% [" + tr.OffTag + "]")
                : (_config.FrostLevel + "%");
            DrawSectionLabel(dc, pad, y, contentW, tr.SecFrost, frostTag);
            y += S(17);
            _rcFrostSlider = DrawRawSliderRow(dc, pad, y, contentW, S(21), IdFrostDec, IdFrostSlider, IdFrostInc, _config.FrostLevel / 100.0f);
            y += S(31);

            // 08. Smoothness / FPS Slider (10..120 FPS, 1 FPS precision + [-]/[+] buttons)
            string fpsMode = _config.TargetFps <= 20 ? tr.FpsEco : (_config.TargetFps <= 35 ? tr.FpsBalanced : tr.FpsSmooth);
            DrawSectionLabel(dc, pad, y, contentW, tr.SecFps, _config.TargetFps + " FPS [" + fpsMode + "]");
            y += S(17);
            _rcFpsSlider = DrawRawSliderRow(dc, pad, y, contentW, S(21), IdFpsDec, IdFpsSlider, IdFpsInc, (_config.TargetFps - 10.0f) / 110.0f);
            y += S(33);

            // 09. System Options (sharp square checkboxes)
            DrawSectionLabel(dc, pad, y, contentW, tr.SecOptions, "");
            y += S(17);
            int optH = S(86);
            NativeMethods.RECT rcOpt = MakeRect(pad, y, contentW, optH);
            FillBox(dc, rcOpt, ColPanel);
            FrameBox(dc, rcOpt, ColBorder);

            int colW = (contentW - S(20)) / 2;
            int col1X = pad + S(10);
            int col2X = pad + S(14) + colW;
            int row1Y = y + S(7);
            int row2Y = y + S(33);
            int row3Y = y + S(59);

            DrawRawCheckbox(dc, MakeRect(col1X, row1Y, colW, S(22)), IdChkBreeze, tr.OptBreeze, _config.MouseBreeze);
            DrawRawCheckbox(dc, MakeRect(col2X, row1Y, colW, S(22)), IdChkFullscreen, tr.OptFullscreen, _config.PauseOnFullscreen);
            DrawRawCheckbox(dc, MakeRect(col1X, row2Y, colW, S(22)), IdChkMultiMon, tr.OptMultiMon, _config.MultiMonitor);
            DrawRawCheckbox(dc, MakeRect(col2X, row2Y, colW, S(22)), IdChkEcoBattery, tr.OptEcoBattery, _config.EcoOnBattery);
            DrawRawCheckbox(dc, MakeRect(col1X, row3Y, contentW - S(20), S(22)), IdChkStartup, tr.OptStartup, AppConfig.IsStartupEnabled());

            y += optH + S(12);

            // Bottom action bar
            int gap = S(8);
            int btnW = (contentW - gap * 2) / 3;
            int btnH = S(30);
            bool paused = _getPausedState != null && _getPausedState();

            DrawRawButton(dc, MakeRect(pad, y, btnW, btnH), IdBtnClear, tr.BtnClear, false, false);
            DrawRawButton(dc, MakeRect(pad + btnW + gap, y, btnW, btnH), IdBtnPause, paused ? tr.BtnResume : tr.BtnPause, paused, false);
            DrawRawButton(dc, MakeRect(pad + (btnW + gap) * 2, y, contentW - (btnW + gap) * 2, btnH), IdBtnClose, tr.BtnClose, false, false);
        }

        private void DrawLanguageGrid(IntPtr dc, int x, int y, int totalW, int rowH)
        {
            const int cols = 6;
            int segW = totalW / cols;
            int activeIdx = (int)_config.Language;

            for (int row = 0; row < 2; row++)
            {
                int ry = y + row * (rowH - 1); // overlap 1px horizontal border cleanly
                for (int col = 0; col < cols; col++)
                {
                    int idx = row * cols + col;
                    int sx = x + col * segW;
                    int sw = (col == cols - 1) ? (x + totalW - sx) : (segW + 1);
                    NativeMethods.RECT r = MakeRect(sx, ry, sw, rowH);
                    DrawRawButton(dc, r, IdLangBase + idx, Localization.ButtonCodes[idx], idx == activeIdx, true);
                }
            }
        }

        private void DrawSectionLabel(IntPtr dc, int x, int y, int w, string leftText, string rightText)
        {
            DrawTextStr(dc, _hFontLabel, leftText, MakeRect(x, y, w, S(16)), ColTextMain, NativeMethods.DT_LEFT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE | NativeMethods.DT_NOPREFIX);
            if (!string.IsNullOrEmpty(rightText))
                DrawTextStr(dc, _hFontLabel, rightText, MakeRect(x, y, w, S(16)), ColTextDim, NativeMethods.DT_RIGHT | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE | NativeMethods.DT_NOPREFIX);
        }

        private void DrawSegmentedRow(IntPtr dc, int x, int y, int totalW, int h, string[] labels, int[] ids, int activeIndex)
        {
            int count = labels.Length;
            int segW = totalW / count;
            for (int i = 0; i < count; i++)
            {
                int sx = x + i * segW;
                int sw = (i == count - 1) ? (x + totalW - sx) : (segW + 1);
                NativeMethods.RECT r = MakeRect(sx, y, sw, h);
                DrawRawButton(dc, r, ids[i], labels[i], i == activeIndex, false);
            }
        }

        private void DrawRawButton(IntPtr dc, NativeMethods.RECT r, int id, string text, bool active, bool forceMono)
        {
            AddHitRect(id, r);
            bool hover = (_hoverId == id);
            uint bg = active ? ColBtnActive : (hover ? ColBtnHover : ColBtnIdle);
            uint fg = active ? ColTextDark : ColTextMain;
            uint brd = active ? ColBtnActive : (hover ? ColBorderHi : ColBorder);

            FillBox(dc, r, bg);
            FrameBox(dc, r, brd);
            IntPtr font = forceMono
                ? (active ? _hFontMonoBold : _hFontMono)
                : (active ? _hFontLabel : _hFontBody);
            DrawTextStr(dc, font, text, r, fg,
                NativeMethods.DT_CENTER | NativeMethods.DT_VCENTER | NativeMethods.DT_SINGLELINE | NativeMethods.DT_NOPREFIX);
        }

        private NativeMethods.RECT DrawRawSliderRow(IntPtr dc, int x, int y, int totalW, int h, int decId, int sliderId, int incId, float normalized)
        {
            int btnW = S(24);
            int gap = S(4);
            NativeMethods.RECT rcDec = MakeRect(x, y, btnW, h);
            NativeMethods.RECT rcSlider = MakeRect(x + btnW + gap, y, totalW - (btnW + gap) * 2, h);
            NativeMethods.RECT rcInc = MakeRect(x + totalW - btnW, y, btnW, h);

            DrawRawButton(dc, rcDec, decId, "-", false, true);
            DrawRawSlider(dc, rcSlider, sliderId, normalized);
            DrawRawButton(dc, rcInc, incId, "+", false, true);
            return rcSlider;
        }

        private void DrawRawSlider(IntPtr dc, NativeMethods.RECT r, int id, float normalized)
        {
            AddHitRect(id, r);
            if (normalized < 0f) normalized = 0f;
            else if (normalized > 1f) normalized = 1f;

            bool hover = (_hoverId == id) ||
                (_dragSlider == DragDrift && id == IdDriftSlider) ||
                (_dragSlider == DragFallHeight && id == IdFallHeightSlider) ||
                (_dragSlider == DragFrost && id == IdFrostSlider) ||
                (_dragSlider == DragFps && id == IdFpsSlider) ||
                (_dragSlider == DragLightsGlow && id == IdLGlowSlider) ||
                (_dragSlider == DragLightsDensity && id == IdLDensSlider) ||
                (_dragSlider == DragLightsSpeed && id == IdLSpdSlider);

            FillBox(dc, r, ColTrackBg);
            FrameBox(dc, r, hover ? ColBorderHi : ColBorder);

            int innerLeft = r.Left + S(2);
            int innerTop = r.Top + S(2);
            int innerW = Math.Max(1, r.Width - S(4));
            int innerH = Math.Max(1, r.Height - S(4));

            int fillW = (int)Math.Round(innerW * normalized);
            if (fillW > 0)
                FillBox(dc, MakeRect(innerLeft, innerTop, fillW, innerH), ColTrackFill);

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
            if (_hWindowIcon != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_hWindowIcon);
                _hWindowIcon = IntPtr.Zero;
            }
        }
    }
}
