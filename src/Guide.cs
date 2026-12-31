using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace Verdant
{
    internal static class Guide
    {
        private const double Gap = 1.35, Travel = 28;
        private static readonly string[] Lines = ReadLines();
        public static readonly double Duration = (Lines.Length - 1) * Gap + Travel;
        public const double Pause = 30;

        private static string[] ReadLines()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Verdant.Guide.txt"))
            using (StreamReader reader = new StreamReader(stream))
                return reader.ReadToEnd().Replace("\r", "").Trim('\n').Split('\n');
        }

        private static double Smooth(double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }

        private struct Panel
        {
            public float Width, Left, Ramp;
            public int Opacity;
        }

        // Opacity is zero while the Guide is resting.
        private static Panel Layout(Size size, double time)
        {
            Panel panel = new Panel();
            panel.Width = Math.Min(size.Width * 0.435f, size.Height * 0.82f);
            panel.Left = size.Width - panel.Width * 1.14f;
            panel.Ramp = panel.Width * 0.32f;
            if (time < Duration && panel.Width >= 1)
                panel.Opacity = (int)(245 * Smooth(Math.Min(time, Duration - time) / 2));
            return panel;
        }

        public static void Draw(Graphics g, Size size, double seconds, Color tint)
        {
            double time = seconds % (Duration + Pause);
            Panel panel = Layout(size, time);
            if (panel.Opacity == 0) return;
            Color dark = Color.FromArgb(panel.Opacity, 0, 0, 0);
            RectangleF edge = new RectangleF(panel.Left, 0, panel.Ramp, size.Height);
            using (LinearGradientBrush fade = new LinearGradientBrush(edge, Color.FromArgb(0, 0, 0, 0), dark, 0f))
            using (Brush shade = new SolidBrush(dark))
            {
                g.FillRectangle(fade, edge);
                g.FillRectangle(shade, edge.Right, 0, size.Width - edge.Right, size.Height);
            }
            GraphicsState state = g.Save();
            DrawText(g, Project(size, time, tint));
            g.Restore(state);
        }

        // Font outlines never change, so look each one up once per size.
        private static readonly Dictionary<float, PathData[]> Outlines = new Dictionary<float, PathData[]>();

        private static PathData[] OutlinesFor(float width)
        {
            PathData[] result;
            if (Outlines.TryGetValue(width, out result)) return result;
            result = new PathData[Lines.Length];
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (FontFamily family = new FontFamily("Segoe UI"))
            {
                format.Alignment = format.LineAlignment = StringAlignment.Center;
                for (int i = 0; i < result.Length; i++)
                {
                    if (Lines[i].Length == 0) continue;
                    bool heading = Lines[i][0] == '#';
                    using (GraphicsPath path = new GraphicsPath())
                    {
                        path.AddString(heading ? Lines[i].Substring(1) : Lines[i], family,
                            (int)(heading ? FontStyle.Bold : FontStyle.Regular),
                            width * (heading ? 0.064f : 0.055f), PointF.Empty, format);
                        if (path.PointCount > 0) result[i] = path.PathData;
                    }
                }
            }
            Outlines[width] = result;
            return result;
        }

        private struct Line
        {
            public PointF[] Points;
            public byte[] Types;
            public Color Ink;
            public Rectangle Bounds;
        }

        private static void DrawText(Graphics g, List<Line> lines)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (Line line in lines)
                using (Brush brush = new SolidBrush(line.Ink))
                using (GraphicsPath path = new GraphicsPath(line.Points, line.Types, FillMode.Alternate))
                    g.FillPath(brush, path);
        }

        private static List<Line> Project(Size size, double time, Color tint)
        {
            List<Line> lines = new List<Line>();
            float w = Layout(size, time).Width;
            float center = size.Width - 0.52f * w;
            PathData[] outlines = OutlinesFor(w);
            for (int i = 0; i < Lines.Length; i++)
            {
                double q = (time - i * Gap) / Travel;
                if (q <= 0 || q >= 1 || outlines[i] == null) continue;
                // Project every outline onto a receding plane. Keep extra
                // leading at the far end so the last rows remain distinct.
                double z = q / (0.65 + 0.35 * q);
                int alpha = (int)(255 * Smooth(z / 0.08) * Smooth((1 - z) / 0.20));
                if (alpha == 0) continue;
                Color ink = Lines[i][0] == '#' ? Color.FromArgb(alpha, tint) : Color.FromArgb(alpha,
                    58 + tint.R * 3 / 5, 58 + tint.G * 3 / 5, 58 + tint.B * 3 / 5);
                PointF[] points = (PointF[])outlines[i].Points.Clone();
                double scale = 1 - 0.80 * z;
                double height = size.Height * 0.94;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int p = 0; p < points.Length; p++)
                {
                    double dy = points[p].Y * scale * (0.87 - 0.28 * z);
                    float x = center + (float)(points[p].X * (scale + 0.80 * dy / height));
                    float y = (float)(size.Height - height * z + dy);
                    points[p] = new PointF(x, y);
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                    y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                }
                if (y0 >= size.Height) continue;
                // Leave room for antialiasing.
                lines.Add(new Line { Points = points, Types = outlines[i].Types, Ink = ink,
                    Bounds = Rectangle.FromLTRB((int)x0 - 2, (int)y0 - 2, (int)x1 + 3, (int)y1 + 3) });
            }
            return lines;
        }

        // The right side of the screen: the field, shaded, with text on top.
        // Only areas under moving text or changed cells are rebuilt.
        internal sealed class Overlay : IDisposable
        {
            private readonly Size size;
            private readonly Color tint;
            private readonly Graphics canvas;
            private readonly int[] shade;
            private int opacity;
            private List<Line> text = new List<Line>();
            private readonly List<Rectangle> changes = new List<Rectangle>();
            public readonly Surface Surface;
            public readonly int Left;

            public bool Active { get { return opacity > 0; } }

            public Overlay(Size size, Color tint)
            {
                this.size = size;
                this.tint = tint;
                Left = Math.Max(0, (int)Layout(size, 0).Left);
                Surface = new Surface(size.Width - Left, size.Height);
                shade = new int[Surface.Width];
                canvas = Graphics.FromImage(Surface.Image);
                canvas.TranslateTransform(-Left, 0);
            }

            // Returns true when the plain field should show here again.
            public bool Render(Surface field, List<Rectangle> fieldChanges, double seconds)
            {
                double time = seconds % (Duration + Pause);
                Panel panel = Layout(size, time);
                bool ended = opacity > 0 && panel.Opacity == 0;
                if (panel.Opacity != opacity)
                {
                    opacity = panel.Opacity;
                    for (int i = 0; i < shade.Length; i++)
                    {
                        double ramp = (Left + i + 0.5 - panel.Left) / panel.Ramp;
                        shade[i] = 256 - (int)Math.Round(opacity * 256 / 255.0 * Math.Max(0, Math.Min(1, ramp)));
                    }
                    Surface.Mark(0, 0, Surface.Width, Surface.Height);
                }
                if (opacity == 0)
                {
                    text.Clear();
                    return ended;
                }
                foreach (Rectangle r in fieldChanges) Surface.Mark(r.X - Left, r.Y, r.Width, r.Height);
                // Rebuild under both the old and the new position of the text.
                MarkText();
                text = Project(size, time, tint);
                MarkText();
                Surface.TakeChanges(changes);
                foreach (Rectangle r in changes) CopyShaded(field, r);
                DrawText(canvas, text);
                foreach (Rectangle r in changes) Surface.Mark(r.X, r.Y, r.Width, r.Height);
                return false;
            }

            private void MarkText()
            {
                foreach (Line line in text)
                    Surface.Mark(line.Bounds.X - Left, line.Bounds.Y, line.Bounds.Width, line.Bounds.Height);
            }

            private void CopyShaded(Surface field, Rectangle area)
            {
                int[] source = field.Pixels, target = Surface.Pixels;
                for (int y = area.Top; y < area.Bottom; y++)
                {
                    int from = y * field.Width + Left, to = y * Surface.Width;
                    for (int x = area.Left; x < area.Right; x++)
                    {
                        int c = source[from + x], s = shade[x];
                        target[to + x] = c == 0 ? 0
                            : (int)((((uint)(c & 0xFF00FF) * (uint)s >> 8) & 0xFF00FF) | (((uint)(c & 0xFF00) * (uint)s >> 8) & 0xFF00));
                    }
                }
            }

            public void Dispose()
            {
                canvas.Dispose();
                Surface.Dispose();
            }
        }
    }
}
