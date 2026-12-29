using System;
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

        public static void Draw(Graphics g, Size size, double seconds, Color tint)
        {
            double time = seconds % (Duration + Pause);
            if (time >= Duration) return;

            float w = Math.Min(size.Width * 0.435f, size.Height * 0.82f);
            float center = size.Width - 0.52f * w;
            int opacity = (int)(245 * Smooth(Math.Min(time, Duration - time) / 2));
            if (opacity == 0 || w < 1) return;
            Color dark = Color.FromArgb(opacity, 0, 0, 0);
            RectangleF edge = new RectangleF(size.Width - w * 1.14f, 0, w * 0.32f, size.Height);
            using (LinearGradientBrush fade = new LinearGradientBrush(edge, Color.FromArgb(0, 0, 0, 0), dark, 0f))
            using (Brush shade = new SolidBrush(dark))
            {
                g.FillRectangle(fade, edge);
                g.FillRectangle(shade, edge.Right, 0, size.Width - edge.Right, size.Height);
            }

            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic))
            using (FontFamily family = new FontFamily("Segoe UI"))
            {
                format.Alignment = format.LineAlignment = StringAlignment.Center;
                for (int i = 0; i < Lines.Length; i++)
                {
                    double q = (time - i * Gap) / Travel;
                    string text = Lines[i];
                    if (q <= 0 || q >= 1 || text.Length == 0) continue;
                    // Project every outline onto a receding plane. Keep extra
                    // leading at the far end so the last rows remain distinct.
                    double z = q / (0.65 + 0.35 * q);
                    int alpha = (int)(255 * Smooth(z / 0.08) * Smooth((1 - z) / 0.20));
                    bool heading = text[0] == '#';
                    if (heading) text = text.Substring(1);
                    float em = w * (heading ? 0.064f : 0.055f);
                    Color ink = heading ? Color.FromArgb(alpha, tint) : Color.FromArgb(alpha,
                        58 + tint.R * 3 / 5, 58 + tint.G * 3 / 5, 58 + tint.B * 3 / 5);
                    using (Brush brush = new SolidBrush(ink))
                    using (GraphicsPath path = new GraphicsPath())
                    {
                        path.AddString(text, family, (int)(heading ? FontStyle.Bold : FontStyle.Regular), em,
                            PointF.Empty, format);
                        PointF[] points = path.PathPoints;
                        double scale = 1 - 0.80 * z;
                        double height = size.Height * 0.94;
                        for (int p = 0; p < points.Length; p++)
                        {
                            double dy = points[p].Y * scale * (0.87 - 0.28 * z);
                            points[p].X = center + (float)(points[p].X * (scale + 0.80 * dy / height));
                            points[p].Y = (float)(size.Height - height * z + dy);
                        }
                        using (GraphicsPath projected = new GraphicsPath(points, path.PathTypes, path.FillMode))
                            g.FillPath(brush, projected);
                    }
                }
            }
            g.Restore(state);
        }
    }
}
