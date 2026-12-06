using System;

namespace TaskbarSnow
{
    /// <summary>
    /// Zero-allocation-per-frame festive Christmas lights garland renderer with
    /// physically-inspired wide atmospheric light cast, luminous inner corona,
    /// incandescent filament core, optical star-flares, 4 palettes, and 4 animations.
    /// Uses a precomputed squared-distance LUT (zero Math.Sqrt per glow pixel) for ultra-low CPU.
    /// </summary>
    internal sealed class LightsEngine
    {
        private struct Bulb
        {
            public float X;
            public float Y;
            public byte R;
            public byte G;
            public byte B;
            public float Phase;
            public float BreathSpeed;
            public float Flash;         // 0..1 bright sparkle surge
            public float FlashCooldown;
        }

        private const int MaxBulbs = 280;
        private const int LutSize = 256;

        // Precomputed light falloff LUT indexed by normalized d^2 in [0..1]
        private static readonly float[] WideLightLut = BuildWideLightLut();
        private static readonly float[] HotCoreLut = BuildHotCoreLut();

        // 4 curated luminous palettes (5 colors each, RGB)
        private static readonly byte[, ,] Palettes = new byte[4, 5, 3]
        {
            // 0: Classic festive warm multi-color
            {
                { 255,  54,  68 }, // Ruby Red
                { 255, 188,  46 }, // Golden Amber
                {  42, 236, 118 }, // Emerald Green
                {  56, 168, 255 }, // Ice Blue
                { 255,  78, 198 }  // Berry Pink
            },
            // 1: Warm White fairy lights (cozy incandescent gold)
            {
                { 255, 226, 154 },
                { 255, 206, 114 },
                { 255, 240, 194 },
                { 255, 196,  92 },
                { 255, 232, 168 }
            },
            // 2: Icy Arctic winter palette
            {
                {  88, 212, 255 }, // Glacier Cyan
                { 225, 246, 255 }, // Frost White
                {  74, 146, 255 }, // Deep Arctic Blue
                { 148, 244, 255 }, // Ice Mint
                { 168, 152, 255 }  // Aurora Violet
            },
            // 3: Vivid Neon palette
            {
                {   0, 242, 255 }, // Electric Cyan
                { 255,  32, 188 }, // Hot Magenta
                { 126, 255,  56 }, // Neon Lime
                { 255, 168,   0 }, // Electric Amber
                { 168,  72, 255 }  // Ultraviolet
            }
        };

        private readonly Bulb[] _bulbs = new Bulb[MaxBulbs];
        private int _bulbCount;

        private int _width;
        private int _height;
        private int _topY;
        private int _refTaskbarHeight = 48;
        private float[] _wireY = new float[0];

        private LightsPalette _palette = LightsPalette.Classic;
        private LightsAnimation _animation = LightsAnimation.Twinkle;
        private int _density = 50; // 10..100
        private int _glow = 75;    // 10..100
        private int _speed = 45;   // 10..100

        private readonly Random _rng;
        private float _elapsed;
        private float _nextGlobalFlashTimer = 0.55f;

        public LightsEngine(int seed)
        {
            _rng = new Random(seed ^ 0x2C1B3C6D);
        }

        private static float[] BuildWideLightLut()
        {
            float[] lut = new float[LutSize];
            for (int i = 0; i < LutSize; i++)
            {
                float d2 = i / (float)(LutSize - 1); // normalized r^2 [0..1]
                // Smooth inverse-square + Gaussian atmospheric spill tapering cleanly to 0 at boundary
                float invSq = 1.0f / (1.0f + 9.5f * d2);
                float window = (1.0f - d2);
                window *= window;
                lut[i] = invSq * window;
            }
            lut[LutSize - 1] = 0f;
            return lut;
        }

        private static float[] BuildHotCoreLut()
        {
            float[] lut = new float[LutSize];
            for (int i = 0; i < LutSize; i++)
            {
                float d2 = i / (float)(LutSize - 1);
                lut[i] = (float)Math.Exp(-24.0 * d2) * (1.0f - d2);
            }
            lut[LutSize - 1] = 0f;
            return lut;
        }

