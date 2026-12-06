using System;

namespace TaskbarSnow
{
    internal enum SnowIntensity
    {
        Light = 0,
        Normal = 1,
        Blizzard = 2
    }

    internal enum DriftSize
    {
        Tiny = 0,
        Small = 1,
        Medium = 2
    }

    /// <summary>
    /// High-efficiency, zero-allocation-per-frame snow particle &amp; snowdrift simulation
    /// with premultiplied ARGB32 software rasterization for UpdateLayeredWindow.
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

        private const int MaxFlakesCapacity = 600;

        private readonly Snowflake[] _flakes = new Snowflake[MaxFlakesCapacity];
        private int _activeFlakes;

        private int _width;
        private int _height;

        private float[] _driftHeight = new float[0];
        private float[] _driftCap = new float[0];
        private float[] _driftNoise = new float[0];

        private readonly Random _rng;
        private float _elapsedTime;
        private float _windVelocity;
        private float _capScale = 0.23f;

        private SnowIntensity _intensity = SnowIntensity.Normal;
        private DriftSize _driftSize = DriftSize.Small;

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

        public void Configure(SnowIntensity intensity, DriftSize driftSize)
        {
            bool intensityChanged = _intensity != intensity;
            bool driftChanged = _driftSize != driftSize;

            _intensity = intensity;
            _driftSize = driftSize;

            switch (driftSize)
            {
                case DriftSize.Tiny:
                    _capScale = 0.15f;
                    break;
                case DriftSize.Medium:
                    _capScale = 0.32f;
                    break;
                default:
                    _capScale = 0.23f;
                    break;
            }

            if (_width > 0 && _height > 0)
            {
                if (intensityChanged)
                    UpdateActiveFlakeCount(false);
                if (driftChanged)
                    RebuildDriftCaps();
            }
        }

        public void Resize(int width, int height)
        {
            if (width <= 0 || height <= 0)
                return;

            bool firstInit = (_width == 0 || _height == 0);
            float[] oldHeight = _driftHeight;
            int oldWidth = _width;

            _width = width;
            _height = height;

            _driftHeight = new float[width];
            _driftCap = new float[width];
            _driftNoise = new float[width];

            // Generate smooth multi-frequency organic noise profile for natural separate snowdrifts
            float p1 = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float p2 = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float p3 = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float p4 = (float)(_rng.NextDouble() * Math.PI * 2.0);

            for (int x = 0; x < width; x++)
            {
                float nx = x / (float)Math.Max(1, width);
                // Multi-octave organic mounds ("malutkie zaspy") with distinct pillowy hills & valleys
                float w1 = (float)Math.Sin(nx * Math.PI * 9.0 + p1) * 0.40f;
                float w2 = (float)Math.Sin(nx * Math.PI * 21.0 + p2) * 0.30f;
                float w3 = (float)Math.Sin(nx * Math.PI * 43.0 + p3) * 0.20f;
                float w4 = (float)Math.Sin(nx * Math.PI * 79.0 + p4) * 0.10f;

                float raw = 0.50f + 0.50f * (w1 + w2 + w3 + w4);
                // Curve contrast so peaks are plump little drifts and troughs dip close to taskbar floor
                float combined = raw * raw * (1.35f - 0.35f * raw);
                if (combined < 0.08f) combined = 0.08f;
                else if (combined > 1.0f) combined = 1.0f;

                // Taper very slightly at extreme left/right screen edges
                float edgeFade = 1.0f;
                if (x < 12) edgeFade = 0.35f + 0.65f * (x / 12f);
                else if (x > width - 13) edgeFade = 0.35f + 0.65f * ((width - 1 - x) / 12f);

                _driftNoise[x] = combined * edgeFade;
            }

            RebuildDriftCaps();

            // Preserve existing snowdrift shape smoothly across monitor/DPI resizes
            if (!firstInit && oldWidth > 0 && oldHeight.Length == oldWidth)
            {
                for (int x = 0; x < width; x++)
                {
                    int srcX = (int)((long)x * oldWidth / width);
                    if (srcX >= oldWidth) srcX = oldWidth - 1;
                    float h = oldHeight[srcX];
                    if (h > _driftCap[x]) h = _driftCap[x];
                    _driftHeight[x] = h;
                }
            }

            UpdateActiveFlakeCount(firstInit);
        }

        public void ClearDrifts()
        {
            for (int x = 0; x < _driftHeight.Length; x++)
                _driftHeight[x] = 0f;
        }

        private void RebuildDriftCaps()
        {
            float maxPixels = Math.Max(4.5f, Math.Min(_height * _capScale, _height * 0.42f));
            for (int x = 0; x < _width; x++)
                _driftCap[x] = _driftNoise[x] * maxPixels;
        }

