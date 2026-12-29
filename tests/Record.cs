using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Tint = System.Windows.Media.Color;

namespace Verdant
{
    // A short, looping excerpt from the production renderer. Only the fade
    // at the loop boundary is specific to the recording.
    internal static class Record
    {
        [STAThread]
        public static void Main()
        {
            const int width = 864, height = 486, frames = 160;
            List<Tint> greens = new List<Tint>();
            for (int i = 0; i < 256; i++)
                greens.Add(Tint.FromRgb((byte)(i * 81 / 236), (byte)i, (byte)(i * 142 / 236)));
            BitmapPalette palette = new BitmapPalette(greens);
            GifBitmapEncoder encoder = new GifBitmapEncoder();
            using (Bitmap frame = new Bitmap(width, height, PixelFormat.Format32bppRgb))
            using (Graphics output = Graphics.FromImage(frame))
            using (Field field = new Field(frame.Size, new Settings(), 42))
            {
                int[] rgb = new int[width * height];
                byte[] indices = new byte[rgb.Length];
                for (int i = 0; i < frames; i++)
                {
                    field.Draw(output, 2.5 + i * 0.05);
                    BitmapData data = frame.LockBits(new Rectangle(0, 0, width, height),
                        ImageLockMode.ReadOnly, frame.PixelFormat);
                    Marshal.Copy(data.Scan0, rgb, 0, rgb.Length);
                    frame.UnlockBits(data);
                    double fade = Math.Min(1, Math.Min(i + 1, frames - i) / 15.0);
                    for (int k = 0; k < rgb.Length; k++)
                        indices[k] = (byte)(((rgb[k] >> 8) & 255) * fade);
                    BitmapSource sample = BitmapSource.Create(width, height, 96, 96,
                        System.Windows.Media.PixelFormats.Indexed8, palette, indices, width);
                    encoder.Frames.Add(BitmapFrame.Create(sample));
                }
            }

            using (MemoryStream stream = new MemoryStream())
            using (FileStream file = File.Create(@"artifacts\Verdant.gif"))
            {
                encoder.Save(stream);
                byte[] gif = stream.ToArray();
                int start = 13;
                if ((gif[10] & 128) != 0) start += 3 * (2 << (gif[10] & 7));
                file.Write(gif, 0, start);
                byte[] loop = { 33, 255, 11, 78, 69, 84, 83, 67, 65, 80, 69, 50, 46, 48, 3, 1, 0, 0, 0 };
                file.Write(loop, 0, loop.Length);
                // The Windows GIF encoder can ignore frame timing metadata.
                // Keep its compressed image blocks and specify 50 ms per frame.
                byte[] delay = { 33, 249, 4, 4, 5, 0, 0, 0 };
                int pos = start;
                while (gif[pos] != 59)
                {
                    int block = pos;
                    bool image = gif[pos] == 44;
                    if (image)
                    {
                        int packed = gif[pos + 9];
                        pos += 10;
                        if ((packed & 128) != 0) pos += 3 * (2 << (packed & 7));
                        pos++; // LZW minimum code size
                    }
                    else if (gif[pos] == 33) pos += 2;
                    else throw new InvalidDataException("Unknown GIF block");
                    while (gif[pos] != 0) pos += gif[pos] + 1;
                    pos++;
                    if (image)
                    {
                        file.Write(delay, 0, delay.Length);
                        file.Write(gif, block, pos - block);
                    }
                }
                file.WriteByte(59);
            }
        }
    }
}
