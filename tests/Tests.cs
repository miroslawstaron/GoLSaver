using System;
using System.Collections.Generic;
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

            CellBounds bounds = new CellBounds(3, 3, 6, 6);
            for (int i = 0; i < 4; i++)
            {
                Life edge = new Life(12, 12);
                int start = i < 2 ? 5 * 12 + (i == 0 ? 3 : 8) : (i == 2 ? 3 : 8) * 12 + 5;
                int stride = i < 2 ? 12 : 1;
                edge.Cells[start - stride] = edge.Cells[start] = edge.Cells[start + stride] = 1;
                edge.Step();
                Check(bounds.Crossed(edge), "Blinker crossed edge " + i);
                Check(!new CellBounds(1, 1, 10, 10).Crossed(edge), "Blinker stayed inside");
            }
            Life outside = new Life(12, 12);
            outside.Cells[16] = outside.Cells[17] = outside.Cells[18] = 1;
            outside.Step();
            Check(!bounds.Crossed(outside), "Unrelated off-screen birth");
            Life dense = new Life(12, 12);
            for (int y = 3; y < 9; y++)
            for (int x = 3; x < 9; x++)
                dense.Cells[y * 12 + x] = 20;
            Check(!bounds.Crossed(dense), "Density alone cannot trigger zoom");

            Viewport view = new Viewport(27);
            view.Observe(60, false);
            Check(view.Pitch(60) == 27, "No timed zoom");
            view.Observe(61, true);
            Check(view.Pitch(61) == 27 && view.Pitch(62) < 27, "Gradual zoom on crossing");
            Check(view.Pitch(65) == view.Pitch(150) && view.Pitch(150) > 20, "Zoom stops after one step");
            for (int i = 0; i < 30; i++) view.Observe(160 + 3 * i, true);
            Check(view.Pitch(260) == 1, "Single-pixel limit after repeated crossings");
            view.Reset();
            Check(view.Pitch(0) == 27, "Opening scale restored");
            Console.WriteLine("Passed: glyphs, binary survival, all four edges and zoom stability.");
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
                Check(field.CurrentPitch == 25, "Close opening view");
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
                Console.WriteLine("Measured pitch at 24 seconds: {0:F2} px (started at 25).", field.CurrentPitch);
                Check(field.CurrentPitch <= 25 && field.CurrentPitch >= 1, "Valid spacing");
                frame.Save(@"artifacts\Expanded.png", ImageFormat.Png);
                Guide.Draw(output, frame.Size, 23, new Settings().Tint);
                frame.Save(@"artifacts\Guide.png", ImageFormat.Png);
                output.Clear(Color.White);
                Guide.Draw(output, frame.Size, Guide.Duration + 0.1, new Settings().Tint);
                Guide.Draw(output, frame.Size, Guide.Duration + 29.99, new Settings().Tint);
                Check(frame.GetPixel(1100, 300).ToArgb() == Color.White.ToArgb(), "30-second clear interval");
                Guide.Draw(output, frame.Size, Guide.Duration + Guide.Pause + 8, new Settings().Tint);
                Check(frame.GetPixel(1100, 300).ToArgb() != Color.White.ToArgb(), "Guide restarts");
            }
            for (int index = 1; index <= 2; index++)
            {
                Settings options = new Settings { Palette = index };
                using (Bitmap sample = new Bitmap(1280, 720))
                using (Graphics canvas = Graphics.FromImage(sample))
                using (Field colored = new Field(sample.Size, options, 42))
                {
                    colored.Draw(canvas, 13);
                    Guide.Draw(canvas, sample.Size, 23, options.Tint);
                    int lit = 0;
                    for (int y = 0; y < sample.Height; y += 2)
                    for (int x = 0; x < sample.Width; x += 2)
                    {
                        Color c = sample.GetPixel(x, y);
                        if (c.G < 20) continue;
                        Check(index == 1 ? c.R > c.G && c.G > c.B : c.B > c.G && c.G > c.R, "Palette coverage");
                        lit++;
                    }
                    Check(lit > 500, "Tinted preview");
                    sample.Save(index == 1 ? @"artifacts\Sepia.png" : @"artifacts\Ice.png", ImageFormat.Png);
                }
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
            Life grown = life.Expand(512, 512);
            for (int i = 0; i < expected.Length; i++)
                Check(grown.Cells[(128 + i / 256) * 512 + 128 + i % 256] == expected[i], "Large board rule parity");
            using (Bitmap frame = new Bitmap(3840, 2160))
            using (Graphics output = Graphics.FromImage(frame))
            using (Field field = new Field(frame.Size, new Settings(), 42))
            {
                field.Draw(output, 0);
                Check(field.CurrentPitch == 74, "4K starts with large glyphs");
                field.Draw(output, 55);
                Stopwatch timer = Stopwatch.StartNew();
                for (int i = 1; i <= 15; i++) field.Draw(output, 55 + i / 15.0);
                Console.WriteLine("4K rendering: {0:F1} ms/frame", timer.Elapsed.TotalMilliseconds / 15);
            }
        }

        private static void CheckCovered(int[] before, Surface surface, List<Rectangle> changes, string name)
        {
            for (int i = 0; i < before.Length; i++)
            {
                if (before[i] == surface.Pixels[i]) continue;
                bool covered = false;
                foreach (Rectangle r in changes) covered |= r.Contains(i % surface.Width, i / surface.Width);
                Check(covered, name + " changed outside the reported area");
            }
            Array.Copy(surface.Pixels, before, before.Length);
        }

        private static void CheckSame(Surface a, Surface b, string name)
        {
            for (int i = 0; i < a.Pixels.Length; i++)
                Check(a.Pixels[i] == b.Pixels[i], name + " differs from a full redraw at " + i);
        }

        // Partial updates must match a renderer that skipped the frames
        // between, and every changed pixel must be reported.
        private static void CheckPartialUpdates()
        {
            Size size = new Size(640, 360);
            for (int style = 0; style < 3; style++)
            {
                Settings options = new Settings { Style = style, Speed = style };
                List<Rectangle> changes = new List<Rectangle>(), panelChanges = new List<Rectangle>();
                long sent = 0;
                int frames = 0;
                bool dots = false;
                using (Field field = new Field(size, options, 42), sparse = new Field(size, options, 42))
                using (Guide.Overlay overlay = new Guide.Overlay(size, options.Tint))
                {
                    int[] before = new int[field.Surface.Pixels.Length];
                    int[] panelBefore = new int[overlay.Surface.Pixels.Length];
                    for (double time = 0; time < 60; time += 0.047, frames++)
                    {
                        field.Render(time);
                        field.Surface.TakeChanges(changes);
                        CheckCovered(before, field.Surface, changes, "Field");
                        foreach (Rectangle r in changes) sent += r.Width * r.Height;
                        overlay.Render(field.Surface, changes, time);
                        overlay.Surface.TakeChanges(panelChanges);
                        CheckCovered(panelBefore, overlay.Surface, panelChanges, "Guide");
                        dots |= field.CurrentPitch <= 7;
                        if (frames % 37 != 0) continue;
                        sparse.Render(time);
                        CheckSame(field.Surface, sparse.Surface, "Field");
                        using (Guide.Overlay fresh = new Guide.Overlay(size, options.Tint))
                        {
                            fresh.Render(sparse.Surface, new List<Rectangle>(), time);
                            if (fresh.Active) CheckSame(overlay.Surface, fresh.Surface, "Guide");
                        }
                    }
                }
                Console.WriteLine("Style {0}: {1:F0}% of the screen sent per frame{2}.", style,
                    100.0 * sent / frames / (size.Width * size.Height), dots ? ", including dots" : "");
            }
            Console.WriteLine("Passed: partial updates match full redraws.");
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
            CheckPartialUpdates();
        }
    }
}