        public void Configure(AppConfig config)
        {
            bool paletteChanged = (_palette != config.LightsPalette);
            bool densityChanged = (_density != config.LightsDensity);

            _palette = config.LightsPalette;
            _animation = config.LightsAnimation;
            _density = config.LightsDensity;
            _glow = config.LightsGlow;
            _speed = config.LightsSpeed;

            if (_width > 0 && _height > 0)
            {
                if (densityChanged)
                    RebuildBulbs();
                else if (paletteChanged)
                    ApplyPaletteColors();
            }
        }

        public void Resize(int width, int height, int lightsTopY, int referenceTaskbarHeight)
        {
            if (width <= 4 || height <= 4 || width > 16384 || height > 16384)
                return;

            _width = width;
            _height = height;
            _topY = Math.Max(0, Math.Min(lightsTopY, height - 12));
            _refTaskbarHeight = Math.Max(24, referenceTaskbarHeight);

            float dpi = Clamp(_refTaskbarHeight / 48.0f, 0.75f, 2.2f);
            float swagSpan = 128.0f * dpi;
            float swagSag = Math.Min(_refTaskbarHeight * 0.24f, 11.5f * dpi);

            _wireY = new float[width];
            for (int x = 0; x < width; x++)
            {
                float local = (x % swagSpan) / swagSpan;
                float sag = 4.0f * local * (1.0f - local);
                _wireY[x] = _topY + 1.2f * dpi + sag * swagSag;
            }

            RebuildBulbs();
        }

        private void RebuildBulbs()
        {
            if (_width <= 4 || _wireY.Length != _width)
                return;

            float dpi = Clamp(_refTaskbarHeight / 48.0f, 0.75f, 2.2f);
            // Density 10% -> wide ~76px spacing; 50% -> ~36px spacing; 100% -> lush ~18px spacing
            float t = Clamp((_density - 10f) / 90f, 0f, 1f);
            float spacing = (76.0f - t * 58.0f) * dpi;

            int count = (int)Math.Round(_width / spacing);
            if (count < 4) count = 4;
            if (count > MaxBulbs) count = MaxBulbs;
            _bulbCount = count;

            float stepX = _width / (float)count;
            int pIdx = (int)_palette;
            if (pIdx < 0 || pIdx > 3) pIdx = 0;

            for (int i = 0; i < count; i++)
            {
                float bx = (i + 0.5f) * stepX;
                int ix = (int)bx;
                if (ix < 0) ix = 0;
                else if (ix >= _width) ix = _width - 1;

                int cIdx = i % 5;
                Bulb b = new Bulb();
                b.X = bx;
                b.Y = _wireY[ix] + 3.4f * dpi;
                b.R = Palettes[pIdx, cIdx, 0];
                b.G = Palettes[pIdx, cIdx, 1];
                b.B = Palettes[pIdx, cIdx, 2];
                b.Phase = (float)(_rng.NextDouble() * Math.PI * 2.0);
                b.BreathSpeed = 1.15f + (float)_rng.NextDouble() * 0.95f;
                b.Flash = 0f;
                b.FlashCooldown = (float)(_rng.NextDouble() * 1.5);
                _bulbs[i] = b;
            }
        }

        private void ApplyPaletteColors()
        {
            int pIdx = (int)_palette;
            if (pIdx < 0 || pIdx > 3) pIdx = 0;
            for (int i = 0; i < _bulbCount; i++)
            {
                int cIdx = i % 5;
                Bulb b = _bulbs[i];
                b.R = Palettes[pIdx, cIdx, 0];
                b.G = Palettes[pIdx, cIdx, 1];
                b.B = Palettes[pIdx, cIdx, 2];
                _bulbs[i] = b;
            }
        }

