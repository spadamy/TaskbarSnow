using System;

namespace TaskbarSnow
{
    /// <summary>
    /// High-efficiency, zero-allocation-per-frame snow particle &amp; snowdrift simulation
    /// supporting multiple visual styles, dynamic taskbar/fall-height resizing, sparse
    /// dirty-rect erasure for tall fall zones, and premultiplied ARGB32 rendering.
    /// </summary>
    internal sealed class SnowEngine
    {
        private struct Snowflake
        {
            public float X;
            public float Y;
            public float Vx;
            public float Vy;
            public float Radius;
            public float Phase;
            public float SwayFreq;
            public float SwayAmp;
            public byte Layer;      // 0 = far, 1 = mid, 2 = near
            public byte BaseAlpha;
            public byte BlueTint;   // 0..24 slight cool tint variation
        }

        private struct DirtyRect
        {
            public int X0;
            public int Y0;
            public int X1;
            public int Y1;
        }

        private const int MaxFlakesCapacity = 720;

        private readonly Snowflake[] _flakes = new Snowflake[MaxFlakesCapacity];
        private readonly DirtyRect[] _prevRects = new DirtyRect[MaxFlakesCapacity];
        private int _prevRectCount;
        private int _prevDriftTopY;
        private bool _forceFullClear = true;
        private int _activeFlakes;

        private int _width;
        private int _height;
        private int _landingY;          // Y coordinate where snow lands & drifts sit (<= _height - 1)
        private int _refTaskbarHeight = 48;

        private float[] _driftHeight = new float[0];
        private float[] _driftCap = new float[0];
        private float[] _driftNoise = new float[0];
        private float _lastMaxDriftPixels = 10f;

        private readonly Random _rng;
        private float _elapsedTime;
        private float _windVelocity;

        private SnowStyle _style = SnowStyle.Soft;
        private SnowPlacement _placement = SnowPlacement.InTaskbar;
        private SnowIntensity _intensity = SnowIntensity.Normal;
        private int _driftThickness = 45; // 0..100

        // Cursor breeze tracking (local overlay coordinates)
        private bool _hasLastCursor;
        private float _lastCursorX;
        private float _lastCursorY;

        public int Width { get { return _width; } }
        public int Height { get { return _height; } }

        public SnowEngine(int seed)
        {
            _rng = new Random(seed);
        }

        public void Configure(AppConfig config)
        {
            bool styleChanged = _style != config.Style;
            bool placementChanged = _placement != config.Placement;
            bool intensityChanged = _intensity != config.Intensity;
            bool thicknessChanged = _driftThickness != config.DriftThickness;

            _style = config.Style;
            _placement = config.Placement;
            _intensity = config.Intensity;
            _driftThickness = config.DriftThickness;

            if (styleChanged || placementChanged || thicknessChanged)
                _forceFullClear = true;

            if (_width > 0 && _height > 0)
            {
                if (styleChanged || intensityChanged || placementChanged)
                    UpdateActiveFlakeCount(styleChanged);
                if (thicknessChanged || placementChanged)
                    RebuildDriftCaps(true);
            }
        }

        public void Resize(int width, int height, int referenceTaskbarHeight)
        {
            Resize(width, height, referenceTaskbarHeight, height - 1);
        }

        public void Resize(int width, int height, int referenceTaskbarHeight, int landingY)
        {
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
                return;

            bool firstInit = (_width == 0 || _height == 0);
            float[] oldHeight = _driftHeight;
            int oldWidth = _width;
            int oldOverlayHeight = _height;
            float oldMaxPixels = _lastMaxDriftPixels;

            _width = width;
            _height = height;
            _landingY = Math.Max(8, Math.Min(landingY, height - 1));
            _refTaskbarHeight = Math.Max(20, referenceTaskbarHeight);
            _forceFullClear = true;
            _prevRectCount = 0;
            _prevDriftTopY = _landingY + 1;

            _driftHeight = new float[width];
            _driftCap = new float[width];
            _driftNoise = new float[width];

            float p1 = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float p2 = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float p3 = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float p4 = (float)(_rng.NextDouble() * Math.PI * 2.0);

            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)Math.Max(1, width);
                float w1 = (float)Math.Sin(nx * Math.PI * 9.0 + p1) * 0.40f;
                float w2 = (float)Math.Sin(nx * Math.PI * 21.0 + p2) * 0.30f;
                float w3 = (float)Math.Sin(nx * Math.PI * 43.0 + p3) * 0.20f;
                float w4 = (float)Math.Sin(nx * Math.PI * 79.0 + p4) * 0.10f;

