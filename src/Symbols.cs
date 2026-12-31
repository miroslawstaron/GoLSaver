using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Verdant
{
    // Brightness masks for each symbol, drawn once per whole-pixel size.
    // Each mask covers its full cell, so redrawing never adds light.
    internal sealed class Symbols
    {
        public const int Levels = 32;
        private readonly int style;
        private readonly Dictionary<int, byte[][]> sizes = new Dictionary<int, byte[][]>();

        public Symbols(int style)
        {
            this.style = style;
        }

        public byte[][] this[int pitch]
        {
            get
            {
                byte[][] masks;
                if (sizes.TryGetValue(pitch, out masks)) return masks;
                masks = new byte[style == 0 ? 9 : style == 1 ? 2 : 1][];
                for (int i = 0; i < masks.Length; i++)
                using (Bitmap tile = DrawSymbol(pitch, style, i, Color.White))
                {
                    int[] rgb = new int[pitch * pitch];
                    BitmapData data = tile.LockBits(new Rectangle(0, 0, pitch, pitch),
                        ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                    Marshal.Copy(data.Scan0, rgb, 0, rgb.Length);
                    tile.UnlockBits(data);
                    masks[i] = new byte[rgb.Length];
                    for (int k = 0; k < rgb.Length; k++) masks[i][k] = (byte)rgb[k];
                }
                sizes[pitch] = masks;
                return masks;
            }
        }

        // 256 shades of the tint for every brightness level.
        public static int[] Palette(Color tint)
        {
            int[] colors = new int[(Levels + 1) * 256];
            for (int i = 0; i < colors.Length; i++)
            {
                int light = (i >> 8) * (i & 255), full = Levels * 255;
                colors[i] = (tint.R * light / full << 16) | (tint.G * light / full << 8) | (tint.B * light / full);
            }
            return colors;
        }

        private static Bitmap DrawSymbol(int pitch, int style, int symbol, Color tint)
        {
            // Supersample in a 24-unit coordinate system to keep fine strokes
            // legible even in the miniature Windows preview.
            int factor = pitch < 20 ? 6 : 3;
            Bitmap tile = new Bitmap(pitch, pitch, PixelFormat.Format32bppRgb);
            using (Bitmap large = new Bitmap(pitch * factor, pitch * factor))
            using (Graphics g = Graphics.FromImage(large))
            using (Graphics output = Graphics.FromImage(tile))
            using (GraphicsPath path = new GraphicsPath())
            {
                g.Clear(Color.Black);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.ScaleTransform(large.Width / 24f, large.Height / 24f);
                path.AddEllipse(0, 0, 24, 24);
                using (PathGradientBrush halo = new PathGradientBrush(path))
                {
                    halo.CenterColor = Color.FromArgb(tint.R / 6, tint.G / 6, tint.B / 6);
                    halo.SurroundColors = new Color[] { Color.Black };
                    halo.SetBlendTriangularShape(0.9f);
                    g.FillPath(halo, path);
                }

                using (Pen pen = new Pen(tint, pitch < 13 ? 2.45f : 1.85f))
                using (Brush ink = new SolidBrush(tint))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    if (style == 2) g.FillEllipse(ink, 6, 6, 12, 12);
                    else if (style == 1)
                    {
                        if (symbol == 0)
                        {
                            g.DrawEllipse(pen, 7.5f, 5, 9, 14);
                            g.FillEllipse(ink, 10.7f, 10.7f, 2.6f, 2.6f);
                        }
                        else
                        {
                            g.DrawLines(pen, Points(8, 8, 12, 5, 12, 19));
                            g.DrawLine(pen, 8, 19, 16, 19);
                        }
                    }
                    else DrawGlyph(g, pen, symbol);
                }
                output.InterpolationMode = InterpolationMode.HighQualityBicubic;
                output.PixelOffsetMode = PixelOffsetMode.Half;
                output.DrawImage(large, 0, 0, pitch, pitch);
            }
            return tile;
        }

        internal static int Select(int style, int neighbors)
        {
            if (style == 1) return Life.Survives(neighbors) ? 1 : 0;
            return style == 0 ? neighbors : 0;
        }

        // An open ring for zero, strokes for one and two, then one vertex
        // per neighbor. Crowded cells with 7 or 8 neighbors use radial rays.
        private static void DrawGlyph(Graphics g, Pen p, int neighbors)
        {
            if (neighbors == 0) g.DrawEllipse(p, 7, 7, 10, 10);
            else if (neighbors == 1) g.DrawLine(p, 12, 6, 12, 18);
            else if (neighbors == 2)
            {
                g.DrawLine(p, 6, 9, 18, 9);
                g.DrawLine(p, 6, 15, 18, 15);
            }
            else
            {
                PointF[] tips = new PointF[neighbors];
                float radius = neighbors == 3 ? 8 : 7;
                for (int k = 0; k < neighbors; k++)
                {
                    double a = 2 * Math.PI * k / neighbors;
                    float x = radius * (float)Math.Sin(a), y = -radius * (float)Math.Cos(a);
                    tips[k] = new PointF(12 + x, 12 + y + (neighbors == 3 ? 1.5f : 0));
                    if (neighbors >= 7)
                        g.DrawLine(p, new PointF(12 + x * 0.39f, 12 + y * 0.39f), tips[k]);
                }
                if (neighbors < 7) g.DrawPolygon(p, tips);
            }
        }

        private static Point[] Points(params int[] xy)
        {
            Point[] result = new Point[xy.Length / 2];
            for (int i = 0; i < result.Length; i++) result[i] = new Point(xy[2*i], xy[2*i+1]);
            return result;
        }
    }
}
