using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;

// Turns any picture into a multi-size Windows .ico, and back. SkiaSharp does the
// resampling here instead of System.Drawing, which does not exist on Linux.
internal static class IcoTools
{
    public static readonly int[] Sizes = { 16, 24, 32, 48, 64, 128, 256 };

    public static byte[] FromFile(string path)
    {
        if (Path.GetExtension(path).Equals(".ico", StringComparison.OrdinalIgnoreCase)) return File.ReadAllBytes(path);
        using (SKBitmap src = SKBitmap.Decode(path))
        {
            if (src == null) throw new IOException("مقدرتش أقرا الصورة: " + Path.GetFileName(path));
            return FromBitmap(src);
        }
    }

    public static byte[] FromBytes(byte[] data, string name)
    {
        if (data != null && data.Length > 6 && data[0] == 0 && data[1] == 0 && data[2] == 1 && data[3] == 0) return data;
        using (SKBitmap src = SKBitmap.Decode(data))
        {
            if (src == null) throw new IOException("مقدرتش أقرا الصورة: " + name);
            return FromBitmap(src);
        }
    }

    public static byte[] FromBitmap(SKBitmap src)
    {
        List<byte[]> images = new List<byte[]>();
        foreach (int size in Sizes) images.Add(RenderPng(src, size));
        using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter w = new BinaryWriter(ms))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)images.Count);
            int offset = 6 + images.Count * 16;
            for (int i = 0; i < images.Count; i++)
            {
                int s = Sizes[i];
                w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length);
                w.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] img in images) w.Write(img);
            return ms.ToArray();
        }
    }

    private static byte[] RenderPng(SKBitmap src, int size)
    {
        using (SKBitmap dst = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul))
        using (SKCanvas c = new SKCanvas(dst))
        {
            c.Clear(SKColors.Transparent);
            float scale = Math.Min((float)size / src.Width, (float)size / src.Height);
            float w = src.Width * scale, h = src.Height * scale;
            SKRect r = new SKRect((size - w) / 2f, (size - h) / 2f, (size + w) / 2f, (size + h) / 2f);
            using (SKPaint p = new SKPaint { IsAntialias = true })
            {
                p.FilterQuality = SKFilterQuality.High;
                c.DrawBitmap(src, r, p);
            }
            c.Flush();
            using (SKImage img = SKImage.FromBitmap(dst))
            using (SKData d = img.Encode(SKEncodedImageFormat.Png, 100))
                return d.ToArray();
        }
    }

    // Reads the first frame of an .ico for the on-screen preview.
    public static SKBitmap PreviewOf(byte[] ico) { return PreviewOf(ico, 256); }

    // Picks the frame that needs the least resampling for the size it is drawn at,
    // so a 40px sidebar logo comes from the 48px frame instead of a 256px downscale
    // (and a 16px title-bar icon comes from the 16px frame).
    public static SKBitmap PreviewOf(byte[] ico, int target)
    {
        try
        {
            if (ico == null || ico.Length < 22) return null;
            int count = BitConverter.ToInt16(ico, 4);
            int best = -1, bestSize = 0;
            for (int i = 0; i < count; i++)
            {
                int off = 6 + i * 16;
                if (off + 16 > ico.Length) break;
                int s = ico[off] == 0 ? 256 : ico[off];
                if (s >= target && (bestSize == 0 || s < bestSize)) { bestSize = s; best = i; }
            }
            if (best < 0)
            {
                for (int i = 0; i < count; i++)
                {
                    int off = 6 + i * 16;
                    if (off + 16 > ico.Length) break;
                    int s = ico[off] == 0 ? 256 : ico[off];
                    if (s > bestSize) { bestSize = s; best = i; }
                }
            }
            if (best < 0) return null;
            int e = 6 + best * 16;
            int size = BitConverter.ToInt32(ico, e + 8);
            int dataOff = BitConverter.ToInt32(ico, e + 12);
            if (dataOff + size > ico.Length) return null;
            byte[] data = new byte[size];
            Buffer.BlockCopy(ico, dataOff, data, 0, size);
            return SKBitmap.Decode(data);
        }
        catch { return null; }
    }
}
