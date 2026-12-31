using System;
using System.Drawing;

namespace Verdant
{
    // Bounds are inclusive and measured at cell centers. Check only the one-cell
    // ring outside the camera, comparing both generations in the SAME frame.
    internal struct CellBounds
    {
        private readonly int left, top, right, bottom;

        public CellBounds(double x, double y, double width, double height)
        {
            left = (int)Math.Ceiling(x - 0.5);
            top = (int)Math.Ceiling(y - 0.5);
            right = (int)Math.Ceiling(x + width - 0.5) - 1;
            bottom = (int)Math.Ceiling(y + height - 0.5) - 1;
        }

        private static int Index(Life life, int x, int y)
        {
            return (y + life.Height) % life.Height * life.Width + (x + life.Width) % life.Width;
        }

        private bool OutwardBirth(Life life, int x, int y)
        {
            if (life.Cells[Index(life, x, y)] != 1) return false;
            for (int j = Math.Max(top, y - 1); j <= Math.Min(bottom, y + 1); j++)
            for (int k = Math.Max(left, x - 1); k <= Math.Min(right, x + 1); k++)
                if (life.Previous[Index(life, k, j)] != 0) return true;
            return false;
        }

        public bool Crossed(Life life)
        {
            for (int x = left - 1; x <= right + 1; x++)
                if (OutwardBirth(life, x, top - 1) || OutwardBirth(life, x, bottom + 1)) return true;
            for (int y = top; y <= bottom; y++)
                if (OutwardBirth(life, left - 1, y) || OutwardBirth(life, right + 1, y)) return true;
            return false;
        }
    }

    internal sealed class Viewport
    {
        private const double Duration = 2.4;
        public readonly int InitialPitch;
        private double from, target, transition;

        public Viewport(int pitch)
        {
            InitialPitch = pitch;
            Reset();
        }

        public void Reset()
        {
            from = target = InitialPitch;
            transition = -Duration;
        }

        public double Pitch(double time)
        {
            double t = Math.Max(0, Math.Min(1, (time - transition) / Duration));
            return from + (target - from) * t * t * (3 - 2 * t);
        }

        public void Observe(double time, bool crossed)
        {
            // One modest pullback per crossing. Never queue another zoom.
            if (!crossed || target <= 1 || time < transition + Duration) return;
            from = target;
            // Whole-pixel spacing keeps settled symbols sharp and lets the
            // field drift as one piece. Dots can use any spacing.
            double next = from / 1.18;
            target = next > 7 ? Math.Round(next) : Math.Max(1, next);
            transition = time;
        }
    }

    internal sealed class Field : IDisposable
    {
        private const double Fade = 2.4;
        private static readonly double[] Light = LightByAge();
        private Life life;
        private readonly Random random;
        private readonly Symbols symbols;
        private readonly int[] palette;
        private byte[] glyph;
        private readonly int style;
        private readonly Size size;
        private readonly Viewport view;
        private readonly double rate, intensity;
        private double start, end, lastStep;
        private int quietSteps;

        // Every cell that is alive or fading out, where it was last drawn,
        // and how brightly. The rest of the board costs nothing per frame.
        private int count, drawnSize;
        private int[] cells = new int[1024], xs = new int[1024], ys = new int[1024];
        private byte[] shown = new byte[1024];
        private bool moved = true;
        private double drawnPitch;
        private int originX, originY;

        internal readonly Surface Surface;
        internal double CurrentPitch { get; private set; }

        public Field(Size size, Settings settings, int seed)
        {
            this.size = size;
            random = new Random(seed);
            style = settings.Style;
            int shorter = Math.Min(size.Width, size.Height);
            double scale = new double[] { 0.75, 1, 1.4 }[settings.Size];
            int pitch = Math.Max(8, Math.Min(80, (int)Math.Round(Math.Max(10, shorter / 29.0) * scale)));
            rate = new double[] { 1.6, 3.0, 5.0 }[settings.Speed];
            intensity = new double[] { 0.4, 0.74, 1.0 }[settings.Brightness];
            view = new Viewport(pitch);
            symbols = new Symbols(style);
            palette = Symbols.Palette(settings.Tint);
            Surface = new Surface(size.Width, size.Height);
            Restart(0);
        }

        private void Restart(double now)
        {
            int columns = size.Width / view.InitialPitch, rows = size.Height / view.InitialPitch;
            life = new Life(columns + 50, rows + 50);
            life.Seed(random, columns, rows);
            view.Reset();
            quietSteps = 0;
            start = lastStep = now;
            end = now + 65 + random.Next(26);
            ListCells();
            UpdateSymbols();
        }

        private void ListCells()
        {
            Erase();
            count = 0;
            byte[] cur = life.Cells, prev = life.Previous;
            for (int i = 0; i < cur.Length; i++)
            {
                if ((cur[i] | prev[i]) == 0) continue;
                if (count == cells.Length)
                {
                    Array.Resize(ref cells, count * 2);
                    Array.Resize(ref xs, count * 2);
                    Array.Resize(ref ys, count * 2);
                    Array.Resize(ref shown, count * 2);
                }
                cells[count++] = i;
            }
            moved = true;
        }

        private void UpdateSymbols()
        {
            if (glyph == null || glyph.Length != life.Cells.Length) glyph = new byte[life.Cells.Length];
            // Keep the last shape through the death fade.
            for (int n = 0; n < count; n++)
            {
                int i = cells[n];
                if (life.Cells[i] > 0) glyph[i] = (byte)Symbols.Select(style, life.Neighbors(i));
            }
        }

        private static double Smooth(double t)
        {
            t = Math.Min(1, Math.Max(0, t));
            return t * t * (3 - 2 * t);
        }