                float raw = 0.50f + 0.50f * (w1 + w2 + w3 + w4);
                float combined = raw * raw * (1.35f - 0.35f * raw);
                if (combined < 0.08f) combined = 0.08f;
                else if (combined > 1.0f) combined = 1.0f;

                float edgeFade = 1.0f;
                if (x < 12) edgeFade = 0.35f + 0.65f * (x / 12f);
                else if (x > width - 13) edgeFade = 0.35f + 0.65f * ((width - 1 - x) / 12f);

                _driftNoise[x] = combined * edgeFade;
            }

            RebuildDriftCaps(false);

            if (!firstInit && oldWidth > 0 && oldHeight.Length == oldWidth)
            {
                float verticalRatio = (oldMaxPixels > 0.5f && _lastMaxDriftPixels > 0f)
                    ? (_lastMaxDriftPixels / oldMaxPixels)
                    : 1.0f;

                for (int x = 0; x < width; x++)
                {
                    int srcX = (int)((long)x * oldWidth / width);
                    if (srcX >= oldWidth) srcX = oldWidth - 1;
                    float h = oldHeight[srcX] * verticalRatio;
                    if (h > _driftCap[x]) h = _driftCap[x];
                    if (h < 0f) h = 0f;
                    _driftHeight[x] = h;
                }
            }

