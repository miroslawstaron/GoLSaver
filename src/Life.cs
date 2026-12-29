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

        public void Seed(Random random)
        {
            // Patches of different densities leave pockets of black between colonies.
            double phase = random.NextDouble() * 2 * Math.PI;
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                double density = 0.235 + 0.13 * Math.Sin(phase + x * 0.19 + y * 0.13)
                                       + 0.09 * Math.Cos(y * 0.31 - x * 0.12 - phase);
                Cells[y * Width + x] = (byte)(random.NextDouble() < density ? 1 : 0);
            }
            for (int i = 0; i < 6; i++) Step();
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

        public void Step()
        {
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
