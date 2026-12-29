using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Verdant
{
    // Visible population is compared to the starting view's capacity. A
    // short hold filters oscillators. Zoom only reverses during a black fade.
    internal sealed class Viewport
    {
        private static readonly double[] Threshold = { 0.095, 0.16, 0.27 };
        private static readonly double[] Zoom = { 1, 1.5, 2.15, 3 };
        private const double Duration = 5.0;
        public readonly int InitialPitch, MinPitch;
        private readonly double capacity;
        private double since, transition;
        private int stage;

        public Viewport(Size size, int pitch)
        {
            InitialPitch = pitch;
            MinPitch = Math.Max(6, (pitch + 2) / 3);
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
            return Math.Max(MinPitch, InitialPitch / Zoom[step]);
        }

        public double Pitch(double time)
        {
            if (stage == 0) return InitialPitch;
            double t = Math.Max(0, Math.Min(1, (time - transition) / Duration));
            double from = Spacing(stage - 1);
            return from + (Spacing(stage) - from) * t * t * (3 - 2 * t);
        }

        public void Observe(double time, int population)
        {
            if (stage == Threshold.Length || Spacing(stage) <= MinPitch ||
                time < (stage == 0 ? 2 : transition + Duration)) return;
            if (population < capacity * Threshold[stage]) since = -1;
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
        private readonly Life life;
        private readonly Random random;
        private readonly Symbols symbols, small;
        private readonly int[] glyph;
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

            // Simulate the outer colonies from the very first generation.
            // Changing the view never replaces a cell or changes its neighbors.
            int min = view.MinPitch;
            life = new Life(Math.Max(12, (size.Width + min - 1) / min),
                            Math.Max(10, (size.Height + min - 1) / min));
            glyph = new int[life.Cells.Length];
            symbols = new Symbols(pitch, style);
            small = new Symbols(min, style);
            Restart(0);
        }

        private void Restart(double now)
        {
            life.Seed(random);
            view.Reset();
            quietSteps = 0;
            start = lastStep = now;
            end = now + 65 + random.Next(26);
            UpdateSymbols();
        }

        private void UpdateSymbols()
        {
            // Keep the last shape through the death fade.
            for (int i = 0; i < glyph.Length; i++)
                if (life.Cells[i] > 0) glyph[i] = Symbols.Select(style, life.Neighbors(i));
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
                    if (pitch == view.MinPitch || pitch == view.InitialPitch)
                    {
                        Symbols atlas = pitch == view.MinPitch ? small : symbols;
                        target.DrawImageUnscaled(atlas[glyph[i], level], (int)Math.Round(px), (int)Math.Round(py));
                    }
                    else
                    {
                        target.DrawImage(symbols[glyph[i], level], px, py, (float)pitch, (float)pitch);
                    }
                }
            }
            return visible;
        }

        public void Draw(Graphics target, double now)
        {
            if (now >= end) Restart(now);
            while ((now - lastStep) * rate >= 1)
            {
                lastStep += 1 / rate;
                life.Step();
                UpdateSymbols();
                double elapsed = lastStep - start;
                int visible = Visit(null, elapsed, view.Pitch(elapsed), 0, 0);
                view.Observe(elapsed, visible);
                quietSteps = life.Births == 0 || life.Population < glyph.Length * 0.035 || visible == 0
                    ? quietSteps + 1 : 0;
                if (quietSteps > rate * 4) end = Math.Min(end, now + Fade);
            }

            double brightness = intensity * Smooth((now - start) / Fade) * Smooth((end - now) / Fade);
            double t = Smooth((now - lastStep) * rate);
            CurrentPitch = view.Pitch(now - start);
            target.Clear(Color.Black);
            target.InterpolationMode = InterpolationMode.Bilinear;
            target.PixelOffsetMode = PixelOffsetMode.Half;
            Visit(target, now - start, CurrentPitch, brightness, t);
        }

        public void Dispose()
        {
            symbols.Dispose();
            small.Dispose();
        }
    }
}
