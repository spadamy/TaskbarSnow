using System;

namespace TaskbarSnow
{
    /// <summary>
    /// Zero-allocation-per-frame festive Christmas lights garland renderer for the Windows taskbar.
    /// Draws a gently draped dark-pine cord with hanging glowing glass bulbs, gentle breathing
    /// animation, occasional bright star-flash sparkles, and subtle cursor-brush shimmer.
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
            public float FlashCooldown; // seconds until next random flash eligible
        }

        private const int MaxBulbs = 256;

        // Classic warm festive bulb palette
        private static readonly byte[,] Palette = new byte[,]
        {
            { 255,  62,  76 }, // Warm Ruby Red
            { 255, 194,  58 }, // Warm Golden Amber
            {  52, 232, 128 }, // Festive Emerald Green
            {  72, 174, 255 }, // Winter Ice Blue
            { 255,  96, 206 }  // Cozy Berry Pink
        };

        private readonly Bulb[] _bulbs = new Bulb[MaxBulbs];
        private int _bulbCount;

        private int _width;
        private int _height;
        private int _topY;
        private int _refTaskbarHeight = 48;
        private float[] _wireY = new float[0];

        private readonly Random _rng;
        private float _elapsed;
        private float _nextGlobalFlashTimer = 0.6f;

        public LightsEngine(int seed)
        {
            _rng = new Random(seed ^ 0x2C1B3C6D);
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
            float swagSpan = 128.0f * dpi; // horizontal width of each gentle catenary swag arc
            float swagSag = Math.Min(_refTaskbarHeight * 0.24f, 11.5f * dpi);

            _wireY = new float[width];
            for (int x = 0; x < width; x++)
            {
                // Smooth repeating catenary-like arcs draped along top edge of taskbar
                float local = (x % swagSpan) / swagSpan; // 0..1
                float sag = 4.0f * local * (1.0f - local); // parabola: 0 at pins, 1 at arc midpoint
                _wireY[x] = _topY + 1.2f * dpi + sag * swagSag;
            }

            // Place bulbs evenly along the cord
            float spacing = 34.0f * dpi;
            int count = (int)(width / spacing);
            if (count < 4) count = 4;
            if (count > MaxBulbs) count = MaxBulbs;
            _bulbCount = count;

            float stepX = width / (float)count;
            for (int i = 0; i < count; i++)
            {
                float bx = (i + 0.5f) * stepX;
                int ix = (int)bx;
                if (ix < 0) ix = 0;
                else if (ix >= width) ix = width - 1;

                int cIdx = i % 5;
                Bulb b = new Bulb();
                b.X = bx;
                b.Y = _wireY[ix] + 3.2f * dpi;
                b.R = Palette[cIdx, 0];
                b.G = Palette[cIdx, 1];
                b.B = Palette[cIdx, 2];
                b.Phase = (float)(_rng.NextDouble() * Math.PI * 2.0);
                b.BreathSpeed = 1.15f + (float)_rng.NextDouble() * 0.95f;
                b.Flash = 0f;
                b.FlashCooldown = (float)(_rng.NextDouble() * 2.0);
                _bulbs[i] = b;
            }
        }

        public void Update(float dt, bool mouseBreeze, bool cursorInside, float cursorX, float cursorY)
        {
            if (_bulbCount <= 0)
                return;

            if (dt > 0.1f) dt = 0.1f;
            if (dt < 0.001f) dt = 0.001f;

            _elapsed += dt;

            // Periodically pick a random bulb to sparkle/flash noticeably brighter!
            _nextGlobalFlashTimer -= dt;
            if (_nextGlobalFlashTimer <= 0f)
            {
                int idx = _rng.Next(_bulbCount);
                Bulb pick = _bulbs[idx];
                if (pick.Flash < 0.25f)
                {
                    pick.Flash = 1.0f;
                    _bulbs[idx] = pick;
                }
                // Next bright sparkle in 0.45..1.55 seconds (cozy, never manic)
                _nextGlobalFlashTimer = 0.45f + (float)_rng.NextDouble() * 1.10f;
            }

            float hoverRadius = Math.Max(22f, _refTaskbarHeight * 0.55f);
            float hoverRadiusSq = hoverRadius * hoverRadius;

            for (int i = 0; i < _bulbCount; i++)
            {
                Bulb b = _bulbs[i];

                // Smooth exponential decay of bright sparkle flash
                if (b.Flash > 0f)
                {
                    b.Flash -= dt * 1.45f;
                    if (b.Flash < 0f) b.Flash = 0f;
                }

                if (b.FlashCooldown > 0f)
                    b.FlashCooldown -= dt;

                // Subtle festive sparkle when cursor brushes near a bulb
                if (mouseBreeze && cursorInside && b.FlashCooldown <= 0f)
                {
                    float dx = b.X - cursorX;
                    float dy = b.Y - cursorY;
                    if (dx * dx + dy * dy < hoverRadiusSq)
                    {
                        b.Flash = 0.95f;
                        b.FlashCooldown = 0.85f;
                    }
                }

                _bulbs[i] = b;
            }
        }

        /// <summary>
        /// Renders the draped wire, sockets, bulbs, warm halos, and star-flash sparkles
        /// directly onto the premultiplied ARGB32 buffer. Zero heap allocations.
        /// </summary>
        public unsafe void Render(IntPtr dibBitsPtr, int width, int height)
        {
            if (dibBitsPtr == IntPtr.Zero || width != _width || height != _height || _wireY.Length != width)
                return;

            uint* pixels = (uint*)dibBitsPtr;
            float dpi = Clamp(_refTaskbarHeight / 48.0f, 0.75f, 2.2f);

            // 1. Render anti-aliased draped pine-green wire cord
            for (int x = 0; x < width; x++)
            {
                float wy = _wireY[x];
                int y0 = (int)Math.Floor(wy);
                float frac = wy - y0;

                // Subtle 1px outer highlight/shadow contrast so cord is visible on both dark & light taskbars
                PlotOver(pixels, width, height, x, y0 - 1, 74, 96, 82, (int)(70f * (1f - frac)));
                PlotOver(pixels, width, height, x, y0, 26, 40, 32, (int)(225f * (1f - frac * 0.45f)));
                PlotOver(pixels, width, height, x, y0 + 1, 26, 40, 32, (int)(210f * (0.45f + frac * 0.55f)));
            }

            // 2. Render each bulb: soft warm radial bloom -> metallic socket -> glass bulb -> bright star-flash
            for (int i = 0; i < _bulbCount; i++)
            {
                Bulb b = _bulbs[i];

                // Gentle breathing glow + occasional bright sparkle surge
                float breath = 0.62f + 0.24f * (float)Math.Sin(_elapsed * b.BreathSpeed + b.Phase);
                float flashCurve = b.Flash * b.Flash; // crisp punchy peak, smooth fade
                float intensity = breath + flashCurve * 0.85f;

                // Outer soft colored glow halo (expands gracefully when flashing!)
                float glowR = (7.5f + flashCurve * 6.5f) * dpi;
                int minX = Math.Max(0, (int)Math.Floor(b.X - glowR));
                int maxX = Math.Min(width - 1, (int)Math.Ceiling(b.X + glowR));
                int minY = Math.Max(0, (int)Math.Floor(b.Y - glowR));
                int maxY = Math.Min(height - 1, (int)Math.Ceiling(b.Y + glowR));

                float invGlowR = 1.0f / Math.Max(1f, glowR);
                float glowStrength = (0.36f + flashCurve * 0.44f);

                for (int py = minY; py <= maxY; py++)
                {
                    float dy = py - b.Y;
                    float dySq = dy * dy;
                    int row = py * width;
                    for (int px = minX; px <= maxX; px++)
                    {
                        float dx = px - b.X;
                        float dSq = dx * dx + dySq;
                        if (dSq >= glowR * glowR) continue;

                        float t = 1.0f - (float)Math.Sqrt(dSq) * invGlowR;
                        float falloff = t * t * t;
                        int a = (int)(255f * glowStrength * falloff * intensity);
                        if (a <= 2) continue;
                        if (a > 215) a = 215;

                        // Additive-like luminous blend for warm realistic light bloom
                        BlendLuminous(pixels, row + px, b.R, b.G, b.B, a);
                    }
                }

                // Tiny dark socket cap attaching bulb to cord
                int sx = (int)Math.Round(b.X);
                int sy = (int)Math.Round(b.Y - 2.6f * dpi);
                PlotOver(pixels, width, height, sx - 1, sy, 46, 56, 50, 230);
                PlotOver(pixels, width, height, sx, sy, 68, 82, 74, 245);
                PlotOver(pixels, width, height, sx + 1, sy, 46, 56, 50, 230);

                // Teardrop / oval glass bulb body
                float bulbRx = 2.05f * dpi;
                float bulbRy = 2.85f * dpi;
                int bx0 = Math.Max(0, (int)Math.Floor(b.X - bulbRx - 1));
                int bx1 = Math.Min(width - 1, (int)Math.Ceiling(b.X + bulbRx + 1));
                int by0 = Math.Max(0, (int)Math.Floor(b.Y - bulbRy - 1));
                int by1 = Math.Min(height - 1, (int)Math.Ceiling(b.Y + bulbRy + 1));

                // Hot incandescent white-tinted core when bright / flashing
                float coreHot = Clamp(0.32f + flashCurve * 0.68f, 0f, 1f);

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

                        // Center of bulb glows brightest (white-hot filament core)
                        float center = Clamp(1.0f - d * 1.15f, 0f, 1f);
                        float whiten = Clamp(center * (0.45f + coreHot * 0.55f) + flashCurve * 0.45f, 0f, 1f);

                        int r = (int)(b.R + (255 - b.R) * whiten);
                        int g = (int)(b.G + (255 - b.G) * whiten);
                        int bl = (int)(b.B + (255 - b.B) * whiten);
                        int a = (int)(cov * (225f + 30f * coreHot));
                        if (a > 255) a = 255;

                        PlotOverIdx(pixels, row + px, r, g, bl, a);
                    }
                }

                // Crisp 4-point star-glint ray burst when a bulb flashes brightly!
                if (flashCurve > 0.08f)
                {
                    int rayLen = (int)Math.Round((4.5f + flashCurve * 7.5f) * dpi);
                    int cx = (int)Math.Round(b.X);
                    int cy = (int)Math.Round(b.Y);

                    for (int d = 1; d <= rayLen; d++)
                    {
                        float fade = 1.0f - d / (float)(rayLen + 1);
                        fade *= fade;
                        int ra = (int)(245f * flashCurve * fade);
                        if (ra <= 4) break;

                        int rr = (int)(255 - (255 - b.R) * 0.25f);
                        int rg = (int)(255 - (255 - b.G) * 0.25f);
                        int rb = (int)(255 - (255 - b.B) * 0.25f);

                        PlotLuminous(pixels, width, height, cx - d, cy, rr, rg, rb, ra);
                        PlotLuminous(pixels, width, height, cx + d, cy, rr, rg, rb, ra);
                        PlotLuminous(pixels, width, height, cx, cy - d, rr, rg, rb, ra);
                        PlotLuminous(pixels, width, height, cx, cy + d, rr, rg, rb, ra);

                        // Subtle shorter diagonal rays at peak flash
                        if (d <= (rayLen >> 1))
                        {
                            int da = (int)(ra * 0.58f);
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

            // Screen/additive-style luminous premultiplied blend for warm overlapping bulb glow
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

        private static float Clamp(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
