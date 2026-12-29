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

        public static void Draw(Graphics g, Size size, double seconds)
        {
            double time = seconds % (Duration + Pause);
            if (time >= Duration) return;

            float w = Math.Min(size.Width * 0.405f, size.Height * 0.79f);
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
                    // Perspective shortens both letters and spacing toward the horizon.
                    double z = q / (0.55 + 0.45 * q);
                    int alpha = (int)(255 * Smooth(z / 0.10) * Smooth((1 - z) / 0.18));
                    bool heading = text[0] == '#';
                    if (heading) text = text.Substring(1);
                    float em = (float)(w * (heading ? 0.055 : 0.049) * (1 - 0.45 * z));
                    Color ink = heading ? Color.FromArgb(alpha, 79, 222, 138) : Color.FromArgb(alpha, 128, 194, 153);
                    using (Brush brush = new SolidBrush(ink))
                    using (GraphicsPath path = new GraphicsPath())
                    {
                        path.AddString(text, family, (int)(heading ? FontStyle.Bold : FontStyle.Regular), em,
                            new PointF(center, (float)((1 - z) * size.Height)), format);
                        g.FillPath(brush, path);
                    }
                }
            }
            g.Restore(state);
        }
    }
}
