using System;
using System.IO;
using System.Text;

// Shubbak build core: patches the launcher blobs, then stamps icon + version info
// into the finished EXE. Portable: no Win32 calls, the resource section is written
// directly (see PeRes).
internal static class BuildCore
{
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

        string title = string.IsNullOrEmpty(appTitle) ? Path.GetFileNameWithoutExtension(outPath) : appTitle;
        string creditName = string.IsNullOrEmpty(credit) ? "Samy Ahmed" : credit;
        string copyright = "\u00a9 " + DateTime.Now.Year + " " + creditName + " / Code & Pixel";
        string version = IsValidVersion(AppVersion) ? AppVersion.Trim() : VersionRes.NextVersion();
        if (version.Split('.').Length == 3) version += ".0";

        File.WriteAllBytes(outPath, exe);
        PeRes.Apply(outPath, icoBytes, splashImage, new VersionInfo
        {
            Description = title,
            Product = title,
            Company = "Code & Pixel",
            Copyright = copyright,
            OriginalName = Path.GetFileName(outPath),
            Version = version
        });
        VersionRes.LastReport = "icon + version " + version;
    }

    public static void ReplaceIcon(string exePath, byte[] icoBytes)
    {
        if (icoBytes == null || icoBytes.Length < 6) throw new IOException("ملف الأيقونة مش صحيح.");
        PeRes.ApplyIcon(exePath, icoBytes);
    }

    public static byte[] LoadIcoBytes(string path) { return IcoTools.FromFile(path); }

    private static void PatchBlob(byte[] exe, string marker, int reservedChars, string value, string label)
    {
        byte[] markerBytes = Encoding.Unicode.GetBytes(marker);
        int pos = FindBlob(exe, markerBytes, reservedChars);
        if (pos < 0) throw new IOException("مكان " + label + " جوا البرنامج مش موجود.");
        byte[] valueBytes = Encoding.Unicode.GetBytes(value);
        int start = pos + markerBytes.Length;
        if (valueBytes.Length + 2 > reservedChars * 2) throw new IOException(label + " طويل أوي.");
        if (start + reservedChars * 2 > exe.Length) throw new IOException("مكان " + label + " جوا البرنامج مش مظبوط.");
        Array.Clear(exe, start, reservedChars * 2);
        Buffer.BlockCopy(valueBytes, 0, exe, start, valueBytes.Length);
    }

    public static void PatchUrl(byte[] exe, string url) { PatchBlob(exe, "__URL_BEGIN__", 512, url, "الرابط"); }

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
            for (int j = 0; j < needle.Length; j++) if (hay[i + j] != needle[j]) { ok = false; break; }
            if (ok) return i;
        }
        return -1;
    }

    public static int FindBytes(byte[] hay, byte[] needle) { return FindBytesFrom(hay, needle, 0); }
}

internal static class IconRefresh
{
    public static void PrepareOutput(string outPath)
    {
        if (!File.Exists(outPath)) return;
        for (int i = 0; i < 5; i++)
        {
            try { File.Delete(outPath); return; }
            catch { System.Threading.Thread.Sleep(200); }
        }
        throw new IOException("مقدرتش أمسح النسخة القديمة - غالبًا مفتوحة دلوقتي. اقفلها وجرّب تاني.");
    }

    // Windows asks Explorer to refresh a file's icon here; on Linux there is nothing to do.
    public static void AfterBuild(string outPath) { }
}