        public void Update(float dt, bool mouseBreeze, bool cursorInside, float cursorX, float cursorY)
        {
            if (_bulbCount <= 0)
                return;

            if (dt > 0.1f) dt = 0.1f;
            if (dt < 0.001f) dt = 0.001f;

            // Speed factor from LightsSpeed slider (10..100 -> 0.35x .. 2.35x)
            float speedMul = 0.35f + (_speed / 100.0f) * 2.0f;
            _elapsed += dt * speedMul;

            // Periodic random bright sparkle surge (frequent in Twinkle, gentle/rare in Steady & others)
            _nextGlobalFlashTimer -= dt * speedMul;
            if (_nextGlobalFlashTimer <= 0f)
            {
                int idx = _rng.Next(_bulbCount);
                Bulb pick = _bulbs[idx];
                if (pick.Flash < 0.25f)
                {
                    pick.Flash = 1.0f;
                    _bulbs[idx] = pick;
                }

                if (_animation == LightsAnimation.Twinkle)
                    _nextGlobalFlashTimer = 0.35f + (float)_rng.NextDouble() * 0.95f;
                else if (_animation == LightsAnimation.Steady)
                    _nextGlobalFlashTimer = 1.40f + (float)_rng.NextDouble() * 2.20f;
                else
                    _nextGlobalFlashTimer = 0.75f + (float)_rng.NextDouble() * 1.50f;
            }

            float hoverRadius = Math.Max(24f, _refTaskbarHeight * 0.60f);
            float hoverRadiusSq = hoverRadius * hoverRadius;

            for (int i = 0; i < _bulbCount; i++)
            {
                Bulb b = _bulbs[i];

                if (b.Flash > 0f)
                {
                    b.Flash -= dt * (1.25f * Math.Max(0.6f, speedMul * 0.85f));
                    if (b.Flash < 0f) b.Flash = 0f;
                }

                if (b.FlashCooldown > 0f)
                    b.FlashCooldown -= dt;

                if (mouseBreeze && cursorInside && b.FlashCooldown <= 0f)
                {
                    float dx = b.X - cursorX;
                    float dy = b.Y - cursorY;
                    if (dx * dx + dy * dy < hoverRadiusSq)
                    {
                        b.Flash = 1.0f;
                        b.FlashCooldown = 0.75f;
                    }
                }

                _bulbs[i] = b;
            }
        }

        private float ComputeBulbIntensity(int i, Bulb b)
        {
            switch (_animation)
            {
                case LightsAnimation.Wave:
                    {
                        // Smooth glowing wave sweeping cleanly across the taskbar
                        float wave = 0.5f + 0.5f * (float)Math.Sin(_elapsed * 2.6f - i * 0.48f);
                        wave = wave * wave;
                        return 0.32f + 0.82f * wave;
                    }
                case LightsAnimation.Alternate:
                    {
                        // Classic warm alternating even/odd holiday pulse
                        float s = (float)Math.Sin(_elapsed * 2.4f);
                        float group = ((i & 1) == 0) ? s : -s;
                        float norm = 0.5f + 0.5f * group;
                        norm = norm * norm * (3f - 2f * norm);
                        return 0.22f + 0.92f * norm;
                    }
                case LightsAnimation.Steady:
                    {
                        // Rich steady warm glow with subtle organic filament shimmer
                        return 0.86f + 0.08f * (float)Math.Sin(_elapsed * 1.3f + b.Phase);
                    }
                default: // Twinkle
                    {
                        return 0.58f + 0.30f * (float)Math.Sin(_elapsed * b.BreathSpeed + b.Phase);
                    }
            }
        }