            // Re-scatter flakes vertically if canvas height changed significantly (e.g. Fall Height slider moved)
            bool majorHeightChange = !firstInit && Math.Abs(height - oldOverlayHeight) > Math.Max(16, oldOverlayHeight / 4);
            UpdateActiveFlakeCount(firstInit || majorHeightChange);
        }

        public void ClearDrifts()
        {
            for (int x = 0; x < _driftHeight.Length; x++)
                _driftHeight[x] = 0f;
            _forceFullClear = true;
        }

        private float ComputeMaxDriftPixels()
        {
            if (_driftThickness <= 0)
                return 0f;

            float t = _driftThickness / 100.0f;
            float maxFraction = _placement == SnowPlacement.OnTaskbar ? 0.56f : 0.44f;
            float minPx = Math.Max(2.0f, _refTaskbarHeight * 0.05f);
            float maxPx = _refTaskbarHeight * maxFraction;
            float target = minPx + (maxPx - minPx) * t;

            float hardCap = (_landingY + 1) * 0.44f;
            if (target > hardCap) target = hardCap;
            return target;
        }

        private void RebuildDriftCaps(bool clampExisting)
        {
            float maxPixels = ComputeMaxDriftPixels();
            _lastMaxDriftPixels = maxPixels;

            for (int x = 0; x < _width; x++)
            {
                float cap = _driftNoise[x] * maxPixels;
                _driftCap[x] = cap;
                if (clampExisting && _driftHeight[x] > cap)
                    _driftHeight[x] = cap;
            }
        }

        private void UpdateActiveFlakeCount(bool respawnAll)
        {
            float densityPer1000Px;
            switch (_intensity)
            {
                case SnowIntensity.Light:
                    densityPer1000Px = 32f;
                    break;
                case SnowIntensity.Heavy:
                    densityPer1000Px = 92f;
                    break;
                case SnowIntensity.Blizzard:
                    densityPer1000Px = 135f;
                    break;
                default:
                    densityPer1000Px = 62f;
                    break;
            }

            if (_style == SnowStyle.Powder)
                densityPer1000Px *= 1.45f;
            else if (_style == SnowStyle.Crystal)
                densityPer1000Px *= 0.85f;

            // Gentle sub-linear height boost so taller fall zones stay nicely filled without heavy CPU
            float heightRatio = _height / (float)Math.Max(32, _refTaskbarHeight);
            float heightBoost = heightRatio > 1.0f
                ? Clamp((float)Math.Sqrt(heightRatio), 1.0f, 3.2f)
                : 1.0f;

            int target = (int)Math.Round(_width * densityPer1000Px * heightBoost / 1000.0);
            if (target < 18) target = 18;
            if (target > MaxFlakesCapacity) target = MaxFlakesCapacity;

            int oldCount = _activeFlakes;
            _activeFlakes = target;

            if (respawnAll)
            {
                for (int i = 0; i < _activeFlakes; i++)
                    RespawnFlake(ref _flakes[i], true);
            }
            else if (_activeFlakes > oldCount)
            {
                for (int i = oldCount; i < _activeFlakes; i++)
                    RespawnFlake(ref _flakes[i], false);
            }
        }

        private void RespawnFlake(ref Snowflake f, bool randomY)
        {
            int roll = _rng.Next(100);
            byte layer;
            if (roll < 40) layer = 0;
            else if (roll < 80) layer = 1;
            else layer = 2;

            f.Layer = layer;
            float speedScale = _intensity == SnowIntensity.Blizzard ? 1.42f :
                               (_intensity == SnowIntensity.Heavy ? 1.15f :
                               (_intensity == SnowIntensity.Light ? 0.85f : 1.0f));

            if (_style == SnowStyle.Powder)
                speedScale *= 1.25f;

            // Slightly faster fall speed when falling from high up on screen so it feels natural
            if (_height > _refTaskbarHeight * 3)
                speedScale *= 1.25f;

            float dpiScale = Clamp(_refTaskbarHeight / 48.0f, 0.72f, 2.2f);
            float sizeScale = _style == SnowStyle.Powder ? 0.62f :
                              (_style == SnowStyle.Crystal ? 1.25f : 1.0f);

            if (layer == 0)
            {
                f.Radius = (0.85f + (float)_rng.NextDouble() * 0.40f) * dpiScale * sizeScale;
                f.Vy = (9.5f + (float)_rng.NextDouble() * 5.0f) * speedScale * dpiScale;
                f.BaseAlpha = (byte)(125 + _rng.Next(45));
                f.SwayAmp = 4.5f * dpiScale;
            }
            else if (layer == 1)
            {
                f.Radius = (1.25f + (float)_rng.NextDouble() * 0.50f) * dpiScale * sizeScale;
                f.Vy = (14.5f + (float)_rng.NextDouble() * 6.5f) * speedScale * dpiScale;
                f.BaseAlpha = (byte)(175 + _rng.Next(48));
                f.SwayAmp = 7.5f * dpiScale;
            }
            else
            {
                f.Radius = (1.70f + (float)_rng.NextDouble() * 0.55f) * dpiScale * sizeScale;
                f.Vy = (20.0f + (float)_rng.NextDouble() * 8.0f) * speedScale * dpiScale;
                f.BaseAlpha = (byte)(215 + _rng.Next(40));
                f.SwayAmp = 10.5f * dpiScale;
            }

            f.X = (float)(_rng.NextDouble() * _width);
            f.Y = randomY
                ? (float)(_rng.NextDouble() * (_landingY + 1))
                : -f.Radius - (float)(_rng.NextDouble() * 6.0);

            f.Vx = ((float)_rng.NextDouble() - 0.5f) * 4.0f;
            f.Phase = (float)(_rng.NextDouble() * Math.PI * 2.0);
            f.SwayFreq = 1.2f + (float)_rng.NextDouble() * 1.4f;
            f.BlueTint = (byte)_rng.Next(22);
        }

        public void Update(float dt, bool mouseBreeze, bool cursorInside, float cursorX, float cursorY)
        {
            if (_width <= 0 || _height <= 0)
                return;

            if (dt > 0.1f) dt = 0.1f;
            if (dt < 0.001f) dt = 0.001f;

            _elapsedTime += dt;

            float windStrength = _intensity == SnowIntensity.Blizzard ? 28.0f :
                                 (_intensity == SnowIntensity.Heavy ? 18.0f :
                                 (_intensity == SnowIntensity.Light ? 7.5f : 13.0f));
            if (_style == SnowStyle.Powder)
                windStrength *= 1.45f;

            _windVelocity = (float)(
                Math.Sin(_elapsedTime * 0.17) * 0.65 +
                Math.Sin(_elapsedTime * 0.41 + 1.3) * 0.35) * windStrength;

            float breezeVx = 0f;
            float breezeVy = 0f;
            bool applyBreeze = false;

            if (mouseBreeze && cursorInside)
            {
                if (_hasLastCursor)
                {
                    float dx = cursorX - _lastCursorX;
                    float dy = cursorY - _lastCursorY;
                    float distSq = dx * dx + dy * dy;
                    if (distSq > 2.25f)
                    {
                        breezeVx = Clamp(dx / dt, -260f, 260f);
                        breezeVy = Clamp(dy / dt, -140f, 140f);
                        applyBreeze = true;

                        int cx = (int)cursorX;
                        if (cx >= 0 && cx < _width && _driftThickness > 0)
                        {
                            float driftTop = _landingY - _driftHeight[cx];
                            if (cursorY >= driftTop - 7f && cursorY <= _landingY + 4f)
                                SweepDrift(cx, Math.Min(1.0f, (float)Math.Sqrt(distSq) * 0.04f));
                        }
                    }
                }
                _lastCursorX = cursorX;
                _lastCursorY = cursorY;
                _hasLastCursor = true;
            }
            else
            {
                _hasLastCursor = false;
            }

            float breezeRadius = Math.Max(34f, _refTaskbarHeight * 0.90f);
            float breezeRadiusSq = breezeRadius * breezeRadius;
            float bottomLimit = (float)_landingY;

            for (int i = 0; i < _activeFlakes; i++)
            {
                Snowflake f = _flakes[i];

                float sway = (float)Math.Sin(_elapsedTime * f.SwayFreq + f.Phase) * f.SwayAmp;
                float layerWindFactor = 0.55f + f.Layer * 0.25f;

                f.Vx *= (1.0f - Math.Min(1.0f, dt * 3.2f));

                if (applyBreeze)
                {
                    float dx = f.X - cursorX;
                    float dy = f.Y - cursorY;
                    float dSq = dx * dx + dy * dy;
                    if (dSq < breezeRadiusSq)
                    {
                        float falloff = 1.0f - (float)Math.Sqrt(dSq) / breezeRadius;
                        f.Vx += breezeVx * falloff * 0.22f;
                        f.Y += (breezeVy * 0.04f - 18.0f * dt) * falloff;
                    }
                }

                f.X += (f.Vx + _windVelocity * layerWindFactor + sway) * dt;
                f.Y += f.Vy * dt;

                if (f.X < -4f) f.X += _width + 8f;
                else if (f.X >= _width + 4f) f.X -= _width + 8f;

                int ix = (int)f.X;
                if (ix < 0) ix = 0;
                else if (ix >= _width) ix = _width - 1;

                float surfaceY = bottomLimit - _driftHeight[ix];
                if (f.Y >= surfaceY)
                {
                    if (_driftThickness > 0)
                        DepositSnow(ix, f.Radius);
                    RespawnFlake(ref f, false);
                }

                _flakes[i] = f;
            }

            if (_driftThickness > 0)
                RelaxDrifts(dt);
        }

        private void DepositSnow(int centerX, float radius)
        {
            float scale = Clamp(_refTaskbarHeight / 48.0f, 0.75f, 2.0f);
            float mass = (0.36f + radius * 0.24f) * scale;
            const int kernelRadius = 6;

            for (int dx = -kernelRadius; dx <= kernelRadius; dx++)
            {
                int x = centerX + dx;
                if (x < 0 || x >= _width) continue;

                float norm = dx / (float)(kernelRadius + 1);
                float weight = (1.0f - norm * norm);
                weight *= weight;

                float cap = _driftCap[x];
                float cur = _driftHeight[x];
                if (cur < cap)
                {
                    float room = (cap - cur) / Math.Max(0.5f, cap);
                    float add = mass * weight * (0.40f + 0.60f * room);
                    cur += add;
                    if (cur > cap) cur = cap;
                    _driftHeight[x] = cur;
                }
            }
        }

        private void SweepDrift(int centerX, float strength)
        {
            const int r = 7;
            for (int dx = -r; dx <= r; dx++)
            {
                int x = centerX + dx;
                if (x < 0 || x >= _width) continue;
                float t = 1.0f - Math.Abs(dx) / (float)(r + 1);
                float remove = strength * t * 0.65f;
                float h = _driftHeight[x] - remove;
                _driftHeight[x] = h > 0f ? h : 0f;
            }
        }

        private void RelaxDrifts(float dt)
        {
            int w = _width;
            if (w < 3) return;

            const float maxSlope = 0.40f;
            const float transferRate = 0.28f;

            for (int x = 0; x < w - 1; x++)
            {
                float diff = _driftHeight[x] - _driftHeight[x + 1];
                if (diff > maxSlope)
                {
                    float flow = (diff - maxSlope) * transferRate;
                    _driftHeight[x] -= flow;
                    _driftHeight[x + 1] += flow;
                }
                else if (diff < -maxSlope)
                {
                    float flow = (-diff - maxSlope) * transferRate;
                    _driftHeight[x] += flow;
                    _driftHeight[x + 1] -= flow;
                }
            }

            for (int x = w - 1; x > 0; x--)
            {
                float diff = _driftHeight[x] - _driftHeight[x - 1];
                if (diff > maxSlope)
                {
                    float flow = (diff - maxSlope) * transferRate;
                    _driftHeight[x] -= flow;
                    _driftHeight[x - 1] += flow;
                }
                else if (diff < -maxSlope)
                {
                    float flow = (-diff - maxSlope) * transferRate;
                    _driftHeight[x] += flow;
                    _driftHeight[x - 1] -= flow;
                }
            }

            float gentleTrim = dt * 0.45f;
            for (int x = 0; x < w; x++)
            {
                float cap = _driftCap[x];
                if (_driftHeight[x] > cap)
                {
                    _driftHeight[x] -= gentleTrim;
                    if (_driftHeight[x] < cap) _driftHeight[x] = cap;
                }
            }
        }

        public unsafe void Render(IntPtr dibBitsPtr)
        {
            Render(dibBitsPtr, -1, -1);
        }

        public unsafe void Render(IntPtr dibBitsPtr, int extraClearBandTop, int extraClearBandBottom)
        {
            if (dibBitsPtr == IntPtr.Zero || _width <= 0 || _height <= 0)
                return;

            uint* pixels = (uint*)dibBitsPtr;
            bool useSparseErase = !_forceFullClear && (_height > 140);

            if (!useSparseErase)
            {
                int totalPixels = _width * _height;
                ulong* p64 = (ulong*)pixels;
                int count64 = totalPixels >> 1;
                for (int i = 0; i < count64; i++)
                    p64[i] = 0UL;
                if ((totalPixels & 1) != 0)
                    pixels[totalPixels - 1] = 0U;
                _forceFullClear = false;
            }
            else
            {
                int w = _width;
                for (int i = 0; i < _prevRectCount; i++)
                {
                    DirtyRect r = _prevRects[i];
                    for (int py = r.Y0; py <= r.Y1; py++)
                    {
                        int row = py * w;
                        for (int px = r.X0; px <= r.X1; px++)
                            pixels[row + px] = 0U;
                    }
                }

                int driftEndY = _landingY + 1;
                if (_prevDriftTopY < driftEndY)
                    ClearBand(pixels, w, _prevDriftTopY, driftEndY);

                if (extraClearBandTop >= 0 && extraClearBandBottom > extraClearBandTop)
                {
                    int bt = Math.Max(0, extraClearBandTop);
                    int bb = Math.Min(_height, extraClearBandBottom);
                    if (bb > bt)
                        ClearBand(pixels, w, bt, bb);
                }
            }

            _prevRectCount = 0;
            _prevDriftTopY = _landingY + 1;

            if (_driftThickness > 0)
            {
                if (_style == SnowStyle.Pixel)
                    RenderPixelDrifts(pixels);
                else
                    RenderSmoothDrifts(pixels);
            }

            switch (_style)
            {
                case SnowStyle.Pixel:
                    RenderPixelFlakes(pixels);
                    break;
                case SnowStyle.Crystal:
                    RenderCrystalFlakes(pixels);
                    break;
                default:
                    RenderSoftFlakes(pixels);
                    break;
            }
        }

        private static unsafe void ClearBand(uint* pixels, int w, int yStart, int yEndExclusive)
        {
            int startPx = yStart * w;
            int clearCount = (yEndExclusive - yStart) * w;
            if (clearCount <= 0) return;
            ulong* p64 = (ulong*)(pixels + startPx);
            int c64 = clearCount >> 1;
            for (int i = 0; i < c64; i++)
                p64[i] = 0UL;
            if ((clearCount & 1) != 0)
                pixels[startPx + clearCount - 1] = 0U;
        }

        private void RecordDirtyRect(int x0, int y0, int x1, int y1)
        {
            if (_height <= 140) return;
            if (_prevRectCount >= MaxFlakesCapacity) return;
            if (x0 < 0) x0 = 0;
            if (y0 < 0) y0 = 0;
            if (x1 >= _width) x1 = _width - 1;
            if (y1 >= _height) y1 = _height - 1;
            if (x0 > x1 || y0 > y1) return;

            _prevRects[_prevRectCount].X0 = x0;
            _prevRects[_prevRectCount].Y0 = y0;
            _prevRects[_prevRectCount].X1 = x1;
            _prevRects[_prevRectCount].Y1 = y1;
            _prevRectCount++;
        }

        private unsafe void RenderSmoothDrifts(uint* pixels)
        {
            int w = _width;
            int h = _landingY + 1;
            int bottomY = _landingY;
            int minTop = h;

            for (int x = 0; x < w; x++)
            {
                float driftH = _driftHeight[x];
                if (driftH < 0.08f)
                    continue;

                float hLeft = x > 0 ? _driftHeight[x - 1] : driftH;
                float hRight = x < w - 1 ? _driftHeight[x + 1] : driftH;
                float slope = (hRight - hLeft) * 0.5f;
                float shadeShift = Clamp(slope * 18f, -14f, 10f);

                float topYf = bottomY - driftH;
                if (topYf < 0f) topYf = 0f;

                int yTop = (int)Math.Floor(topYf);
                float frac = 1.0f - (topYf - yTop);

                int yHalo = yTop - 1;
                if (yHalo >= 0)
                {
                    if (yHalo < minTop) minTop = yHalo;
                    int haloA = (int)(62f * frac);
                    if (haloA > 1)
                    {
                        int r = (100 * haloA) >> 8;
                        int g = (136 * haloA) >> 8;
                        int b = (178 * haloA) >> 8;
                        pixels[yHalo * w + x] = ((uint)haloA << 24) | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
                    }
                }
                else if (yTop < minTop)
                {
                    minTop = yTop;
                }

                if (yTop >= 0 && yTop < h)
                {
                    int a = (int)(240f * frac);
                    if (a > 0)
                    {
                        int r = (255 * a) >> 8;
                        int g = (255 * a) >> 8;
                        int b = (255 * a) >> 8;
                        pixels[yTop * w + x] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
                    }
                }

                float invDriftH = driftH > 0.5f ? (1.0f / driftH) : 1.0f;
                for (int y = yTop + 1; y < h; y++)
                {
                    float depth = (y - topYf) * invDriftH;
                    if (depth > 1f) depth = 1f;

                    int baseR = (int)(254f - depth * 34f - shadeShift);
                    int baseG = (int)(255f - depth * 18f - shadeShift * 0.6f);
                    int baseB = (int)(255f - depth * 4f);
                    int a = (int)(236f - depth * 16f);

                    if (baseR < 195) baseR = 195; else if (baseR > 255) baseR = 255;
                    if (baseG < 215) baseG = 215; else if (baseG > 255) baseG = 255;
                    if (baseB < 235) baseB = 235; else if (baseB > 255) baseB = 255;

                    int pr = (baseR * a) >> 8;
                    int pg = (baseG * a) >> 8;
                    int pb = (baseB * a) >> 8;
                    pixels[y * w + x] = ((uint)a << 24) | ((uint)pr << 16) | ((uint)pg << 8) | (uint)pb;
                }
            }

            if (minTop > 0) minTop--;
            _prevDriftTopY = minTop < 0 ? 0 : minTop;
        }

        private unsafe void RenderPixelDrifts(uint* pixels)
        {
            int w = _width;
            int h = _landingY + 1;
            const int cell = 2;
            int minTop = h;

            for (int bx = 0; bx < w; bx += cell)
            {
                float driftH = _driftHeight[bx];
                int qh = ((int)(driftH + 0.5f) / cell) * cell;
                if (qh <= 0) continue;

                int yStart = h - qh;
                if (yStart < 0) yStart = 0;

                int xEnd = bx + cell;
                if (xEnd > w) xEnd = w;

                if (yStart > 0)
                {
                    if (yStart - 1 < minTop) minTop = yStart - 1;
                    uint rim = (96U << 24) | (38U << 16) | (54U << 8) | 74U;
                    int row = (yStart - 1) * w;
                    for (int x = bx; x < xEnd; x++)
                        pixels[row + x] = rim;
                }
                else
                {
                    minTop = 0;
                }

                for (int y = yStart; y < h; y++)
                {
                    int distFromTop = y - yStart;
                    uint col;
                    if (distFromTop < cell)
                        col = 0xFAFAFAFAU; // Crisp pure snow highlight (premultiplied: R,G,B <= A=250)
                    else if (distFromTop < cell * 3)
                        col = 0xF0D2E2F0U; // Soft icy retro midtone (premultiplied: R,G,B <= A=240)
                    else
                        col = 0xE8B4CAE0U; // Cool shadow base (premultiplied: R,G,B <= A=232)

                    int row = y * w;
                    for (int x = bx; x < xEnd; x++)
                        pixels[row + x] = col;
                }
            }

            if (minTop > 0) minTop--;
            _prevDriftTopY = minTop < 0 ? 0 : minTop;
        }

        private unsafe void RenderSoftFlakes(uint* pixels)
        {
            int w = _width;
            int h = _height;
            float fadeZone = Math.Min(36f, h * 0.24f);

            for (int i = 0; i < _activeFlakes; i++)
            {
                Snowflake f = _flakes[i];

                float entryFade = 1.0f;
                if (f.Y < fadeZone)
                {
                    entryFade = (f.Y + f.Radius) / (fadeZone + f.Radius);
                    if (entryFade <= 0.02f) continue;
                    if (entryFade > 1.0f) entryFade = 1.0f;
                }

                float radius = f.Radius;
                float outerR = radius + 0.75f;
                float invFeather = 1.0f / 1.35f;

                int minX = (int)Math.Floor(f.X - outerR);
                int maxX = (int)Math.Ceiling(f.X + outerR);
                int minY = (int)Math.Floor(f.Y - outerR);
                int maxY = (int)Math.Ceiling(f.Y + outerR);

                if (minX < 0) minX = 0;
                if (maxX >= w) maxX = w - 1;
                if (minY < 0) minY = 0;
                if (maxY >= h) maxY = h - 1;
                if (minX > maxX || minY > maxY) continue;

                RecordDirtyRect(minX, minY, maxX, maxY);

                int flakeR = 255 - (f.BlueTint >> 1);
                int flakeG = 255 - (f.BlueTint >> 2);
                int flakeB = 255;
                float maxAlpha = f.BaseAlpha * entryFade;

                for (int py = minY; py <= maxY; py++)
                {
                    float dy = py - f.Y;
                    float dySq = dy * dy;
                    int rowOffset = py * w;

                    for (int px = minX; px <= maxX; px++)
                    {
                        float dx = px - f.X;
                        float distSq = dx * dx + dySq;
                        if (distSq >= outerR * outerR)
                            continue;

                        float dist = (float)Math.Sqrt(distSq);
                        float cov = (outerR - dist) * invFeather;
                        if (cov <= 0f) continue;
                        if (cov > 1f) cov = 1f;

                        cov = cov * cov * (3f - 2f * cov);
                        int srcA = (int)(maxAlpha * cov);
                        if (srcA <= 2) continue;

                        BlendPixelOver(pixels, rowOffset + px, flakeR, flakeG, flakeB, srcA);
                    }
                }
            }
        }

        private unsafe void RenderPixelFlakes(uint* pixels)
        {
            int w = _width;
            int h = _height;
            float fadeZone = Math.Min(32f, h * 0.22f);

            for (int i = 0; i < _activeFlakes; i++)
            {
                Snowflake f = _flakes[i];
                float entryFade = 1.0f;
                if (f.Y < fadeZone)
                {
                    entryFade = (f.Y + 2f) / (fadeZone + 2f);
                    if (entryFade <= 0.05f) continue;
                    if (entryFade > 1.0f) entryFade = 1.0f;
                }

                int sz = f.Layer == 0 ? 1 : (f.Layer == 1 ? 2 : 3);
                int x0 = (int)Math.Floor(f.X);
                int y0 = (int)Math.Floor(f.Y);
                int srcA = (int)(f.BaseAlpha * entryFade);
                if (srcA <= 4) continue;

                RecordDirtyRect(x0, y0, x0 + sz - 1, y0 + sz - 1);

                int r = 255 - (f.BlueTint >> 1);
                int g = 255 - (f.BlueTint >> 2);
                int b = 255;

                for (int dy = 0; dy < sz; dy++)
                {
                    int py = y0 + dy;
                    if (py < 0 || py >= h) continue;
                    int row = py * w;
                    for (int dx = 0; dx < sz; dx++)
                    {
                        int px = x0 + dx;
                        if (px < 0 || px >= w) continue;
                        BlendPixelOver(pixels, row + px, r, g, b, srcA);
                    }
                }
            }
        }

        private unsafe void RenderCrystalFlakes(uint* pixels)
        {
            int w = _width;
            int h = _height;
            float fadeZone = Math.Min(36f, h * 0.24f);

            for (int i = 0; i < _activeFlakes; i++)
            {
                Snowflake f = _flakes[i];
                float entryFade = 1.0f;
                if (f.Y < fadeZone)
                {
                    entryFade = (f.Y + 3f) / (fadeZone + 3f);
                    if (entryFade <= 0.04f) continue;
                    if (entryFade > 1.0f) entryFade = 1.0f;
                }

                float twinkle = 0.78f + 0.22f * (float)Math.Sin(_elapsedTime * 4.5f + f.Phase * 3.0f);
                int coreA = (int)(f.BaseAlpha * entryFade * twinkle);
                if (coreA <= 4) continue;

                int cx = (int)Math.Round(f.X);
                int cy = (int)Math.Round(f.Y);
                int arm = f.Layer == 0 ? 1 : (f.Layer == 1 ? 2 : 3);

                RecordDirtyRect(cx - arm, cy - arm, cx + arm, cy + arm);

                PlotSafe(pixels, w, h, cx, cy, 255, 255, 255, coreA);

                for (int d = 1; d <= arm; d++)
                {
                    int armA = (int)(coreA * (1.0f - d / (float)(arm + 1.2f)));
                    PlotSafe(pixels, w, h, cx - d, cy, 232, 246, 255, armA);
                    PlotSafe(pixels, w, h, cx + d, cy, 232, 246, 255, armA);
                    PlotSafe(pixels, w, h, cx, cy - d, 232, 246, 255, armA);
                    PlotSafe(pixels, w, h, cx, cy + d, 232, 246, 255, armA);
                }

                if (arm >= 2)
                {
                    int diagA = (int)(coreA * 0.52f);
                    PlotSafe(pixels, w, h, cx - 1, cy - 1, 215, 238, 255, diagA);
                    PlotSafe(pixels, w, h, cx + 1, cy - 1, 215, 238, 255, diagA);
                    PlotSafe(pixels, w, h, cx - 1, cy + 1, 215, 238, 255, diagA);
                    PlotSafe(pixels, w, h, cx + 1, cy + 1, 215, 238, 255, diagA);
                }
            }
        }

        private static unsafe void PlotSafe(uint* pixels, int w, int h, int x, int y, int r, int g, int b, int a)
        {
            if (x < 0 || x >= w || y < 0 || y >= h || a <= 2) return;
            BlendPixelOver(pixels, y * w + x, r, g, b, a);
        }

        private static unsafe void BlendPixelOver(uint* pixels, int idx, int r, int g, int b, int srcA)
        {
            int srcR = (r * srcA) >> 8;
            int srcG = (g * srcA) >> 8;
            int srcB = (b * srcA) >> 8;

            uint dst = pixels[idx];
            if (dst == 0U)
            {
                pixels[idx] = ((uint)srcA << 24) | ((uint)srcR << 16) | ((uint)srcG << 8) | (uint)srcB;
                return;
            }

            int invA = 255 - srcA;
            int dstA = (int)((dst >> 24) & 0xFF);
            int dstR = (int)((dst >> 16) & 0xFF);
            int dstG = (int)((dst >> 8) & 0xFF);
            int dstB = (int)(dst & 0xFF);

            int outA = srcA + ((dstA * invA) >> 8);
            int outR = srcR + ((dstR * invA) >> 8);
            int outG = srcG + ((dstG * invA) >> 8);
            int outB = srcB + ((dstB * invA) >> 8);

            if (outA > 255) outA = 255;
            if (outR > outA) outR = outA;
            if (outG > outA) outG = outA;
            if (outB > outA) outB = outA;

            pixels[idx] = ((uint)outA << 24) | ((uint)outR << 16) | ((uint)outG << 8) | (uint)outB;
        }

        private static float Clamp(float val, float min, float max)
        {
            return val < min ? min : (val > max ? max : val);
        }
    }
}
