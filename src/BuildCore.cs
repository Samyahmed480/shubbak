using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Shubbak build core: patches the launcher URL and swaps its icon.
// Shared by the builder app and the command-line tester.
internal static class BuildCore
{
    // Version typed in the builder (file + product version of the generated EXE).
    public static string AppVersion = "1.0.0";
    public static bool IsValidVersion(string v)
    {
        if (v == null) return false;
        v = v.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(v, @"^[0-9]{1,5}(\.[0-9]{1,5}){0,3}$")) return false;
        foreach (string p in v.Split('.')) if (int.Parse(p) > 65535) return false;
        return true;
    }

    public static void Generate(byte[] launcherBytes, string url, string phone, byte[] icoBytes, string outPath)
    {
        Generate(launcherBytes, url, phone, "", icoBytes, outPath, "logo", 3, null, null);
    }

    public static void Generate(byte[] launcherBytes, string url, string phone, string credit, byte[] icoBytes, string outPath,
        string splashMode, int splashSeconds, string introUrl, byte[] splashImage, string appTitle = null)
    {
        if (launcherBytes == null || launcherBytes.Length == 0) throw new IOException("ملف التشغيل الداخلي فاضي.");
        if (string.IsNullOrEmpty(url)) throw new IOException("مفيش رابط.");
        if (icoBytes == null || icoBytes.Length < 6) throw new IOException("ملف الأيقونة مش صحيح.");
        if (string.IsNullOrEmpty(outPath)) throw new IOException("مفيش مسار للحفظ.");

        string mode = string.IsNullOrEmpty(splashMode) ? "logo" : splashMode;
        if (mode != "logo" && mode != "imag" && mode != "site") mode = "logo";
        if (splashSeconds < 0) splashSeconds = 0;
        if (splashSeconds > 30) splashSeconds = 30;

        byte[] exe = (byte[])launcherBytes.Clone();
        IconRefresh.PrepareOutput(outPath);
        PatchBlob(exe, "__URL_BEGIN__", 512, url, "الرابط");
        PatchBlob(exe, "__PHONE_BEGIN__", 128, phone ?? "", "رقم التليفون");
        PatchBlob(exe, "__CREDIT_BEGIN__", 128, credit ?? "", "اسم الكريديت");
        PatchBlob(exe, "__MODE_BEGIN__", 8, mode, "نوع شاشة البداية");
        PatchBlob(exe, "__SECS_BEGIN__", 4, splashSeconds.ToString(), "مدة شاشة البداية");
        PatchBlob(exe, "__INTRO_BEGIN__", 512, introUrl ?? "", "لينك الموقع اللي يفتح الأول");

        // Real file metadata, so Properties > Details shows the program's own name
        // instead of the launcher's build name (SiteApp.exe / 0.0.0.0 / empty).
        string title = string.IsNullOrEmpty(appTitle) ? Path.GetFileNameWithoutExtension(outPath) : appTitle;
        string creditName = string.IsNullOrEmpty(credit) ? "Samy Ahmed" : credit;
        string copyright = "\u00a9 " + DateTime.Now.Year + " " + creditName + " / Code & Pixel";
        string version = IsValidVersion(AppVersion) ? AppVersion.Trim() : VersionRes.NextVersion();

        File.WriteAllBytes(outPath, exe);

        // The resource steps below use kernel32. On a non-Windows runtime (Mono used
        // for automated tests) those entry points do not exist; skip them there so the
        // rest of the build can still be exercised.
        try
        {
            if (splashImage != null && splashImage.Length > 0)
            {
                PutBlob(outPath, 40000, splashImage);
            }
            ReplaceIcon(outPath, icoBytes);
            VersionRes.Apply(outPath, title, title, "Code & Pixel", copyright, Path.GetFileName(outPath), version);
        }
        catch (EntryPointNotFoundException)
        {
            // not running on Windows: the patched exe is still valid, just without the
            // new icon / splash picture.
        }
    }

    // Writes a raw RCDATA resource (used for the start-screen picture).
    public static void PutBlob(string exePath, int resourceId, byte[] data)
    {
        IntPtr h = BeginUpdateResource(exePath, false);
        if (h == IntPtr.Zero) throw new IOException("مقدرتش أفتح البرنامج لأضافة صورة البداية.");
        try
        {
            // RT_RCDATA = 10
            if (!UpdateResource(h, (IntPtr)10, (IntPtr)resourceId, 0, data, (uint)data.Length))
                throw new IOException("فشل تحديث صورة شاشة البداية.");
            if (!EndUpdateResource(h, false))
                throw new IOException("فشل حفظ صورة شاشة البداية.");
        }
        catch
        {
            EndUpdateResource(h, true);
            throw;
        }
    }

    // Writes a UTF-16 value into a reserved blob right after its marker, zero-filled.
    private static void PatchBlob(byte[] exe, string marker, int reservedChars, string value, string label)
    {
        byte[] markerBytes = Encoding.Unicode.GetBytes(marker);
        // The marker text also appears once on its own (it is the constant the launcher
        // compares against). Only the copy followed by the reserved spaces is the blob.
        int pos = FindBlob(exe, markerBytes, reservedChars);
        if (pos < 0) throw new IOException("مكان " + label + " جوا البرنامج مش موجود.");
        byte[] valueBytes = Encoding.Unicode.GetBytes(value);
        int start = pos + markerBytes.Length;
        if (valueBytes.Length + 2 > reservedChars * 2) throw new IOException(label + " طويل أوي.");
        if (start + reservedChars * 2 > exe.Length) throw new IOException("مكان " + label + " جوا البرنامج مش مظبوط.");
        Array.Clear(exe, start, reservedChars * 2);
        Buffer.BlockCopy(valueBytes, 0, exe, start, valueBytes.Length);
    }

    public static void PatchUrl(byte[] exe, string url)
    {
        PatchBlob(exe, "__URL_BEGIN__", 512, url, "الرابط");
    }

    // Finds the marker that is followed by the reserved space padding (the real blob).
    private static int FindBlob(byte[] exe, byte[] markerBytes, int reservedChars)
    {
        int pos = 0;
        while (pos >= 0 && pos + markerBytes.Length < exe.Length)
        {
            pos = FindBytesFrom(exe, markerBytes, pos);
            if (pos < 0) return -1;
            int start = pos + markerBytes.Length;
            if (start + reservedChars * 2 <= exe.Length)
            {
                int need = Math.Min(8, Math.Max(1, reservedChars));
                int spaces = 0;
                for (int i = start; i + 1 < exe.Length && spaces < need; i += 2)
                {
                    if (exe[i] == 0x20 && exe[i + 1] == 0x00) spaces++;
                    else break;
                }
                if (spaces >= need) return pos;
            }
            pos += 2;
        }
        return -1;
    }

    private static int FindBytesFrom(byte[] hay, byte[] needle, int from)
    {
        for (int i = Math.Max(0, from); i + needle.Length <= hay.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (hay[i + j] != needle[j]) { ok = false; break; }
            }
            if (ok) return i;
        }
        return -1;
    }

    public static int FindBytes(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (hay[i + j] != needle[j]) { ok = false; break; }
            }
            if (ok) return i;
        }
        return -1;
    }

    // Icon sizes every Windows app should carry, small to large.
    private static readonly int[] IconSizes = { 16, 24, 32, 48, 64, 128, 256 };

    // Accepts any image size and aspect ratio and produces a proper multi-size icon.
    // The picture is fitted inside a square (never stretched), each size is rendered
    // from the original with high-quality resampling.
    public static byte[] LoadIcoBytes(string path)
    {
        if (Path.GetExtension(path).Equals(".ico", StringComparison.OrdinalIgnoreCase))
        {
            return File.ReadAllBytes(path);
        }
        using (Bitmap src = ImageLoader.FromFile(path))
        {
            return IcoFromImage(src);
        }
    }

    // Builds the multi-size icon from any prepared image (e.g. the edited logo).
    public static byte[] IcoFromImage(Image src)
    {
        if (src == null) throw new IOException("مفيش صورة لبناء الأيقونة.");
        if (src.Width <= 0 || src.Height <= 0) throw new IOException("أبعاد الصورة مش صحيحة.");

        byte[][] images = new byte[IconSizes.Length][];
        for (int i = 0; i < IconSizes.Length; i++)
        {
            images[i] = RenderSquarePng(src, IconSizes[i]);
        }

        using (MemoryStream ico = new MemoryStream())
        using (BinaryWriter w = new BinaryWriter(ico))
        {
            w.Write((short)0);                 // reserved
            w.Write((short)1);                 // type: icon
            w.Write((short)images.Length);     // image count
            int offset = 6 + images.Length * 16;
            for (int i = 0; i < images.Length; i++)
            {
                int size = IconSizes[i];
                w.Write((byte)(size >= 256 ? 0 : size));  // width (0 = 256)
                w.Write((byte)(size >= 256 ? 0 : size));  // height (0 = 256)
                w.Write((byte)0);                         // colors
                w.Write((byte)0);                         // reserved
                w.Write((short)1);                        // planes
                w.Write((short)32);                       // bits per pixel
                w.Write(images[i].Length);
                w.Write(offset);
                offset += images[i].Length;
            }
            for (int i = 0; i < images.Length; i++)
            {
                w.Write(images[i]);
            }
            return ico.ToArray();
        }
    }

    private static byte[] RenderSquarePng(Image src, int size)
    {
        if (size < 8) size = 8;
        using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        {
            try
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.Clear(Color.Transparent);
                    double scale = Math.Min((double)size / src.Width, (double)size / src.Height);
                    if (!double.IsNaN(scale) && !double.IsInfinity(scale) && scale > 0)
                    {
                        int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                        int h = Math.Max(1, (int)Math.Round(src.Height * scale));
                        w = Math.Min(w, size);
                        h = Math.Min(h, size);
                        g.DrawImage(src, (size - w) / 2, (size - h) / 2, w, h);
                    }
                }
            }
            catch
            {
                // keep a transparent square rather than failing the whole build
            }
            using (MemoryStream png = new MemoryStream())
            {
                bmp.Save(png, ImageFormat.Png);
                return png.ToArray();
            }
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr BeginUpdateResource(string pFileName, bool bDeleteExistingResources);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateResource(IntPtr hUpdate, IntPtr lpType, IntPtr lpName, ushort wLanguage, byte[] lpData, uint cbData);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool EndUpdateResource(IntPtr hUpdate, bool fDiscard);

    public static void ReplaceIcon(string exePath, byte[] icoBytes)
    {
        if (icoBytes.Length < 6) throw new IOException("ملف الأيقونة مش صحيح.");
        short count = BitConverter.ToInt16(icoBytes, 4);
        if (count <= 0) throw new IOException("ملف الأيقونة فاضي.");

        IntPtr h = BeginUpdateResource(exePath, false);
        if (h == IntPtr.Zero) throw new IOException("مقدرتش أفتح البرنامج لتغيير الأيقونة.");
        try
        {
            byte[] group;
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(icoBytes, 0, 6); // reserved, type, count
                for (int i = 0; i < count; i++)
                {
                    int entryOff = 6 + i * 16;
                    if (entryOff + 12 > icoBytes.Length) break;
                    w.Write(icoBytes, entryOff, 12);
                    w.Write((short)(i + 1)); // nID
                }
                group = ms.ToArray();
            }
            // RT_GROUP_ICON = 14, IDI_APPLICATION = 32512, neutral language = 0
            if (!UpdateResource(h, (IntPtr)14, (IntPtr)32512, 0, group, (uint)group.Length))
                throw new IOException("فشل تحديث مجموعة الأيقونة.");
            for (int i = 0; i < count; i++)
            {
                int entryOff = 6 + i * 16;
                if (entryOff + 16 > icoBytes.Length) break;
                int size = BitConverter.ToInt32(icoBytes, entryOff + 8);
                int offset = BitConverter.ToInt32(icoBytes, entryOff + 12);
                if (size <= 0 || offset <= 0 || offset + size > icoBytes.Length) continue;
                byte[] img = new byte[size];
                Buffer.BlockCopy(icoBytes, offset, img, 0, size);
                // RT_ICON = 3
                if (!UpdateResource(h, (IntPtr)3, (IntPtr)(i + 1), 0, img, (uint)img.Length))
                    throw new IOException("فشل تحديث الأيقونة.");
            }
            if (!EndUpdateResource(h, false))
                throw new IOException("فشل حفظ الأيقونة الجديدة.");
        }
        catch
        {
            EndUpdateResource(h, true);
            throw;
        }
    }
}


