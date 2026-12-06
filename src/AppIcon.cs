using System;
using System.Runtime.InteropServices;

namespace TaskbarSnow
{
    /// <summary>
    /// Procedurally generates a crisp, anti-aliased 32x32 snowflake HICON
    /// using raw Win32 DIB sections (no System.Drawing / GDI+ dependency).
    /// </summary>
    internal static class AppIcon
    {
        public static unsafe IntPtr CreateSnowflakeIcon()
        {
            const int size = 32;
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr hColorBmp = IntPtr.Zero;
            IntPtr hMaskBmp = IntPtr.Zero;

            try
            {
                NativeMethods.BITMAPINFO bmi = new NativeMethods.BITMAPINFO();
                bmi.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(NativeMethods.BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = size;
                bmi.bmiHeader.biHeight = -size; // top-down
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = NativeMethods.BI_RGB;

                IntPtr bitsPtr;
                hColorBmp = NativeMethods.CreateDIBSection(
                    screenDc, ref bmi, NativeMethods.DIB_RGB_COLORS, out bitsPtr, IntPtr.Zero, 0);

                if (hColorBmp == IntPtr.Zero || bitsPtr == IntPtr.Zero)
                    return IntPtr.Zero;

                uint* pixels = (uint*)bitsPtr;
                for (int i = 0; i < size * size; i++)
                    pixels[i] = 0;

                float cx = (size - 1) * 0.5f;
                float cy = (size - 1) * 0.5f;

                // Soft icy circular glow backdrop so icon is visible on both light & dark taskbars
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - cx;
                        float dy = y - cy;
                        float r = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (r < 14.5f)
                        {
                            float edge = Clamp01((14.5f - r) / 1.5f);
                            byte a = (byte)(edge * 210);
                            // Deep winter sky blue circle (#1B4F8A)
                            BlendPixel(pixels, size, x, y, 27, 79, 138, a);
                        }
                    }
                }

                // Draw 6-fold symmetrical snowflake arms + branches
                for (int i = 0; i < 6; i++)
                {
                    double angle = i * (Math.PI / 3.0) - Math.PI / 2.0;
                    float cosA = (float)Math.Cos(angle);
                    float sinA = (float)Math.Sin(angle);

                    float x1 = cx + cosA * 10.5f;
                    float y1 = cy + sinA * 10.5f;
                    DrawThickLine(pixels, size, cx, cy, x1, y1, 1.35f, 255, 255, 255, 255);

                    // Side V-branches along each arm
                    float bx = cx + cosA * 6.2f;
                    float by = cy + sinA * 6.2f;

                    double bAngle1 = angle + 0.72;
                    double bAngle2 = angle - 0.72;
                    DrawThickLine(pixels, size, bx, by,
                        bx + (float)Math.Cos(bAngle1) * 3.8f,
                        by + (float)Math.Sin(bAngle1) * 3.8f,
                        1.05f, 225, 245, 255, 245);
                    DrawThickLine(pixels, size, bx, by,
                        bx + (float)Math.Cos(bAngle2) * 3.8f,
                        by + (float)Math.Sin(bAngle2) * 3.8f,
                        1.05f, 225, 245, 255, 245);
                }

                // Bright center dot
                DrawDisc(pixels, size, cx, cy, 2.2f, 255, 255, 255, 255);

                hMaskBmp = NativeMethods.CreateBitmap(size, size, 1, 1, IntPtr.Zero);

                NativeMethods.ICONINFO ii = new NativeMethods.ICONINFO();
                ii.fIcon = true;
                ii.hbmColor = hColorBmp;
                ii.hbmMask = hMaskBmp;

                return NativeMethods.CreateIconIndirect(ref ii);
            }
            finally
            {
                if (hColorBmp != IntPtr.Zero) NativeMethods.DeleteObject(hColorBmp);
                if (hMaskBmp != IntPtr.Zero) NativeMethods.DeleteObject(hMaskBmp);
                if (screenDc != IntPtr.Zero) NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private static unsafe void DrawDisc(uint* pixels, int size, float cx, float cy, float radius, byte r, byte g, byte b, byte alpha)
        {
            int x0 = Math.Max(0, (int)Math.Floor(cx - radius - 1));
            int x1 = Math.Min(size - 1, (int)Math.Ceiling(cx + radius + 1));
            int y0 = Math.Max(0, (int)Math.Floor(cy - radius - 1));
            int y1 = Math.Min(size - 1, (int)Math.Ceiling(cy + radius + 1));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float cov = Clamp01(radius - d + 0.5f);
                    if (cov > 0f)
                        BlendPixel(pixels, size, x, y, r, g, b, (byte)(alpha * cov));
                }
            }
        }

        private static unsafe void DrawThickLine(
            uint* pixels, int size, float x0, float y0, float x1, float y1,
            float thickness, byte r, byte g, byte b, byte alpha)
        {
            float half = thickness * 0.5f;
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, x1) - half - 1));
            int maxX = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(x0, x1) + half + 1));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(y0, y1) - half - 1));
            int maxY = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(y0, y1) + half + 1));

            float dx = x1 - x0;
            float dy = y1 - y0;
            float lenSq = dx * dx + dy * dy;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float t = lenSq > 0.0001f ? ((x - x0) * dx + (y - y0) * dy) / lenSq : 0f;
                    if (t < 0f) t = 0f;
                    else if (t > 1f) t = 1f;
                    float px = x0 + t * dx;
                    float py = y0 + t * dy;
                    float dist = (float)Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                    float cov = Clamp01(half - dist + 0.65f);
                    if (cov > 0f)
                        BlendPixel(pixels, size, x, y, r, g, b, (byte)(alpha * cov));
                }
            }
        }

        private static unsafe void BlendPixel(uint* pixels, int size, int x, int y, byte r, byte g, byte b, byte a)
        {
            if (a == 0) return;
            int idx = y * size + x;
            uint dst = pixels[idx];

            int dstA = (int)((dst >> 24) & 0xFF);
            int dstR = (int)((dst >> 16) & 0xFF);
            int dstG = (int)((dst >> 8) & 0xFF);
            int dstB = (int)(dst & 0xFF);

            // Standard alpha-over compositing on straight-alpha icon bitmap
            float sa = a / 255f;
            float da = dstA / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.0001f) return;

            int outR = (int)((r * sa + dstR * da * (1f - sa)) / outA + 0.5f);
            int outG = (int)((g * sa + dstG * da * (1f - sa)) / outA + 0.5f);
            int outB = (int)((b * sa + dstB * da * (1f - sa)) / outA + 0.5f);
            int outAi = (int)(outA * 255f + 0.5f);

            if (outR > 255) outR = 255;
            if (outG > 255) outG = 255;
            if (outB > 255) outB = 255;
            if (outAi > 255) outAi = 255;

            pixels[idx] = ((uint)outAi << 24) | ((uint)outR << 16) | ((uint)outG << 8) | (uint)outB;
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }
    }
}
