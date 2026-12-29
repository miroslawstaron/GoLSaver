using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Verdant
{
    internal static class Tests
    {
        private static void Check(bool success, string message)
        {
            if (!success) throw new Exception(message);
        }

        private static void CheckLife()
        {
            Life block = new Life(6, 6);
            foreach (int i in new int[] { 0, 5, 30, 35 }) block.Cells[i] = 1;
            for (int i = 0; i < 300; i++) block.Step();
            Check(block.Population == 4 && block.Births == 0 && block.Cells[0] == 255, "Wrapped block");

            Life blinker = new Life(5, 5);
            blinker.Cells[11] = blinker.Cells[12] = blinker.Cells[13] = 1;
            blinker.Step();
            Check(blinker.Population == 3 && blinker.Births == 2 && blinker.Cells[7] == 1
                && blinker.Cells[12] == 2 && blinker.Cells[17] == 1, "Blinker rotation");
            blinker.Step();
            Check(blinker.Cells[11] == 1 && blinker.Cells[12] == 3 && blinker.Cells[13] == 1, "Blinker return");

            Life glider = new Life(8, 8);
            int[] pattern = { 1, 10, 16, 17, 18 };
            foreach (int index in pattern) glider.Cells[index] = 1;
            for (int i = 0; i < 4; i++) glider.Step();
            Check(glider.Population == 5, "Glider population");
            foreach (int index in pattern) Check(glider.Cells[index + 9] > 0, "Glider motion");
            Console.WriteLine("Passed: toroidal block, age saturation, blinker and glider.");
        }

        private static void CheckSymbolsAndZoom()
        {
            Life center = new Life(3, 3);
            center.Cells[4] = 1;
            int[] neighbors = { 0, 1, 2, 3, 5, 6, 7, 8 };
            for (int n = 0; n <= 8; n++)
            {
                if (n > 0) center.Cells[neighbors[n - 1]] = 10;
                int count = center.Neighbors(4);
                Check(count == n && Symbols.Select(0, count) == n, "Glyph for " + n);
                Check(Symbols.Select(1, count) == (n == 2 || n == 3 ? 1 : 0), "Binary survival");
                Check(Symbols.Select(2, count) == 0, "Dot style");
            }

            Viewport view = new Viewport(new Size(1920, 1080), 27);
            for (int i = 0; i < 80; i++) view.Observe(i / 4.0, i == 30 ? 900 : 40);
            Check(view.Pitch(20) == 27, "Sparse or transient population");
            double previous = 27;
            for (int i = 80; i <= 280; i++)
            {
                double time = i / 4.0;
                view.Observe(time, 1000);
                double pitch = view.Pitch(time);
                Check(pitch <= previous && previous - pitch < 1, "Gradual zoom");
                previous = pitch;
            }
            Check(previous == 1, "Single-pixel resolution");
            view.Observe(71, 10);
            Check(view.Pitch(72) == 1, "No zoom oscillation");
            view.Reset();
            Check(view.Pitch(0) == 27, "Zoom resets for new field");
            Console.WriteLine("Passed: glyphs, binary survival, sparse field, dense field, zoom stability.");
        }

        private static void CheckArguments()
        {
            IntPtr host;
            Check(Program.Parse(new string[0], out host) == "c", "Default mode");
            Check(Program.Parse(new[] { "/P", "123" }, out host) == "p" && (long)host == 123, "Preview mode");
            Check(Program.Parse(new[] { "-c:789" }, out host) == "c" && (long)host == 789, "Config mode");
            Check(Program.Parse(new[] { "/s" }, out host) == "s" && host == IntPtr.Zero, "Saver mode");
            Check(Program.Parse(new[] { "/p:bad" }, out host) == "p" && host == IntPtr.Zero, "Bad handle");
            Console.WriteLine("Passed: Windows command lines.");
        }

        private static void CheckRender()
        {
            using (Bitmap frame = new Bitmap(1280, 720))
            using (Graphics output = Graphics.FromImage(frame))
            using (Field field = new Field(frame.Size, new Settings(), 42))
            {
                field.Draw(output, 0);
                Check(frame.GetPixel(300, 240).ToArgb() == Color.Black.ToArgb(), "Fade from black");
                field.Draw(output, 5.5);
                frame.Save(@"artifacts\Preview.png", ImageFormat.Png);
                int max = 0, dark = 0;
                for (int y = 0; y < frame.Height; y += 3)
                for (int x = 0; x < frame.Width; x += 3)
                {
                    Color pixel = frame.GetPixel(x, y);
                    Check(pixel.R <= pixel.G && pixel.B <= pixel.G, "Non-green pixel");
                    max = Math.Max(max, pixel.G);
                    if (pixel.G == 0) dark++;
                }
                Console.WriteLine("Default frame: peak green {0}/255, {1:F1}% black samples.", max,
                    100.0 * dark / (((frame.Width + 2) / 3) * ((frame.Height + 2) / 3)));
                Check(max > 90 && max < 190 && dark > 65000, "Brightness and black coverage");
                Stopwatch watch = Stopwatch.StartNew();
                for (int i = 1; i <= 100; i++) field.Draw(output, 5.5 + i / 30.0);
                Console.WriteLine("1280 x 720: {0:F2} ms per offscreen frame.", watch.Elapsed.TotalMilliseconds / 100);
                field.Draw(output, 24);
                Console.WriteLine("Measured pitch at 24 seconds: {0:F2} px (started at 18).", field.CurrentPitch);
                Check(field.CurrentPitch < 18 && field.CurrentPitch >= 1, "Population drives the camera");
                frame.Save(@"artifacts\Expanded.png", ImageFormat.Png);
                field.Draw(output, 55);
                Check(field.CurrentPitch == 1, "One pixel per cell in the live simulation");
                frame.Save(@"artifacts\Pixels.png", ImageFormat.Png);
                Guide.Draw(output, frame.Size, 23);
                frame.Save(@"artifacts\Guide.png", ImageFormat.Png);
                output.Clear(Color.White);
                Guide.Draw(output, frame.Size, Guide.Duration + 0.1);
                Guide.Draw(output, frame.Size, Guide.Duration + 29.99);
                Check(frame.GetPixel(1100, 300).ToArgb() == Color.White.ToArgb(), "30-second clear interval");
                Guide.Draw(output, frame.Size, Guide.Duration + Guide.Pause + 8);
                Check(frame.GetPixel(1100, 300).ToArgb() != Color.White.ToArgb(), "Guide restarts");
            }
            for (int i = 0; i < 3; i++)
            using (Bitmap frame = new Bitmap(153, 94))
            using (Graphics output = Graphics.FromImage(frame))
            using (Field field = new Field(frame.Size, new Settings { Style = i, Size = i, Speed = i, Brightness = i }, 12))
            {
                for (int step = 0; step < 1000; step++) field.Draw(output, step / 5.0);
                field.Draw(output, 50000);
                field.Draw(output, 50004);
            }
            Console.WriteLine("Passed: rendering, three styles, field renewals, long pause.");
        }

        private static void CheckLarge()
        {
            Life life = new Life(256, 256);
            Random random = new Random(12);
            for (int i = 0; i < life.Cells.Length; i++)
                life.Cells[i] = (byte)(random.Next(4) == 0 ? 1 : 0);
            byte[] expected = new byte[life.Cells.Length];
            for (int i = 0; i < expected.Length; i++)
            {
                int n = life.Neighbors(i);
                expected[i] = (byte)(n == 3 || (life.Cells[i] == 1 && n == 2) ? life.Cells[i] + 1 : 0);
            }
            life.Step();
            Life grown = life.Expand(512, 512, random);
            for (int i = 0; i < expected.Length; i++)
                Check(grown.Cells[(128 + i / 256) * 512 + 128 + i % 256] == expected[i], "Large board rule parity");
            using (Bitmap frame = new Bitmap(3840, 2160))
            using (Graphics output = Graphics.FromImage(frame))
            using (Field field = new Field(frame.Size, new Settings(), 42))
            {
                field.Draw(output, 55);
                Check(field.CurrentPitch == 1, "4K single-pixel zoom");
                Stopwatch timer = Stopwatch.StartNew();
                for (int i = 1; i <= 15; i++) field.Draw(output, 55 + i / 15.0);
                Console.WriteLine("4K at one pixel per cell: {0:F1} ms/frame", timer.Elapsed.TotalMilliseconds / 15);
            }
        }

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            CheckLife();
            CheckSymbolsAndZoom();
            CheckArguments();
            CheckRender();
            CheckLarge();
        }
    }
}