// Rebuilding an EXE under the same name must not bring back the old logo.
// Windows keeps icons/thumbnails in a cache keyed by path, so we (1) delete the
// old file first so the new one is a fresh file, (2) stamp it with the current
// time and (3) tell Explorer the file changed. ClearCache wipes the cache itself.
internal static class IconRefresh
{
    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int eventId, uint flags, string item1, IntPtr item2);

    private const int SHCNE_UPDATEITEM = 0x00002000;
    private const int SHCNE_ASSOCCHANGED = 0x08000000;
    private const uint SHCNF_PATHW = 0x0005;
    private const uint SHCNF_IDLIST = 0x0000;
    private const uint SHCNF_FLUSH = 0x1000;

    // Removes the previous file (if any) so the result is a brand new file, not an overwrite.
    public static void PrepareOutput(string outPath)
    {
        if (!File.Exists(outPath)) return;
        try { File.SetAttributes(outPath, FileAttributes.Normal); } catch { }
        Exception last = null;
        for (int i = 0; i < 5; i++)
        {
            try { File.Delete(outPath); return; }
            catch (Exception ex) { last = ex; System.Threading.Thread.Sleep(300); }
        }
        throw new IOException("مقدرتش أمسح النسخة القديمة - غالبًا شغالة دلوقتي. اقفلها وجرّب تاني. (" + (last != null ? last.Message : "") + ")");
    }

    // Call after the exe is completely written.
    public static void AfterBuild(string outPath)
    {
        try
        {
            DateTime now = DateTime.Now;
            File.SetCreationTime(outPath, now);
            File.SetLastWriteTime(outPath, now);
        }
        catch { }
        try
        {
            SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW | SHCNF_FLUSH, outPath, IntPtr.Zero);
            SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST | SHCNF_FLUSH, IntPtr.Zero, IntPtr.Zero);
        }
        catch { }
    }

    // Deletes Explorer's icon and thumbnail caches and restarts Explorer so they rebuild.
    // Returns a short Arabic status line.
    public static string ClearCache()
    {
        string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(lad, "Microsoft", "Windows", "Explorer");
        if (!Directory.Exists(dir) || Environment.OSVersion.Platform != PlatformID.Win32NT)
            return "مفيش كاش أيقونات هنا أمسحه.";
        // Explorer holds the cache files open, so stop it, delete, start it again.
        try { foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("explorer")) { try { p.Kill(); } catch { } } } catch { }
        System.Threading.Thread.Sleep(900);
        int deleted = 0;
        try
        {
            foreach (string f in Directory.GetFiles(dir))
            {
                string n = Path.GetFileName(f).ToLowerInvariant();
                if ((n.StartsWith("iconcache") || n.StartsWith("thumbcache")) && n.EndsWith(".db"))
                {
                    try { File.Delete(f); deleted++; } catch { }
                }
            }
        }
        catch { }
        try { System.Diagnostics.Process.Start("explorer.exe"); } catch { }
        try { SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST | SHCNF_FLUSH, IntPtr.Zero, IntPtr.Zero); } catch { }
        return "اتمسح كاش الأيقونات (" + deleted + " ملف) وExplorer اتعمله ريستارت.";
    }
}
