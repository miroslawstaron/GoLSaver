using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Verdant
{
    // Each tile includes its own black background. Drawing the same tile at
    // different intensities never adds light to adjacent cells.
    internal sealed class Symbols : IDisposable
    {
        public const int Levels = 32;
        public readonly int Count;
        private readonly Bitmap[,] tiles;

        public Symbols(int pitch, int style)
        {
            Count = style == 0 ? 9 : style == 1 ? 2 : 1;
            tiles = new Bitmap[Count, Levels + 1];
            for (int i = 0; i < Count; i++)
            using (Bitmap original = DrawSymbol(pitch, style, i))
            {
                int[] rgb = new int[pitch * pitch];
                Rectangle rect = new Rectangle(0, 0, pitch, pitch);
                BitmapData data = original.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(data.Scan0, rgb, 0, rgb.Length);
                original.UnlockBits(data);
                int[] scaled = new int[rgb.Length];
                for (int level = 0; level <= Levels; level++)
                {
                    for (int k = 0; k < rgb.Length; k++)
                    {
                        int color = rgb[k];
                        int r = ((color >> 16) & 255) * level / Levels;
                        int g = ((color >> 8) & 255) * level / Levels;
                        int b = (color & 255) * level / Levels;
                        scaled[k] = (r << 16) | (g << 8) | b;
                    }
                    Bitmap tile = new Bitmap(pitch, pitch, PixelFormat.Format32bppRgb);
                    data = tile.LockBits(rect, ImageLockMode.WriteOnly, tile.PixelFormat);
                    Marshal.Copy(scaled, 0, data.Scan0, scaled.Length);
                    tile.UnlockBits(data);
                    tiles[i, level] = tile;
                }
            }
        }

        public Bitmap this[int symbol, int level] { get { return tiles[symbol, level]; } }

        private static Bitmap DrawSymbol(int pitch, int style, int symbol)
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
                    halo.CenterColor = Color.FromArgb(0, 45, 20);
                    halo.SurroundColors = new Color[] { Color.Black };
                    halo.SetBlendTriangularShape(0.9f);
                    g.FillPath(halo, path);
                }

                Color green = Color.FromArgb(81, 236, 142);
                using (Pen pen = new Pen(green, pitch < 13 ? 2.45f : 1.85f))
                using (Brush ink = new SolidBrush(green))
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

        public void Dispose()
        {
            foreach (Bitmap tile in tiles) tile.Dispose();
        }
    }
}
