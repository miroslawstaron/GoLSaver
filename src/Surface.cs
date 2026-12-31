using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Verdant
{
    // A frame kept in memory that remembers which parts changed, so only
    // those parts are sent to the screen.
    internal sealed class Surface : IDisposable
    {
        private const int Band = 64;
        public readonly int Width, Height;
        public readonly int[] Pixels;
        public readonly Bitmap Image; // Shares its memory with Pixels.
        private readonly GCHandle pin;
        private readonly int[] left, right;

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public int Size, Width, Height;
            public short Planes, Bits;
            public int Compression, ImageSize, XPels, YPels, Used, Important;
        }

        [DllImport("gdi32.dll")]
        private static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, int width, int height,
            int sourceX, int sourceY, int firstLine, int lines, IntPtr bits, ref Header info, int usage);

        public Surface(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new int[width * height];
            pin = GCHandle.Alloc(Pixels, GCHandleType.Pinned);
            Image = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, pin.AddrOfPinnedObject());
            left = new int[(height + Band - 1) / Band];
            right = new int[left.Length];
            Mark(0, 0, width, height);
        }

        public void Mark(int x, int y, int width, int height)
        {
            int x1 = Math.Min(Width, x + width), y1 = Math.Min(Height, y + height);
            x = Math.Max(0, x);
            y = Math.Max(0, y);
            if (x >= x1 || y >= y1) return;
            for (int b = y / Band; b <= (y1 - 1) / Band; b++)
            {
                if (right[b] == 0) { left[b] = x; right[b] = x1; continue; }
                if (x < left[b]) left[b] = x;
                if (x1 > right[b]) right[b] = x1;
            }
        }

        // Moves the changed areas into the list, one rectangle per band.
        public void TakeChanges(List<Rectangle> changes)
        {
            changes.Clear();
            for (int b = 0; b < right.Length; b++)
            {
                if (right[b] == 0) continue;
                changes.Add(Rectangle.FromLTRB(left[b], b * Band, right[b], Math.Min(Height, (b + 1) * Band)));
                right[b] = 0;
            }
        }

        public void Fill(int x, int y, int width, int height, int color)
        {
            int x1 = Math.Min(Width, x + width), y1 = Math.Min(Height, y + height);
            int x0 = Math.Max(0, x);
            for (int j = Math.Max(0, y); j < y1; j++)
            for (int i = j * Width + x0, end = j * Width + x1; i < end; i++)
                Pixels[i] = color;
            Mark(x, y, width, height);
        }

        // Draws a square brightness mask through a 256-entry palette slice.
        public void Stamp(byte[] mask, int pitch, int x, int y, int[] palette, int offset)
        {
            int x0 = Math.Max(0, -x), x1 = Math.Min(pitch, Width - x);
            int y1 = Math.Min(pitch, Height - y);
            for (int j = Math.Max(0, -y); j < y1; j++)
            {
                int source = j * pitch + x0, target = (y + j) * Width + x + x0;
                for (int i = x0; i < x1; i++) Pixels[target++] = palette[offset + mask[source++]];
            }
            Mark(x, y, pitch, pitch);
        }

        // Copies an area straight to a window, whose client area shows this
        // surface with its top left corner at (originX, 0).
        public void Present(IntPtr dc, Rectangle area, int originX)
        {
            area.Intersect(new Rectangle(0, 0, Width, Height));
            if (area.Width <= 0 || area.Height <= 0) return;
            // Point at the first row needed. A negative height means top-down.
            Header info = new Header { Size = 40, Width = Width, Height = -area.Height, Planes = 1, Bits = 32 };
            SetDIBitsToDevice(dc, area.X + originX, area.Y, area.Width, area.Height, area.X, 0, 0, area.Height,
                Marshal.UnsafeAddrOfPinnedArrayElement(Pixels, area.Y * Width), ref info, 0);
        }

        public void Dispose()
        {
            Image.Dispose();
            if (pin.IsAllocated) pin.Free();
        }
    }
}
