using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class WaveGenerator
{
    public static void Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : @"D:\Projects\YesMusic\app\YesMusic\res\images";
        Directory.CreateDirectory(outDir);
        GeneratePrimary(Path.Combine(outDir, "waves_primary.png"));
        GenerateAccent(Path.Combine(outDir, "waves_accent.png"));
        GenerateGlowAura(Path.Combine(outDir, "glow_aura.png"));
        GenerateVinylRim(Path.Combine(outDir, "vinyl_rim.png"));
        GenerateStars(Path.Combine(outDir, "cosmic_stars.png"));
    }

    private static void GetNeonRgb(double angle, bool shiftPalette, out float r, out float g, out float b)
    {
        double a = (angle % (Math.PI * 2) + (Math.PI * 2)) % (Math.PI * 2);
        double deg = a * 180.0 / Math.PI;
        if (shiftPalette) deg = (deg + 140.0) % 360.0;

        // Refined Neon Palette matching YesMusic TV:
        // 0 deg:   Cyan (#00F0FF)
        // 90 deg:  Azure Sapphire (#288CFF)
        // 180 deg: Electric Violet (#A838FF)
        // 255 deg: Neon Magenta/Pink (#FF2E93)
        // 315 deg: Mint Teal (#00E6B8)
        if (deg < 90)
        {
            float t = (float)(deg / 90.0);
            r = 0 + t * 40;
            g = 240 - t * 100;
            b = 255;
        }
        else if (deg < 180)
        {
            float t = (float)((deg - 90.0) / 90.0);
            r = 40 + t * 128;
            g = 140 - t * 84;
            b = 255;
        }
        else if (deg < 255)
        {
            float t = (float)((deg - 180.0) / 75.0);
            r = 168 + t * 87;
            g = 56 - t * 10;
            b = 255 - t * 108;
        }
        else if (deg < 315)
        {
            float t = (float)((deg - 255.0) / 60.0);
            r = 255 - t * 255;
            g = 46 + t * 184;
            b = 147 + t * 37;
        }
        else
        {
            float t = (float)((deg - 315.0) / 45.0);
            r = 0;
            g = 230 + t * 10;
            b = 184 + t * 71;
        }
    }

    private static void ColorizeAngularGradient(Bitmap bmp, bool shiftPalette)
    {
        int w = bmp.Width;
        int h = bmp.Height;
        float cx = w / 2f;
        float cy = h / 2f;

        BitmapData data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int bytes = Math.Abs(data.Stride) * h;
        byte[] buf = new byte[bytes];
        Marshal.Copy(data.Scan0, buf, 0, bytes);

        for (int y = 0; y < h; y++)
        {
            int row = y * data.Stride;
            for (int x = 0; x < w; x++)
            {
                int idx = row + x * 4;
                byte a = buf[idx + 3];
                if (a == 0) continue;

                double angle = Math.Atan2(y - cy, x - cx);
                float r, g, b;
                GetNeonRgb(angle, shiftPalette, out r, out g, out b);

                float lum = buf[idx] / 255f; // white-drawn intensity
                // Preserve subtle white core highlight on bright center pixels
                float coreMix = Math.Max(0f, (lum - 0.85f) * 2.5f);
                float fr = r * (1f - coreMix) + 255f * coreMix;
                float fg = g * (1f - coreMix) + 255f * coreMix;
                float fb = b * (1f - coreMix) + 255f * coreMix;

                buf[idx + 0] = (byte)Math.Min(255, Math.Max(0, (int)fb));
                buf[idx + 1] = (byte)Math.Min(255, Math.Max(0, (int)fg));
                buf[idx + 2] = (byte)Math.Min(255, Math.Max(0, (int)fr));
            }
        }

        Marshal.Copy(buf, 0, data.Scan0, bytes);
        bmp.UnlockBits(data);
    }

    public static void GeneratePrimary(string outPath)
    {
        int size = 1024;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float cx = size / 2.0f;
            float cy = size / 2.0f;

            int ringCount = 12;
            int stepCount = 180;

            for (int k = 0; k < ringCount; k++)
            {
                float progress = (float)k / (ringCount - 1);
                float baseR = 272f + k * 14.5f;
                float amp = 10f + k * 2.1f;
                float ringAlpha = (float)Math.Pow(1.0 - progress * 0.82, 1.35);

                var pts = new PointF[stepCount];
                for (int s = 0; s < stepCount; s++)
                {
                    double a = s * 2.0 * Math.PI / stepCount;
                    double wave = 0.62 * Math.Sin(6 * a - 0.30) + 0.26 * Math.Cos(3 * a + 0.50) + 0.12 * Math.Sin(9 * a + 0.15);
                    float r = baseR + (float)(amp * wave);
                    pts[s] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
                }

                // Soft bloom pass
                int glowA = Math.Max(4, Math.Min(255, (int)(ringAlpha * 68)));
                using (var pGlow = new Pen(Color.FromArgb(glowA, 255, 255, 255), 5.0f))
                {
                    pGlow.LineJoin = LineJoin.Round;
                    g.DrawClosedCurve(pGlow, pts, 0.5f, FillMode.Winding);
                }

                // Crisp silky core spline
                int coreA = Math.Max(8, Math.Min(255, (int)(ringAlpha * 238)));
                using (var pCore = new Pen(Color.FromArgb(coreA, 255, 255, 255), 1.65f))
                {
                    pCore.LineJoin = LineJoin.Round;
                    g.DrawClosedCurve(pCore, pts, 0.5f, FillMode.Winding);
                }
            }

            ColorizeAngularGradient(bmp, false);
            bmp.Save(outPath, ImageFormat.Png);
            Console.WriteLine("Saved primary waves: " + outPath);
        }
    }

    public static void GenerateAccent(string outPath)
    {
        int size = 1024;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float cx = size / 2.0f;
            float cy = size / 2.0f;

            int ringCount = 7;
            int stepCount = 180;

            for (int k = 0; k < ringCount; k++)
            {
                float progress = (float)k / (ringCount - 1);
                float baseR = 278f + k * 21.0f;
                float amp = 8f + k * 2.4f;
                float ringAlpha = (float)Math.Pow(1.0 - progress * 0.85, 1.4) * 0.55f;

                var pts = new PointF[stepCount];
                for (int s = 0; s < stepCount; s++)
                {
                    double a = s * 2.0 * Math.PI / stepCount;
                    double wave = 0.65 * Math.Sin(5 * a + 1.05) + 0.35 * Math.Cos(2 * a - 0.35);
                    float r = baseR + (float)(amp * wave);
                    pts[s] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
                }

                int coreA = Math.Max(6, Math.Min(255, (int)(ringAlpha * 210)));
                using (var pCore = new Pen(Color.FromArgb(coreA, 235, 235, 235), 1.35f))
                {
                    pCore.LineJoin = LineJoin.Round;
                    g.DrawClosedCurve(pCore, pts, 0.5f, FillMode.Winding);
                }
            }

            ColorizeAngularGradient(bmp, true);
            bmp.Save(outPath, ImageFormat.Png);
            Console.WriteLine("Saved accent waves: " + outPath);
        }
    }

    public static void GenerateGlowAura(string outPath)
    {
        int size = 512;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.Clear(Color.Transparent);

            using (var path = new GraphicsPath())
            {
                path.AddEllipse(0, 0, size, size);
                using (var brush = new PathGradientBrush(path))
                {
                    var cb = new ColorBlend(5)
                    {
                        Positions = new[] { 0.0f, 0.28f, 0.52f, 0.76f, 1.0f },
                        Colors = new[]
                        {
                            Color.FromArgb(0, 255, 255, 255),
                            Color.FromArgb(14, 255, 255, 255),
                            Color.FromArgb(52, 255, 255, 255),
                            Color.FromArgb(128, 255, 255, 255),
                            Color.FromArgb(205, 255, 255, 255)
                        }
                    };
                    brush.InterpolationColors = cb;
                    g.FillEllipse(brush, 0, 0, size, size);
                }
            }

            bmp.Save(outPath, ImageFormat.Png);
            Console.WriteLine("Saved glow aura: " + outPath);
        }
    }

    public static void GenerateVinylRim(string outPath)
    {
        int size = 512;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.Clear(Color.Transparent);

            // Soft outer neon rim glow
            using (var grad = new LinearGradientBrush(
                new Point(0, 0), new Point(size, size),
                Color.FromArgb(180, 0, 240, 255), Color.FromArgb(180, 255, 46, 147)))
            using (var penGlow = new Pen(grad, 7f))
            {
                g.DrawEllipse(penGlow, 6, 6, size - 12, size - 12);
            }

            // Crisp luminous inner hairline ring
            using (var gradCore = new LinearGradientBrush(
                new Point(0, 0), new Point(size, size),
                Color.FromArgb(245, 0, 240, 255), Color.FromArgb(245, 255, 46, 147)))
            using (var penCore = new Pen(gradCore, 3.0f))
            {
                g.DrawEllipse(penCore, 6, 6, size - 12, size - 12);
            }

            // Subtle specular inner edge
            using (var spec = new Pen(Color.FromArgb(75, 255, 255, 255), 1.5f))
            {
                g.DrawEllipse(spec, 9, 9, size - 18, size - 18);
            }

            bmp.Save(outPath, ImageFormat.Png);
            Console.WriteLine("Saved vinyl rim: " + outPath);
        }
    }

    public static void GenerateStars(string outPath)
    {
        int w = 1920;
        int h = 1080;
        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.Clear(Color.Transparent);

            var rng = new Random(2026);
            int starCount = 140;

            for (int i = 0; i < starCount; i++)
            {
                float x = (float)(rng.NextDouble() * w);
                float y = (float)(rng.NextDouble() * h);
                float radius = (float)(rng.NextDouble() * 1.2 + 0.5);
                float alpha = (float)(rng.NextDouble() * 0.28 + 0.06);

                Color starCol;
                int type = rng.Next(4);
                if (type == 0) starCol = Color.FromArgb((int)(alpha * 255), 0, 240, 255);
                else if (type == 1) starCol = Color.FromArgb((int)(alpha * 255), 185, 80, 255);
                else if (type == 2) starCol = Color.FromArgb((int)(alpha * 255), 255, 70, 165);
                else starCol = Color.FromArgb((int)(alpha * 255), 230, 242, 255);

                using (var br = new SolidBrush(starCol))
                {
                    g.FillEllipse(br, x - radius, y - radius, radius * 2, radius * 2);
                }
            }

            bmp.Save(outPath, ImageFormat.Png);
            Console.WriteLine("Saved cosmic stars: " + outPath);
        }
    }
}
