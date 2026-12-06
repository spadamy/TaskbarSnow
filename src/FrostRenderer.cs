using System;

namespace TaskbarSnow
{
    /// <summary>
    /// Procedural frozen-glass / frost texture renderer for the Windows taskbar perimeter.
    /// Generates organic corner &amp; edge frost haze, fine crystalline ice dust, and branching
    /// frost dendrites/cracks directly into a premultiplied ARGB32 DIB buffer.
    /// Rendered ONLY when taskbar size or frost intensity changes (0% CPU during animation).
    /// </summary>
    internal static class FrostRenderer
    {
        public static unsafe void RenderFrost(IntPtr dibBitsPtr, int width, int height, int frostPercent, int seed)
        {
            if (dibBitsPtr == IntPtr.Zero || width <= 4 || height <= 4 || width > 16384 || height > 16384)
                return;

            uint* pixels = (uint*)dibBitsPtr;
            int total = width * height;

            // Clear buffer
            ulong* p64 = (ulong*)pixels;
            int c64 = total >> 1;
            for (int i = 0; i < c64; i++)
                p64[i] = 0UL;
            if ((total & 1) != 0)
                pixels[total - 1] = 0U;

            if (frostPercent <= 0)
                return;

            float level = Clamp01(frostPercent / 100.0f);
            float hRef = Math.Max(24f, Math.Min(height, 96f));

            // Horizontal inward creep from left/right corners and vertical rim thickness
            float sideReach = Math.Min(width * 0.42f, hRef * (1.7f + level * 3.6f));
            float topReach = Math.Min(height * 0.48f, hRef * (0.14f + level * 0.34f));
            float botReach = Math.Min(height * 0.44f, hRef * (0.12f + level * 0.28f));

            // 1. Base frosted haze + ridged ice sheets + fine crystalline frost grain
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                float distTop = y;
                float distBot = (height - 1) - y;

                for (int x = 0; x < width; x++)
                {
                    float distLeft = x;
                    float distRight = (width - 1) - x;
                    float distSide = distLeft < distRight ? distLeft : distRight;

                    // Quick skip for deep interior if far from all edges (keeps generation < 4ms!)
                    if (distSide > sideReach * 1.15f && distTop > topReach * 1.35f && distBot > botReach * 1.35f)
                        continue;

                    // Organic fBm noise modulates edge distance so frost creeps naturally
                    float nLow = ValueNoise(x * 0.022f, y * 0.045f, seed);
                    float nMid = ValueNoise(x * 0.075f, y * 0.095f, seed + 131);
                    float nHigh = ValueNoise(x * 0.21f, y * 0.24f, seed + 269);
                    float fbm = nLow * 0.52f + nMid * 0.31f + nHigh * 0.17f;

                    // Ridged frost veins (sharp bright ice creases)
                    float ridge1 = 1.0f - Math.Abs(2.0f * ValueNoise(x * 0.055f + nLow * 1.4f, y * 0.075f + nMid * 1.2f, seed + 409) - 1.0f);
                    ridge1 = ridge1 * ridge1 * ridge1;

                    float ridge2 = 1.0f - Math.Abs(2.0f * ValueNoise(x * 0.14f, y * 0.17f, seed + 577) - 1.0f);
                    ridge2 = ridge2 * ridge2;

                    // Compute smooth edge & corner mask
                    float sideFade = Clamp01(1.0f - distSide / Math.Max(1f, sideReach * (0.62f + 0.65f * nLow)));
                    sideFade = sideFade * sideFade * (1.35f - 0.35f * sideFade);

                    float topFade = Clamp01(1.0f - distTop / Math.Max(1f, topReach * (0.45f + 0.95f * fbm)));
                    topFade = topFade * topFade;

                    float botFade = Clamp01(1.0f - distBot / Math.Max(1f, botReach * (0.45f + 0.90f * fbm)));
                    botFade = botFade * botFade;

                    // Corner boost (strongest crystallization right in the 4 corners, like frosted windowpane!)
                    float cornerVert = Math.Max(Clamp01(1.0f - distTop / (height * 0.72f)), Clamp01(1.0f - distBot / (height * 0.72f)));
                    float cornerBoost = sideFade * cornerVert * 0.55f;

                    float mask = sideFade * 0.78f + cornerBoost;
                    if (topFade * 0.72f > mask) mask = topFade * 0.72f;
                    if (botFade * 0.58f > mask) mask = botFade * 0.58f;
                    mask = Clamp01(mask);

                    if (mask <= 0.015f)
                        continue;

                    // Combine misty frost cloud + crystalline ridges + crisp fine frost grain
                    float hash = Hash01(x, y, seed + 911);
                    float grain = hash > 0.78f ? ((hash - 0.78f) / 0.22f) : 0f;
                    float microSparkle = hash > 0.965f ? 1.0f : 0f;

                    float haze = mask * (0.28f + 0.55f * fbm) * (0.45f + 0.55f * level);
                    float veins = mask * (ridge1 * 0.58f + ridge2 * 0.24f) * (0.55f + 0.45f * level);
                    float dust = mask * (grain * 0.52f + microSparkle * 0.85f) * (0.55f + 0.45f * level);

                    // Delicate crystalline rim right on the outer border (1..2 px)
                    float rim = 0f;
                    if (distTop <= 1.2f || distBot <= 1.0f || distSide <= 1.5f)
                        rim = (0.18f + 0.35f * nHigh + 0.25f * grain) * (0.45f + 0.55f * level);

                    float alphaF = Clamp01(haze * 0.58f + veins * 0.62f + dust * 0.75f + rim);
                    // Cap overall alpha so taskbar stays readable even at 100% frost
                    float maxAlpha = 0.52f + 0.36f * level;
                    if (alphaF > maxAlpha) alphaF = maxAlpha;

                    int a = (int)(alphaF * 255f + 0.5f);
                    if (a <= 2) continue;

                    // Cool glacial tint for haze, crisp icy white for ridges/grain/sparkles
                    float whiteness = Clamp01((veins * 0.9f + dust * 1.2f + rim) / Math.Max(0.05f, alphaF));
                    int r = (int)(192f + 63f * whiteness);
                    int g = (int)(222f + 33f * whiteness);
                    int b = (int)(246f + 9f * whiteness);

                    int pr = (r * a) >> 8;
                    int pg = (g * a) >> 8;
                    int pb = (b * a) >> 8;
                    pixels[row + x] = ((uint)a << 24) | ((uint)pr << 16) | ((uint)pg << 8) | (uint)pb;
                }
            }

