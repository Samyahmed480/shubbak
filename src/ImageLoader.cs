using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;

// Loads a logo from a file, raw bytes or a URL, and always hands back a
// fresh 32bpp ARGB bitmap that owns its own pixels: no file locks, no exotic
// pixel formats, no CMYK/ICC surprises reaching GDI+ later.
internal static class ImageLoader
{
    public const int MaxDimension = 2048;   // anything bigger is downscaled before use
    public const long MaxDownloadBytes = 10L * 1024 * 1024;

    public static bool IsIco(string path)
    {
        return path != null && Path.GetExtension(path).Equals(".ico", StringComparison.OrdinalIgnoreCase);
    }

    // Loads from disk. ICO files are decoded to their best frame.
    public static Bitmap FromFile(string path)
    {
        if (string.IsNullOrEmpty(path)) throw new IOException("مفيش مسار صورة.");
        if (!File.Exists(path)) throw new FileNotFoundException("الملف مش موجود.", path);

        if (IsIco(path))
        {
            using (Icon icon = new Icon(path, new Size(256, 256)))
            {
                using (Bitmap frame = icon.ToBitmap())
                {
                    return Normalize(frame, MaxDimension);
                }
            }
        }

        // Copy through a byte array so the file handle is released straight away
        // and the decoder cannot keep a lock on it.
        byte[] bytes = File.ReadAllBytes(path);
        return FromBytes(bytes);
    }

    public static Bitmap FromBytes(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) throw new IOException("الملف فاضي.");
        using (MemoryStream ms = new MemoryStream(bytes, false))
        using (Image img = Image.FromStream(ms, true, true))
        {
            return Normalize(img, MaxDimension);
        }
    }

    // Downloads an image URL into a normalized bitmap. Nothing is kept on disk.
    public static Bitmap FromUrl(string url, out string finalUrl)
    {
        string text = (url ?? "").Trim();
        if (text.Length == 0) throw new IOException("اكتب لينك الصورة الأول.");
        if (!text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            text = "https://" + text;
        }

        Uri uri;
        if (!Uri.TryCreate(text, UriKind.Absolute, out uri)) throw new IOException("اللينك مش صحيح.");
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) throw new IOException("اللينك مش صحيح.");

        try { ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | SecurityProtocolType.Tls12; } catch { }

        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(uri);
        req.Method = "GET";
        req.Timeout = 20000;
        req.ReadWriteTimeout = 20000;
        req.AllowAutoRedirect = true;
        req.MaximumAutomaticRedirections = 5;
        req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Shubbak/4.0";

        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        {
            long length = resp.ContentLength;
            if (length > MaxDownloadBytes) throw new IOException("الصورة كبيرة أوي (أكبر من 10 ميجا).");
            finalUrl = resp.ResponseUri != null ? resp.ResponseUri.ToString() : text;

            using (Stream s = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buf = new byte[16384];
                int read;
                while ((read = s.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, read);
                    if (ms.Length > MaxDownloadBytes) throw new IOException("الصورة كبيرة أوي (أكبر من 10 ميجا).");
                }
                return FromBytes(ms.ToArray());
            }
        }
    }

    // Copies any image into a brand new 32bpp ARGB bitmap (optionally downscaled).
    // This is the only image the rest of the app ever touches.
    public static Bitmap Normalize(Image img, int maxDimension)
    {
        if (img == null) throw new ArgumentException("مفيش صورة.");
        int w = img.Width;
        int h = img.Height;
        if (w <= 0 || h <= 0) throw new ArgumentException("أبعاد الصورة مش صحيحة.");

        double scale = 1.0;
        if (maxDimension > 0 && (w > maxDimension || h > maxDimension))
        {
            scale = Math.Min((double)maxDimension / w, (double)maxDimension / h);
        }
        int nw = Math.Max(1, (int)Math.Round(w * scale));
        int nh = Math.Max(1, (int)Math.Round(h * scale));

        Bitmap bmp = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);
        try
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(img, new Rectangle(0, 0, nw, nh), 0, 0, w, h, GraphicsUnit.Pixel, ia);
                }
            }
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
        return bmp;
    }

    // The built-in logo used when the user picks no image at all.
    public static Bitmap DefaultLogo(int size)
    {
        if (size < 64) size = 64;
        if (size > 2048) size = 2048;
        Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float pad = size * 0.04f;
            float box = size - pad * 2;
            using (GraphicsPath path = RoundedRect(new RectangleF(pad, pad, box, box), size * 0.22f))
            using (LinearGradientBrush brush = new LinearGradientBrush(
                new RectangleF(pad, pad, box, box), Color.FromArgb(37, 99, 235), Color.FromArgb(29, 78, 216), 45f))
            {
                g.FillPath(brush, path);
            }

            // white window with four panes
            float wx = size * 0.26f;
            float wy = size * 0.24f;
            float ww = size * 0.48f;
            float wh = size * 0.52f;
            float bar = size * 0.055f;
            using (SolidBrush white = new SolidBrush(Color.White))
            using (SolidBrush glass = new SolidBrush(Color.FromArgb(191, 219, 254)))
            {
                g.FillRectangle(white, wx, wy, ww, wh);
                float innerX = wx + bar;
                float innerY = wy + bar * 1.6f;
                float innerW = ww - bar * 2;
                float innerH = wh - bar * 2.6f;
                float gap = size * 0.02f;
                float halfW = (innerW - gap) / 2f;
                float halfH = (innerH - gap) / 2f;
                g.FillRectangle(glass, innerX, innerY, halfW, halfH);
                g.FillRectangle(glass, innerX + halfW + gap, innerY, halfW, halfH);
                g.FillRectangle(glass, innerX, innerY + halfH + gap, halfW, halfH);
                g.FillRectangle(glass, innerX + halfW + gap, innerY + halfH + gap, halfW, halfH);
            }
        }
        return bmp;
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