        /// <summary>
        /// Renders the draped cord, realistic wide atmospheric light cast onto the taskbar,
        /// luminous inner bloom, glowing glass bulbs, and bright optical star-flares.
        /// Zero heap allocations.
        /// </summary>
        public unsafe void Render(IntPtr dibBitsPtr, int width, int height)
        {
            if (dibBitsPtr == IntPtr.Zero || width != _width || height != _height || _wireY.Length != width)
                return;

            uint* pixels = (uint*)dibBitsPtr;
            float dpi = Clamp(_refTaskbarHeight / 48.0f, 0.75f, 2.2f);
            float glowFactor = 0.25f + (_glow / 100.0f) * 1.15f; // 0.36 .. 1.40

            // 1. Render anti-aliased draped pine-green wire cord
            for (int x = 0; x < width; x++)
            {
                float wy = _wireY[x];
                int y0 = (int)Math.Floor(wy);
                float frac = wy - y0;

                PlotOver(pixels, width, height, x, y0 - 1, 68, 88, 74, (int)(65f * (1f - frac)));
                PlotOver(pixels, width, height, x, y0, 22, 34, 28, (int)(225f * (1f - frac * 0.45f)));
                PlotOver(pixels, width, height, x, y0 + 1, 22, 34, 28, (int)(210f * (0.45f + frac * 0.55f)));
            }

            // 2. Render wide atmospheric light pools + hot luminous corona (realistic emitted light cast!)
            for (int i = 0; i < _bulbCount; i++)
            {
                Bulb b = _bulbs[i];
                float baseInt = ComputeBulbIntensity(i, b);
                float flashCurve = b.Flash * b.Flash;
                float intensity = baseInt + flashCurve * 0.95f;

                // Wide physical light cast radius (up to ~42px on 100% glow / during flash!)
                float castR = (15.0f + (_glow * 0.22f) + flashCurve * 13.0f) * dpi;
                float castRSq = castR * castR;
                float invCastRSq = 1.0f / Math.Max(1f, castRSq);

                // Slightly bias light center downward by +2.5px so light pools warmly onto the taskbar surface
                float lightCx = b.X;
                float lightCy = b.Y + 2.5f * dpi;

                int minX = Math.Max(0, (int)Math.Floor(lightCx - castR));
                int maxX = Math.Min(width - 1, (int)Math.Ceiling(lightCx + castR));
                int minY = Math.Max(0, (int)Math.Floor(lightCy - castR * 0.85f));
                int maxY = Math.Min(height - 1, (int)Math.Ceiling(lightCy + castR));

                float spillScale = 145.0f * glowFactor * intensity;
                float coreScale = 230.0f * glowFactor * (intensity + flashCurve * 0.65f);

                for (int py = minY; py <= maxY; py++)
                {
                    float dy = py - lightCy;
                    float dySq = dy * dy;
                    int row = py * width;

                    for (int px = minX; px <= maxX; px++)
                    {
                        float dx = px - lightCx;
                        float dSq = dx * dx + dySq;
                        if (dSq >= castRSq) continue;

                        int lutIdx = (int)(dSq * invCastRSq * (LutSize - 1));
                        if (lutIdx >= LutSize) continue;

                        float wideVal = WideLightLut[lutIdx];
                        float coreVal = HotCoreLut[lutIdx];

                        // Smooth photographic Reinhard roll-off so bright bulbs never clip into a flat disc
                        float rawEnergy = wideVal * spillScale + coreVal * coreScale;
                        if (rawEnergy <= 2.5f) continue;
                        int a = (int)((242.0f * rawEnergy) / (rawEnergy + 165.0f));
                        if (a <= 2) continue;

                        float hotMix = coreVal * (0.50f + flashCurve * 0.45f);
                        if (hotMix > 0.88f) hotMix = 0.88f;

                        int r = b.R + (int)((255 - b.R) * hotMix);
                        int g = b.G + (int)((255 - b.G) * hotMix);
                        int bl = b.B + (int)((255 - b.B) * hotMix);

                        BlendLuminous(pixels, row + px, r, g, bl, a);
                    }
                }
            }

            // 3. Render metallic sockets, glowing glass bulbs, and crisp star-flare bursts ON TOP of light pools
            for (int i = 0; i < _bulbCount; i++)
            {
                Bulb b = _bulbs[i];
                float baseInt = ComputeBulbIntensity(i, b);
                float flashCurve = b.Flash * b.Flash;
                float coreHot = Clamp(0.28f + baseInt * 0.35f + flashCurve * 0.65f, 0f, 1f);

                // Socket cap attaching bulb to cord
                int sx = (int)Math.Round(b.X);
                int sy = (int)Math.Round(b.Y - 2.7f * dpi);
                PlotOver(pixels, width, height, sx - 1, sy, 42, 52, 46, 235);
                PlotOver(pixels, width, height, sx, sy, 74, 88, 78, 250);
                PlotOver(pixels, width, height, sx + 1, sy, 42, 52, 46, 235);

                // Teardrop / oval glowing glass bulb
                float bulbRx = 2.15f * dpi;
                float bulbRy = 3.0f * dpi;
                int bx0 = Math.Max(0, (int)Math.Floor(b.X - bulbRx - 1));
                int bx1 = Math.Min(width - 1, (int)Math.Ceiling(b.X + bulbRx + 1));
                int by0 = Math.Max(0, (int)Math.Floor(b.Y - bulbRy - 1));
                int by1 = Math.Min(height - 1, (int)Math.Ceiling(b.Y + bulbRy + 1));

                for (int py = by0; py <= by1; py++)
                {
                    float ny = (py - b.Y) / bulbRy;
                    int row = py * width;
                    for (int px = bx0; px <= bx1; px++)
                    {
                        float nx = (px - b.X) / bulbRx;
                        float d = (float)Math.Sqrt(nx * nx + ny * ny);
                        float cov = Clamp((1.15f - d) * 2.2f, 0f, 1f);
                        if (cov <= 0.02f) continue;

                        float center = Clamp(1.0f - d * 1.05f, 0f, 1f);
                        float whiten = Clamp(center * (0.55f + coreHot * 0.45f) + flashCurve * 0.48f, 0f, 1f);

                        // Dimmer glass when bulb is at low part of wave/alternate cycle, blazing bright at peak
                        float dimScale = Clamp(0.45f + baseInt * 0.65f + flashCurve * 0.6f, 0.45f, 1.0f);
                        int r = (int)((b.R + (255 - b.R) * whiten) * dimScale);
                        int g = (int)((b.G + (255 - b.G) * whiten) * dimScale);
                        int bl = (int)((b.B + (255 - b.B) * whiten) * dimScale);
                        int a = (int)(cov * (225f + 30f * coreHot));
                        if (a > 255) a = 255;

                        PlotOverIdx(pixels, row + px, r, g, bl, a);
                    }
                }

                // Crisp optical star-flare burst when a bulb flashes brightly!
                if (flashCurve > 0.06f)
                {
                    int rayLen = (int)Math.Round((6.0f + flashCurve * 10.5f) * dpi * (0.65f + _glow * 0.005f));
                    int cx = (int)Math.Round(b.X);
                    int cy = (int)Math.Round(b.Y);

                    for (int d = 1; d <= rayLen; d++)
                    {
                        float fade = 1.0f - d / (float)(rayLen + 1);
                        fade *= fade;
                        int ra = (int)(250f * flashCurve * fade);
                        if (ra <= 4) break;

                        int rr = (int)(255 - (255 - b.R) * 0.22f);
                        int rg = (int)(255 - (255 - b.G) * 0.22f);
                        int rb = (int)(255 - (255 - b.B) * 0.22f);

                        PlotLuminous(pixels, width, height, cx - d, cy, rr, rg, rb, ra);
                        PlotLuminous(pixels, width, height, cx + d, cy, rr, rg, rb, ra);
                        PlotLuminous(pixels, width, height, cx, cy - d, rr, rg, rb, ra);
                        PlotLuminous(pixels, width, height, cx, cy + d, rr, rg, rb, ra);

                        if (d <= (rayLen >> 1))
                        {
                            int da = (int)(ra * 0.62f);
                            PlotLuminous(pixels, width, height, cx - d, cy - d, 255, 255, 255, da);
                            PlotLuminous(pixels, width, height, cx + d, cy - d, 255, 255, 255, da);
                            PlotLuminous(pixels, width, height, cx - d, cy + d, 255, 255, 255, da);
                            PlotLuminous(pixels, width, height, cx + d, cy + d, 255, 255, 255, da);
                        }
                    }
                }
            }
        }

        private static unsafe void PlotOver(uint* pixels, int w, int h, int x, int y, int r, int g, int b, int a)
        {
            if (x < 0 || x >= w || y < 0 || y >= h || a <= 2) return;
            PlotOverIdx(pixels, y * w + x, r, g, b, a);
        }

        private static unsafe void PlotOverIdx(uint* pixels, int idx, int r, int g, int b, int srcA)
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

        private static unsafe void PlotLuminous(uint* pixels, int w, int h, int x, int y, int r, int g, int b, int a)
        {
            if (x < 0 || x >= w || y < 0 || y >= h || a <= 2) return;
            BlendLuminous(pixels, y * w + x, r, g, b, a);
        }

        private static unsafe void BlendLuminous(uint* pixels, int idx, int r, int g, int b, int srcA)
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
            int outR = dstR + srcR;
            int outG = dstG + srcG;
            int outB = dstB + srcB;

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