            // 2. Trace delicate branching ice filaments / frost dendrites creeping from corners & edges
            Random rng = new Random(seed ^ 0x5F3759DF);
            int cornerBranches = (int)(10 + level * 22);
            int edgeBranches = Math.Max(6, (int)((width / 110.0) * (0.5f + level * 1.1f)));

            // Left & right corner frost dendrites (primary visual signature of frozen taskbar)
            for (int i = 0; i < cornerBranches; i++)
            {
                bool rightSide = (i & 1) != 0;
                float sx = rightSide ? (width - 1 - (float)(rng.NextDouble() * 4.0)) : (float)(rng.NextDouble() * 4.0);
                float sy = (float)(rng.NextDouble() * height);
                double baseAngle = rightSide
                    ? (Math.PI + (rng.NextDouble() - 0.5) * 1.35)
                    : ((rng.NextDouble() - 0.5) * 1.35);

                float len = sideReach * (0.28f + (float)rng.NextDouble() * 0.62f);
                float alpha = (0.35f + (float)rng.NextDouble() * 0.42f) * (0.50f + 0.50f * level);
                DrawFrostBranch(pixels, width, height, sx, sy, baseAngle, len, alpha, 2, rng);
            }

            // Subtle frost needles along top & bottom edges
            for (int i = 0; i < edgeBranches; i++)
            {
                bool bottom = (i % 3 == 0);
                float sx = (float)(rng.NextDouble() * width);
                float sy = bottom ? (height - 1) : 0f;
                double baseAngle = bottom
                    ? (-Math.PI * 0.5 + (rng.NextDouble() - 0.5) * 1.6)
                    : (Math.PI * 0.5 + (rng.NextDouble() - 0.5) * 1.6);

                float maxL = bottom ? botReach : topReach;
                float len = maxL * (0.45f + (float)rng.NextDouble() * 0.95f);
                float alpha = (0.22f + (float)rng.NextDouble() * 0.34f) * (0.45f + 0.55f * level);
                DrawFrostBranch(pixels, width, height, sx, sy, baseAngle, len, alpha, 1, rng);
            }
        }

