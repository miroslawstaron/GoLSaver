using System;

namespace Verdant
{
    // Zero is dead. Positive ages let the renderer dim survivors without
    // changing the population that Conway's rules see.
    internal sealed class Life
    {
        public readonly int Width, Height;
        public byte[] Cells { get; private set; }
        public byte[] Previous { get; private set; }
        public int Population { get; private set; }
        public int Births { get; private set; }

        public Life(int width, int height)
        {
            Width = width;
            Height = height;
            Cells = new byte[width * height];
            Previous = new byte[Cells.Length];
        }

        public void Seed(Random random, int columns, int rows)
        {
            // Patches of different densities leave pockets of black between colonies.
            double phase = random.NextDouble() * 2 * Math.PI;
            int cx = Width / 2, cy = Height / 2;
            int rx = Math.Max(2, (int)(columns * 0.41));
            int ry = Math.Max(2, (int)(rows * 0.41));
            for (int y = cy - ry; y < cy + ry; y++)
            for (int x = cx - rx; x < cx + rx; x++)
            {
                double density = 0.235 + 0.13 * Math.Sin(phase + x * 0.19 + y * 0.13)
                                       + 0.09 * Math.Cos(y * 0.31 - x * 0.12 - phase);
                Cells[y * Width + x] = (byte)(random.NextDouble() < density ? 1 : 0);
            }
            // Leave a clear margin at startup, including after the first step.
            if (columns < 12 || rows < 10)
            {
                Array.Clear(Cells, 0, Cells.Length);
                int c = cy * Width + cx;
                Cells[c - Width] = Cells[c - Width + 1] = Cells[c - 1] = Cells[c] = Cells[c + Width] = 1;
            }
            Step();
        }

        public int Neighbors(int index)
        {
            int x = index % Width, row = index - x;
            int above = row == 0 ? Cells.Length - Width : row - Width;
            int below = row + Width == Cells.Length ? 0 : row + Width;
            int left = x == 0 ? Width - 1 : x - 1;
            int right = x + 1 == Width ? 0 : x + 1;
            byte[] src = Cells;
            return (src[above + left] > 0 ? 1 : 0) + (src[above + x] > 0 ? 1 : 0)
                 + (src[above + right] > 0 ? 1 : 0) + (src[row + left] > 0 ? 1 : 0)
                 + (src[row + right] > 0 ? 1 : 0) + (src[below + left] > 0 ? 1 : 0)
                 + (src[below + x] > 0 ? 1 : 0) + (src[below + right] > 0 ? 1 : 0);
        }

        public static bool Survives(int neighbors)
        {
            return neighbors == 2 || neighbors == 3;
        }

        public Life Expand(int width, int height)
        {
            Life next = new Life(width, height);
            int dx = (width - Width) / 2, dy = (height - Height) / 2;
            // New space starts empty. Center both generations to preserve fades.
            for (int y = 0; y < Height; y++)
            {
                int offset = (dy + y) * width + dx;
                Array.Copy(Cells, y * Width, next.Cells, offset, Width);
                Array.Copy(Previous, y * Width, next.Previous, offset, Width);
            }
            return next;
        }

        // Counting outward from live cells keeps large, mostly empty boards
        // inexpensive. The counts fit in one byte per cell.
        private byte[] counts;

        private void StepLarge()
        {
            byte[] src = Cells, dst = Previous;
            if (counts == null) counts = new byte[src.Length];
            else Array.Clear(counts, 0, counts.Length);
            byte[] n = counts;
            for (int y = 0; y < Height; y++)
            {
                int row = y * Width;
                int up = y == 0 ? src.Length - Width : row - Width;
                int down = y + 1 == Height ? 0 : row + Width;
                for (int x = 0; x < Width; x++)
                {
                    if (src[row + x] == 0) continue;
                    int l = x == 0 ? Width - 1 : x - 1, r = x + 1 == Width ? 0 : x + 1;
                    n[up+l]++; n[up+x]++; n[up+r]++;
                    n[row+l]++; n[row+r]++;
                    n[down+l]++; n[down+x]++; n[down+r]++;
                }
            }
            int population = 0, births = 0;
            for (int i = 0; i < src.Length; i++)
            {
                if (n[i] != 3 && (n[i] != 2 || src[i] == 0)) { dst[i] = 0; continue; }
                dst[i] = (byte)Math.Min(255, src[i] + 1);
                population++;
                if (src[i] == 0) births++;
            }
            Population = population;
            Births = births;
            Cells = dst;
            Previous = src;
        }

        public void Step()
        {
            if (Cells.Length >= 65536) { StepLarge(); return; }
            byte[] src = Cells, dst = Previous;
            Births = Population = 0;
            for (int i = 0; i < src.Length; i++)
            {
                int n = Neighbors(i);
                int age = src[i];
                bool alive = age == 0 ? n == 3 : Survives(n);
                dst[i] = alive ? (byte)Math.Min(255, age + 1) : (byte)0;
                if (alive) Population++;
                if (alive && age == 0) Births++;
            }
            Cells = dst;
            Previous = src;
        }
    }
}
