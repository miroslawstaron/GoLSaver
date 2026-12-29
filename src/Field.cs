using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Verdant
{
    // Visible population is compared to the starting view's capacity. A
    // short hold filters oscillators. Zoom only reverses during a black fade.
    internal sealed class Viewport
    {
        private static readonly double[] Threshold = { 0.085, 0.135, 0.21, 0.30 };
        private static readonly double[] Zoom = { 1, 1.5, 2.15, 3 };
        private const double Duration = 5.0;
        public readonly int InitialPitch, BasePitch;
        private readonly double capacity;
        private double since, transition;
        private int stage;

        public Viewport(Size size, int pitch)
        {
            InitialPitch = pitch;
            BasePitch = Math.Max(6, (pitch + 2) / 3);
            capacity = (double)size.Width * size.Height / (pitch * pitch);
            Reset();
        }

        public void Reset()
        {
            stage = 0;
            since = -1;
            transition = 0;
        }

        private double Spacing(int step)
        {
            return Math.Max(BasePitch, InitialPitch / Zoom[step]);
        }

        public double Pitch(double time)
        {
            if (stage == 0) return InitialPitch;
            if (stage == 4)
            {
                double u = Math.Max(0, Math.Min(1, (time - transition) / 22));
                return Math.Pow(Spacing(3), 1 - u * u * (3 - 2 * u));
            }
            double t = Math.Max(0, Math.Min(1, (time - transition) / Duration));
            double from = Spacing(stage - 1);
            return from + (Spacing(stage) - from) * t * t * (3 - 2 * t);
        }

        public void Observe(double time, int population)
        {
            if (stage == Threshold.Length ||
                time < (stage == 0 ? 2 : transition + Duration)) return;
            double threshold = Math.Min(Threshold[stage], 0.06 * Math.Pow(InitialPitch / Spacing(stage), 2) + 0.025);
            if (population < capacity * threshold) since = -1;
            else if (since < 0) since = time;
            else if (time - since >= 1)
            {
                stage++;
                transition = time;
                since = -1;
            }
        }
    }

    internal sealed class Field : IDisposable
    {
        private const double Fade = 2.4;
        private Life life;
        private readonly Random random;
        private readonly Symbols symbols;
        private byte[] glyph;
        private Bitmap dots;
        private int[] pixels;
        private readonly int style;
        private readonly Size size;
        private readonly Viewport view;
        private readonly double rate, intensity;
        private double start, end, lastStep;
        private int quietSteps;

        internal double CurrentPitch { get; private set; }

        public Field(Size size, Settings settings, int seed)
        {
            this.size = size;
            random = new Random(seed);
            style = settings.Style;
            int shorter = Math.Min(size.Width, size.Height);
            double scale = new double[] { 0.75, 1, 1.4 }[settings.Size];
            int pitch = Math.Max(8, Math.Min(80, (int)Math.Round(Math.Max(10, shorter / 41.0) * scale)));
            rate = new double[] { 1.6, 3.0, 5.0 }[settings.Speed];
            intensity = new double[] { 0.4, 0.74, 1.0 }[settings.Brightness];
            view = new Viewport(size, pitch);

            symbols = new Symbols(pitch, style);
            Restart(0);
        }

        private void Restart(double now)
        {
            int min = view.BasePitch;
            life = new Life((size.Width + min - 1) / min + 48, (size.Height + min - 1) / min + 48);
            life.Seed(random);
            view.Reset();
            quietSteps = 0;
            start = lastStep = now;
            end = now + 65 + random.Next(26);
            UpdateSymbols();
        }

        private void UpdateSymbols()
        {
            if (glyph == null || glyph.Length != life.Cells.Length) glyph = new byte[life.Cells.Length];
            // Keep the last shape through the death fade.
            for (int i = 0; i < glyph.Length; i++)
                if (life.Cells[i] > 0) glyph[i] = (byte)Symbols.Select(style, life.Neighbors(i));
        }

        private static double Smooth(double t)
        {
            t = Math.Min(1, Math.Max(0, t));
            return t * t * (3 - 2 * t);
        }

        private static double Light(int age)
        {
            if (age == 0) return 0;
            return 0.34 + 0.66 / (1 + (age - 1) * 0.22);
        }

        // A cell's center is at (x + 0.5, y + 0.5) in world coordinates.
        // Count and draw through the same drifting, wrapped camera.
        private int Visit(Graphics target, double time, double pitch, double brightness, double t)
        {
            double left = (life.Width - size.Width / pitch) / 2 + time * 0.09;
            double top = (life.Height - size.Height / pitch) / 2 + time * 0.06;
            double right = left + size.Width / pitch, bottom = top + size.Height / pitch;
            if (target == null && pitch == 1 && life.Width == size.Width && life.Height == size.Height)
                return life.Population;
            int visible = 0;
            for (int y = (int)Math.Floor(top); y < bottom; y++)
            {
                int row = (y % life.Height) * life.Width;
                for (int x = (int)Math.Floor(left); x < right; x++)
                {
                    int i = row + x % life.Width;
                    int age = life.Cells[i];
                    if (target == null)
                    {
                        if (age > 0 && x + 0.5 >= left && x + 0.5 < right &&
                            y + 0.5 >= top && y + 0.5 < bottom) visible++;
                        continue;
                    }
                    if (age == 0 && life.Previous[i] == 0) continue;
                    double light = Light(life.Previous[i]) * (1 - t) + Light(age) * t;
                    int level = (int)Math.Round(brightness * light * Symbols.Levels);
                    if (level == 0) continue;

                    float px = (float)((x - left) * pitch), py = (float)((y - top) * pitch);
                    if (pitch == view.InitialPitch)
                    {
                        target.DrawImageUnscaled(symbols[glyph[i], level], (int)Math.Round(px), (int)Math.Round(py));
                    }
                    else
                    {
                        target.DrawImage(symbols[glyph[i], level], px, py, (float)pitch, (float)pitch);
                    }
                }
            }
            return visible;
        }

        private void Grow(double pitch)
        {
            int w = life.Width, h = life.Height;
            if (size.Width / pitch + 32 > w && w < size.Width)
                w = Math.Min(size.Width, Math.Max(w * 2, (int)(size.Width / pitch) + 48));
            if (size.Height / pitch + 32 > h && h < size.Height)
                h = Math.Min(size.Height, Math.Max(h * 2, (int)(size.Height / pitch) + 48));
            if (w != life.Width || h != life.Height) life = life.Expand(w, h, random);
        }

        // At long range use one raster upload instead of a drawing call
        // per live cell. One screen pixel is the final grid spacing.
        private void DrawDots(Graphics target, double elapsed, double pitch, double brightness, double t)
        {
            int w = size.Width, h = size.Height;
            if (dots == null)
            {
                dots = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                pixels = new int[w * h];
            }
            else Array.Clear(pixels, 0, pixels.Length);
            double left = (life.Width - w / pitch) / 2 + elapsed * 0.09;
            double top = (life.Height - h / pitch) / 2 + elapsed * 0.06;
            int diameter = Math.Max(1, (int)Math.Round(pitch * 0.53));
            byte[] cur = life.Cells, prev = life.Previous;
            for (int y = (int)top; y < top + h / pitch; y++)
            {
                int row = y % life.Height * life.Width;
                int py = (int)Math.Floor((y - top + 0.5) * pitch) - diameter / 2;
                int column = (int)left % life.Width;
                for (int x = (int)left; x < left + w / pitch; x++)
                {
                    int i = row + column;
                    if (++column == life.Width) column = 0;
                    if (cur[i] == 0 && prev[i] == 0) continue;
                    double l = brightness * (Light(prev[i]) * (1 - t) + Light(cur[i]) * t);
                    int rgb = ((int)(81 * l) << 16) | ((int)(236 * l) << 8) | (int)(142 * l);
                    int px = (int)Math.Floor((x - left + 0.5) * pitch) - diameter / 2;
                    if (diameter == 1)
                    {
                        if ((uint)px < (uint)w && (uint)py < (uint)h) pixels[py * w + px] = rgb;
                        continue;
                    }
                    for (int j = Math.Max(0, py); j < Math.Min(h, py + diameter); j++)
                    for (int k = Math.Max(0, px); k < Math.Min(w, px + diameter); k++)
                        pixels[j * w + k] = rgb;
                }
            }
            BitmapData data = dots.LockBits(new Rectangle(Point.Empty, size),
                ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
            finally { dots.UnlockBits(data); }
            target.DrawImageUnscaled(dots, 0, 0);
        }

        public void Draw(Graphics target, double now)
        {
            if (now >= end) Restart(now);
            while ((now - lastStep) * rate >= 1)
            {
                lastStep += 1 / rate;
                double elapsed = lastStep - start;
                Grow(view.Pitch(elapsed + 1 / rate));
                life.Step();
                if (view.Pitch(elapsed) > 7) UpdateSymbols();
                int visible = Visit(null, elapsed, view.Pitch(elapsed), 0, 0);
                view.Observe(elapsed, visible);
                quietSteps = life.Births == 0 || life.Population < life.Cells.Length * 0.025 || visible == 0
                    ? quietSteps + 1 : 0;
                if (quietSteps > rate * 4) end = Math.Min(end, now + Fade);
            }

            double brightness = intensity * Smooth((now - start) / Fade) * Smooth((end - now) / Fade);
            double t = Smooth((now - lastStep) * rate);
            CurrentPitch = view.Pitch(now - start);
            if (CurrentPitch <= 7)
            {
                DrawDots(target, now - start, CurrentPitch, brightness, t);
                return;
            }
            target.Clear(Color.Black);
            target.InterpolationMode = InterpolationMode.Bilinear;
            target.PixelOffsetMode = PixelOffsetMode.Half;
            Visit(target, now - start, CurrentPitch, brightness, t);
        }

        public void Dispose()
        {
            symbols.Dispose();
            if (dots != null) dots.Dispose();
        }
    }
}