        private static unsafe void DrawFrostBranch(
            uint* pixels, int width, int height,
            float x, float y, double angle, float length, float alpha, int depth, Random rng)
        {
            int steps = (int)Math.Ceiling(length);
            if (steps < 2) return;

            float cx = x;
            float cy = y;
            double curAngle = angle;

            for (int s = 0; s < steps; s++)
            {
                float progress = s / (float)steps;
                float curAlpha = alpha * (1.0f - progress * 0.85f);
                if (curAlpha <= 0.02f) break;

                // Slight crystalline jitter along filament
                curAngle += (rng.NextDouble() - 0.5) * 0.18;
                cx += (float)Math.Cos(curAngle);
                cy += (float)Math.Sin(curAngle);

                int ix = (int)Math.Round(cx);
                int iy = (int)Math.Round(cy);
                if (ix < 0 || ix >= width || iy < 0 || iy >= height)
                    break;

                int a = (int)(curAlpha * 235f);
                BlendFrostPixel(pixels, iy * width + ix, 240, 249, 255, a);

                // Soft 1px frosty halo next to main filament
                int ha = a >> 2;
                if (ha > 3)
                {
                    if (ix + 1 < width) BlendFrostPixel(pixels, iy * width + ix + 1, 200, 228, 250, ha);
                    if (iy + 1 < height) BlendFrostPixel(pixels, (iy + 1) * width + ix, 200, 228, 250, ha);
                }

                // Spawn delicate side fern sub-branches
                if (depth > 0 && s > 3 && s < steps - 2 && rng.NextDouble() < 0.14)
                {
                    double sideSign = rng.Next(2) == 0 ? 1.0 : -1.0;
                    double subAngle = curAngle + sideSign * (0.45 + rng.NextDouble() * 0.50);
                    float subLen = (length - s) * (0.38f + (float)rng.NextDouble() * 0.32f);
                    if (subLen >= 3.0f)
                        DrawFrostBranch(pixels, width, height, cx, cy, subAngle, subLen, curAlpha * 0.78f, depth - 1, rng);
                }
            }
        }

        private static unsafe void BlendFrostPixel(uint* pixels, int idx, int r, int g, int b, int srcA)
        {
            if (srcA <= 2) return;
            if (srcA > 235) srcA = 235;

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

        private static float ValueNoise(float x, float y, int seed)
        {
            int x0 = (int)Math.Floor(x);
            int y0 = (int)Math.Floor(y);
            float fx = x - x0;
            float fy = y - y0;

            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            float v00 = Hash01(x0, y0, seed);
            float v10 = Hash01(x0 + 1, y0, seed);
            float v01 = Hash01(x0, y0 + 1, seed);
            float v11 = Hash01(x0 + 1, y0 + 1, seed);

            float a = v00 + (v10 - v00) * ux;
            float b = v01 + (v11 - v01) * ux;
            return a + (b - a) * uy;
        }

        private static float Hash01(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177U;
            h ^= (h >> 16);
            return (h & 0x00FFFFFFU) / 16777215.0f;
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }
    }
}