        private static double[] LightByAge()
        {
            double[] light = new double[256];
            for (int age = 1; age < 256; age++) light[age] = 0.34 + 0.66 / (1 + (age - 1) * 0.22);
            return light;
        }

        // A cell's center is at (x + 0.5, y + 0.5) in world coordinates.
        // Count and draw through the same drifting, wrapped camera.
        private double Left(double time, double pitch)
        {
            return (life.Width - size.Width / pitch) / 2 + time * 0.09;
        }

        private double Top(double time, double pitch)
        {
            return (life.Height - size.Height / pitch) / 2 + time * 0.06;
        }

        private bool AnyVisible(double time, double pitch)
        {
            double left = Left(time, pitch), top = Top(time, pitch);
            double right = left + size.Width / pitch, bottom = top + size.Height / pitch;
            for (int n = 0; n < count; n++)
            {
                if (life.Cells[cells[n]] == 0) continue;
                double x = cells[n] % life.Width + 0.5, y = cells[n] / life.Width + 0.5;
                if (x < left) x += life.Width;
                if (y < top) y += life.Height;
                if (x < right && y < bottom) return true;
            }
            return false;
        }

        private void Grow(double pitch)
        {
            int w = life.Width, h = life.Height;
            if (size.Width / pitch + 32 > w && w < size.Width)
                w = Math.Min(size.Width, Math.Max(w * 2, (int)(size.Width / pitch) + 48));
            if (size.Height / pitch + 32 > h && h < size.Height)
                h = Math.Min(size.Height, Math.Max(h * 2, (int)(size.Height / pitch) + 48));
            if (w != life.Width || h != life.Height) life = life.Expand(w, h);
        }

        private void Erase()
        {
            for (int n = 0; n < count; n++)
            {
                if (shown[n] == 0) continue;
                Surface.Fill(xs[n], ys[n], drawnSize, drawnSize, 0);
                shown[n] = 0;
            }
        }

        // Finds each listed cell on screen. Rounding the camera separately
        // makes every cell shift on the same frame.
        private void Place(double time, double pitch)
        {
            double left = Left(time, pitch), top = Top(time, pitch);
            int x0 = (int)Math.Round(left * pitch), y0 = (int)Math.Round(top * pitch);
            if (!moved && pitch == drawnPitch && x0 == originX && y0 == originY) return;
            Erase();
            moved = false;
            drawnPitch = pitch;
            originX = x0;
            originY = y0;
            bool dots = pitch <= 7;
            drawnSize = dots ? Math.Max(1, (int)Math.Round(pitch * 0.53)) : (int)Math.Round(pitch);
            int firstX = (int)Math.Floor(left), firstY = (int)Math.Floor(top);
            for (int n = 0; n < count; n++)
            {
                int x = cells[n] % life.Width, y = cells[n] / life.Width;
                if (x < firstX) x += life.Width;
                if (y < firstY) y += life.Height;
                xs[n] = (dots ? (int)Math.Floor((x + 0.5) * pitch) - drawnSize / 2 : (int)Math.Round(x * pitch)) - x0;
                ys[n] = (dots ? (int)Math.Floor((y + 0.5) * pitch) - drawnSize / 2 : (int)Math.Round(y * pitch)) - y0;
            }
        }

        // Brings Surface up to date, touching only cells whose position,
        // shape or brightness changed since the last frame.
        public void Render(double now)
        {
            if (now >= end) Restart(now);
            while ((now - lastStep) * rate >= 1)
            {
                lastStep += 1 / rate;
                double elapsed = lastStep - start;
                Erase();
                Grow(view.Pitch(elapsed + 1 / rate));
                life.Step();
                ListCells();
                double pitch = view.Pitch(elapsed);
                if (pitch > 7) UpdateSymbols();
                CellBounds bounds = new CellBounds(Left(elapsed, pitch), Top(elapsed, pitch),
                    size.Width / pitch, size.Height / pitch);
                view.Observe(elapsed, pitch > 1 && bounds.Crossed(life));
                quietSteps = life.Births == 0 || !AnyVisible(elapsed, pitch) ? quietSteps + 1 : 0;
                if (quietSteps > rate * 4) end = Math.Min(end, now + Fade);
            }

            double brightness = intensity * Smooth((now - start) / Fade) * Smooth((end - now) / Fade);
            double t = Smooth((now - lastStep) * rate);
            CurrentPitch = view.Pitch(now - start);
            Place(now - start, CurrentPitch);
            byte[][] masks = CurrentPitch > 7 ? symbols[drawnSize] : null;
            byte[] cur = life.Cells, prev = life.Previous;
            for (int n = 0; n < count; n++)
            {
                if (xs[n] >= size.Width || ys[n] >= size.Height || xs[n] + drawnSize <= 0 || ys[n] + drawnSize <= 0)
                    continue;
                int i = cells[n];
                byte level = (byte)Math.Round(brightness * Symbols.Levels *
                    (Light[prev[i]] * (1 - t) + Light[cur[i]] * t));
                if (level == shown[n]) continue;
                shown[n] = level;
                if (masks != null) Surface.Stamp(masks[glyph[i]], drawnSize, xs[n], ys[n], palette, level << 8);
                else Surface.Fill(xs[n], ys[n], drawnSize, drawnSize, palette[(level << 8) | 255]);
            }
        }

        public void Draw(Graphics target, double now)
        {
            Render(now);
            target.Clear(Color.Black);
            target.DrawImage(Surface.Image, new Rectangle(Point.Empty, size));
        }

        public void Dispose()
        {
            Surface.Dispose();
        }
    }
}