        private void UpdateActiveFlakeCount(bool scatterVertically)
        {
            float densityPer1000Px;
            switch (_intensity)
            {
                case SnowIntensity.Light:
                    densityPer1000Px = 34f;
                    break;
                case SnowIntensity.Blizzard:
                    densityPer1000Px = 115f;
                    break;
                default:
                    densityPer1000Px = 64f;
                    break;
            }

            int target = (int)Math.Round(_width * densityPer1000Px / 1000.0);
            if (target < 18) target = 18;
            if (target > MaxFlakesCapacity) target = MaxFlakesCapacity;

            int oldCount = _activeFlakes;
            _activeFlakes = target;

            if (scatterVertically)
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
            // Distribute across 3 depth layers: 40% far, 40% mid, 20% near
            int roll = _rng.Next(100);
            byte layer;
            if (roll < 40) layer = 0;
            else if (roll < 80) layer = 1;
            else layer = 2;

            f.Layer = layer;
            float speedScale = _intensity == SnowIntensity.Blizzard ? 1.38f :
                               (_intensity == SnowIntensity.Light ? 0.85f : 1.0f);

            // Scale vertical speed lightly with taskbar height (for HiDPI consistency)
            float dpiScale = Math.Max(0.85f, _height / 48.0f);

            if (layer == 0)
            {
                f.Radius = (0.85f + (float)_rng.NextDouble() * 0.40f) * dpiScale;
                f.Vy = (9.5f + (float)_rng.NextDouble() * 5.0f) * speedScale * dpiScale;
                f.BaseAlpha = (byte)(120 + _rng.Next(45));
                f.SwayAmp = 4.5f * dpiScale;
            }
            else if (layer == 1)
            {
                f.Radius = (1.25f + (float)_rng.NextDouble() * 0.50f) * dpiScale;
                f.Vy = (14.0f + (float)_rng.NextDouble() * 6.5f) * speedScale * dpiScale;
                f.BaseAlpha = (byte)(170 + _rng.Next(50));
                f.SwayAmp = 7.5f * dpiScale;
            }
            else
            {
                f.Radius = (1.70f + (float)_rng.NextDouble() * 0.55f) * dpiScale;
                f.Vy = (19.0f + (float)_rng.NextDouble() * 8.0f) * speedScale * dpiScale;
                f.BaseAlpha = (byte)(215 + _rng.Next(40));
                f.SwayAmp = 10.5f * dpiScale;
            }

            f.X = (float)(_rng.NextDouble() * _width);
            f.Y = randomY
                ? (float)(_rng.NextDouble() * _height)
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

            // Clamp dt to avoid giant jumps after sleep/pause
            if (dt > 0.1f) dt = 0.1f;
            if (dt < 0.001f) dt = 0.001f;

            _elapsedTime += dt;

            // Smooth, gentle shifting winter wind
            float windStrength = _intensity == SnowIntensity.Blizzard ? 26.0f :
                                 (_intensity == SnowIntensity.Light ? 7.5f : 13.0f);
            _windVelocity = (float)(
                Math.Sin(_elapsedTime * 0.17) * 0.65 +
                Math.Sin(_elapsedTime * 0.41 + 1.3) * 0.35) * windStrength;

            // Optional cursor breeze impulse calculation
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
                    if (distSq > 2.25f) // moved > 1.5 px
                    {
                        breezeVx = Clamp(dx / dt, -260f, 260f);
                        breezeVy = Clamp(dy / dt, -140f, 140f);
                        applyBreeze = true;

                        // Gently sweep a tiny puff of snow if cursor skims across a snowdrift
                        int cx = (int)cursorX;
                        if (cx >= 0 && cx < _width)
                        {
                            float driftTop = (_height - 1) - _driftHeight[cx];
                            if (cursorY >= driftTop - 7f)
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

            float breezeRadius = Math.Max(34f, _height * 0.85f);
            float breezeRadiusSq = breezeRadius * breezeRadius;
            float bottomLimit = _height - 1.0f;

            // Update all active snowflakes
            for (int i = 0; i < _activeFlakes; i++)
            {
                Snowflake f = _flakes[i];

                float sway = (float)Math.Sin(_elapsedTime * f.SwayFreq + f.Phase) * f.SwayAmp;
                float layerWindFactor = 0.55f + f.Layer * 0.25f;

                // Relax extra impulse velocity smoothly back to 0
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

                // Horizontal wrap-around seamlessly across the taskbar
                if (f.X < -4f) f.X += _width + 8f;
                else if (f.X >= _width + 4f) f.X -= _width + 8f;

                // Check landing on snowdrift surface
                int ix = (int)f.X;
                if (ix < 0) ix = 0;
                else if (ix >= _width) ix = _width - 1;

                float surfaceY = bottomLimit - _driftHeight[ix];
                if (f.Y >= surfaceY)
                {
                    DepositSnow(ix, f.Radius);
                    RespawnFlake(ref f, false);
                }

                _flakes[i] = f;
            }

            // Relax snowdrift slopes (angle-of-repose avalanche pass) + gentle equilibrium melt
            RelaxDrifts(dt);
        }

        private void DepositSnow(int centerX, float radius)
        {
            // Organic snow accumulation per flake so tiny drifts build visibly over ~30-60s
            float mass = (0.36f + radius * 0.24f);
            const int kernelRadius = 6;

            for (int dx = -kernelRadius; dx <= kernelRadius; dx++)
            {
                int x = centerX + dx;
                if (x < 0 || x >= _width) continue;

                // Smooth bell-shaped kernel
                float norm = dx / (float)(kernelRadius + 1);
                float weight = (1.0f - norm * norm);
                weight *= weight;

                float cap = _driftCap[x];
                float cur = _driftHeight[x];
                if (cur < cap)
                {
                    // Soft saturation as mound approaches its natural wind-sculpted cap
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

            // Left-to-right avalanche relaxation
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

            // Right-to-left pass keeps mounds symmetrical & silky smooth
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

            // Extremely gentle sublimation/cap-trimming so drifts subtly breathe over long uptime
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

        /// <summary>
        /// Renders snowdrifts and anti-aliased snowflakes directly into the 32-bit
        /// premultiplied BGRA DIB pixel buffer. Zero heap allocations.
        /// </summary>
        public unsafe void Render(IntPtr dibBitsPtr)
        {
            if (dibBitsPtr == IntPtr.Zero || _width <= 0 || _height <= 0)
                return;

            uint* pixels = (uint*)dibBitsPtr;
            int totalPixels = _width * _height;

            // Ultra-fast 64-bit buffer clear (~0.02 ms for 1920x48)
            ulong* p64 = (ulong*)pixels;
            int count64 = totalPixels >> 1;
            for (int i = 0; i < count64; i++)
                p64[i] = 0UL;
            if ((totalPixels & 1) != 0)
                pixels[totalPixels - 1] = 0U;

            // 1. Render pillowy tiny snowdrifts along bottom edge
            RenderDrifts(pixels);

            // 2. Render soft anti-aliased falling snowflakes on top
            RenderSnowflakes(pixels);
        }

        private unsafe void RenderDrifts(uint* pixels)
        {
            int w = _width;
            int h = _height;
            int bottomY = h - 1;

            for (int x = 0; x < w; x++)
            {
                float driftH = _driftHeight[x];
                if (driftH < 0.08f)
                    continue;

                // Estimate local horizontal slope for subtle 3D winter lighting
                float hLeft = x > 0 ? _driftHeight[x - 1] : driftH;
                float hRight = x < w - 1 ? _driftHeight[x + 1] : driftH;
                float slope = (hRight - hLeft) * 0.5f; // positive = rising right (lit from top-left)
                float shadeShift = Clamp(slope * 18f, -14f, 10f);

                float topYf = bottomY - driftH;
                if (topYf < 0f) topYf = 0f;

                int yTop = (int)Math.Floor(topYf);
                float frac = 1.0f - (topYf - yTop); // coverage of top edge pixel [0..1]

                // Subtle 1px cool contrast halo right above crest so snow stays legible on light taskbars
                int yHalo = yTop - 1;
                if (yHalo >= 0)
                {
                    int haloA = (int)(62f * frac);
                    if (haloA > 1)
                    {
                        // Cool translucent slate-blue rim (#6488B2 premultiplied)
                        int r = (100 * haloA) >> 8;
                        int g = (136 * haloA) >> 8;
                        int b = (178 * haloA) >> 8;
                        pixels[yHalo * w + x] = ((uint)haloA << 24) | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
                    }
                }

                // Anti-aliased top snow crest pixel
                if (yTop >= 0 && yTop < h)
                {
                    int a = (int)(238f * frac);
                    if (a > 0)
                    {
                        int r = (255 * a) >> 8;
                        int g = (255 * a) >> 8;
                        int b = (255 * a) >> 8;
                        pixels[yTop * w + x] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
                    }
                }

                // Interior snowdrift pixels with soft vertical icy-blue gradient
                float invDriftH = driftH > 0.5f ? (1.0f / driftH) : 1.0f;
                for (int y = yTop + 1; y < h; y++)
                {
                    float depth = (y - topYf) * invDriftH; // 0 at top crest -> 1 at bottom
                    if (depth > 1f) depth = 1f;

                    // Crisp bright snow at top, gentle cool icy shadow near taskbar bottom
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
        }

        private unsafe void RenderSnowflakes(uint* pixels)
        {
            int w = _width;
            int h = _height;
            float fadeZone = Math.Min(11f, h * 0.24f);

            for (int i = 0; i < _activeFlakes; i++)
            {
                Snowflake f = _flakes[i];

                // Smooth fade-in at top edge of taskbar so flakes never pop abruptly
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

                        // Smoothstep radial softness for natural crystalline glow
                        cov = cov * cov * (3f - 2f * cov);

                        int srcA = (int)(maxAlpha * cov);
                        if (srcA <= 2) continue;

                        int srcR = (flakeR * srcA) >> 8;
                        int srcG = (flakeG * srcA) >> 8;
                        int srcB = (flakeB * srcA) >> 8;

                        int idx = rowOffset + px;
                        uint dst = pixels[idx];
                        if (dst == 0U)
                        {
                            pixels[idx] = ((uint)srcA << 24) | ((uint)srcR << 16) | ((uint)srcG << 8) | (uint)srcB;
                        }
                        else
                        {
                            // Premultiplied Porter-Duff Source-Over compositing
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
                    }
                }
            }
        }

        private static float Clamp(float val, float min, float max)
        {
            return val < min ? min : (val > max ? max : val);
        }
    }
}
