using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

// Writes a real VERSIONINFO resource into the finished EXE, so Properties > Details
// shows the program's own name and a version that changes on every build, instead
// of the launcher's build name (SiteApp.exe / 0.0.0.0 / empty fields).
//
// The resource is replaced wholesale through BeginUpdateResource, which is the same
// call the icon and splash-picture steps already use, so nothing else in the file
// has to be re-laid-out.
internal static class VersionRes
{
    private const int RT_VERSION = 16;
    // csc already emits its default VERSIONINFO with language 0, so ours has to use
    // the same language to replace it instead of sitting next to it.
    private const int LANG_EN_US = 0;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr BeginUpdateResource(string pFileName, bool bDeleteExistingResources);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateResource(IntPtr hUpdate, IntPtr lpType, IntPtr lpName, ushort wLanguage, byte[] lpData, uint cbData);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool EndUpdateResource(IntPtr hUpdate, bool fDiscard);

    // Version string that changes on every build, so two builds never look identical.
    public static string NextVersion()
    {
        try
        {
            DateTime now = DateTime.Now;
            int build = (int)(now.Date - new DateTime(2026, 1, 1)).TotalDays;
            int rev = (now.Hour * 3600 + now.Minute * 60 + now.Second) / 2;
            return "1.0." + build + "." + rev;
        }
        catch { return "1.0.0.1"; }
    }

    public static string LastReport = "";

    public static void Apply(string exePath, string desc, string product, string company, string copyright,
        string originalName, string version)
    {
        // Antivirus often holds a freshly written EXE for a moment, which makes
        // BeginUpdateResource fail (sharing violation). Retry, then read the result back.
        // Preferred path: the stubs are compiled with a VERSIONINFO whose text fields are
        // fixed-width slots. Overwriting those bytes in the file needs no Windows resource
        // API, so it behaves the same on every Windows version and cannot be undone by a
        // later resource rewrite or sharing violation.
        string pr = PatchInPlace(exePath, desc, product, company, copyright, originalName, version);
        if (pr.StartsWith("patched"))
        {
            string bk = "";
            try
            {
                System.Diagnostics.FileVersionInfo fv = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath);
                bk = " | read back: FileVersion=" + fv.FileVersion + " ProductName=" + fv.ProductName + " Orig=" + fv.OriginalFilename;
            }
            catch { }
            LastReport = pr + bk;
            return;
        }
        string history = "slot patch failed (" + pr + "); ";
        for (int attempt = 1; attempt <= 12; attempt++)
        {
            ApplyOnce(exePath, desc, product, company, copyright, originalName, version);
            history += "try " + attempt + ": " + LastReport;
            if (LastReport.StartsWith("update=True") || LastReport.StartsWith("no win32")) break;
            System.Threading.Thread.Sleep(500);
        }
        string back = "";
        try
        {
            System.Diagnostics.FileVersionInfo fv = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath);
            back = " | read back: FileVersion=" + fv.FileVersion + " ProductVersion=" + fv.ProductVersion + " ProductName=" + fv.ProductName;
            if (LastReport.StartsWith("update=True") && !string.IsNullOrEmpty(fv.FileVersion) && fv.FileVersion != version)
                back += " (MISMATCH, expected " + version + ")";
        }
        catch { }
        LastReport = history + back;
    }

    private static void PutStr(byte[] f, int valOff, int slotChars, string v, int hdrOff)
    {
        if (v == null) v = "";
        if (v.Length > slotChars) v = v.Substring(0, slotChars);
        byte[] enc = Encoding.Unicode.GetBytes(v);
        for (int i = 0; i < slotChars * 2 + 2; i++) f[valOff + i] = 0;
        Buffer.BlockCopy(enc, 0, f, valOff, enc.Length);
        int vl = v.Length + 1;
        f[hdrOff + 2] = (byte)(vl & 0xFF); f[hdrOff + 3] = (byte)(vl >> 8);
    }

    // Finds VS_VERSION_INFO in the file and fills the string slots + the binary version.
    public static string PatchInPlace(string exePath, string desc, string product, string company, string copyright,
        string originalName, string version)
    {
        try
        {
            byte[] f = System.IO.File.ReadAllBytes(exePath);
            byte[] key = Encoding.Unicode.GetBytes("VS_VERSION_INFO\0");
            int at = -1;
            for (int i = 6; i + key.Length < f.Length && at < 0; i++)
            {
                if (f[i] != key[0]) continue;
                bool m = true;
                for (int j = 1; j < key.Length; j++) if (f[i + j] != key[j]) { m = false; break; }
                if (m) at = i;
            }
            if (at < 0) return "no version block";
            int root = at - 6;
            int rootLen = f[root] | (f[root + 1] << 8);
            int fixedOff = (at + key.Length + 3) & ~3;
            if (BitConverter.ToUInt32(f, fixedOff) != 0xFEEF04BDu) return "no fixed info";
            int[] v = ParseVersion(version);
            uint ms = (uint)((v[0] << 16) | v[1]), ls = (uint)((v[2] << 16) | v[3]);
            Buffer.BlockCopy(BitConverter.GetBytes(ms), 0, f, fixedOff + 8, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(ls), 0, f, fixedOff + 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(ms), 0, f, fixedOff + 16, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(ls), 0, f, fixedOff + 20, 4);
            Dictionary<string, string> vals = new Dictionary<string, string>();
            vals["CompanyName"] = company; vals["FileDescription"] = desc; vals["FileVersion"] = version;
            vals["InternalName"] = product; vals["LegalCopyright"] = copyright; vals["OriginalFilename"] = originalName;
            vals["ProductName"] = product; vals["ProductVersion"] = version;
            int count = 0;
            WalkStrings(f, (fixedOff + 52 + 3) & ~3, root + rootLen, vals, ref count);
            if (count < 8) return "only " + count + " slots";
            System.IO.File.WriteAllBytes(exePath, f);
            return "patched " + count + " fields, version " + version;
        }
        catch (Exception ex) { return "exception: " + ex.Message; }
    }

    private static void WalkStrings(byte[] f, int off, int end, Dictionary<string, string> vals, ref int count)
    {
        while (off + 6 <= end && off + 6 <= f.Length)
        {
            int len = f[off] | (f[off + 1] << 8);
            int type = f[off + 4] | (f[off + 5] << 8);
            if (len < 6 || off + len > end + 3) break;
            int p = off + 6; StringBuilder k = new StringBuilder();
            while (p + 1 < off + len) { int c = f[p] | (f[p + 1] << 8); p += 2; if (c == 0) break; k.Append((char)c); }
            p = (p + 3) & ~3;
            string name = k.ToString();
            if (type == 1 && vals.ContainsKey(name))
            {
                int slotChars = (off + len - p) / 2 - 1;
                if (slotChars > 0) { PutStr(f, p, slotChars, vals[name], off); count++; }
            }
            else if (type == 1 && (name == "StringFileInfo" || name.Length == 8))
            {
                WalkStrings(f, p, off + len, vals, ref count);
            }
            off = (off + len + 3) & ~3;
        }
    }

    private static void ApplyOnce(string exePath, string desc, string product, string company, string copyright,
        string originalName, string version)
    {
        try
        {
            if (string.IsNullOrEmpty(exePath) || !System.IO.File.Exists(exePath)) { LastReport = "missing file"; return; }
            byte[] blob = Build(desc, product, company, copyright, originalName, version);
            IntPtr h = BeginUpdateResource(exePath, false);
            if (h == IntPtr.Zero) { LastReport = "begin failed err=" + Marshal.GetLastWin32Error(); return; }
            bool ok = false;
            try
            {
                UpdateResource(h, (IntPtr)RT_VERSION, (IntPtr)1, 0, null, 0);
                UpdateResource(h, (IntPtr)RT_VERSION, (IntPtr)1, 1033, null, 0);
                UpdateResource(h, (IntPtr)RT_VERSION, (IntPtr)1, LANG_EN_US, null, 0);
                ok = UpdateResource(h, (IntPtr)RT_VERSION, (IntPtr)1, LANG_EN_US, blob, (uint)blob.Length);
                LastReport = "update=" + ok + " err=" + Marshal.GetLastWin32Error() + " size=" + blob.Length;
            }
            finally
            {
                bool ended = EndUpdateResource(h, !ok);
                if (ok && !ended) { ok = false; LastReport = "end failed err=" + Marshal.GetLastWin32Error(); }
            }
        }
        catch (EntryPointNotFoundException)
        {
            LastReport = "no win32 resource api";
        }
        catch (Exception ex) { LastReport = "exception: " + ex.Message; }
    }

    private static byte[] Build(string desc, string product, string company, string copyright, string originalName, string version)
    {
        int[] v = ParseVersion(version);
        uint ms = (uint)((v[0] << 16) | v[1]);
        uint ls = (uint)((v[2] << 16) | v[3]);

        List<byte> fixedInfo = new List<byte>();
        AddDword(fixedInfo, 0xFEEF04BDu);      // dwSignature
        AddDword(fixedInfo, 0x00010000u);      // dwStrucVersion
        AddDword(fixedInfo, ms);               // dwFileVersionMS
        AddDword(fixedInfo, ls);               // dwFileVersionLS
        AddDword(fixedInfo, ms);               // dwProductVersionMS
        AddDword(fixedInfo, ls);               // dwProductVersionLS
        AddDword(fixedInfo, 0x3Fu);            // dwFileFlagsMask
        AddDword(fixedInfo, 0u);               // dwFileFlags
        AddDword(fixedInfo, 0x40004u);         // dwFileOS = VOS_NT_WINDOWS32
        AddDword(fixedInfo, 1u);               // dwFileType = VFT_APP
        AddDword(fixedInfo, 0u);               // dwFileSubtype
        AddDword(fixedInfo, 0u);               // dwFileDateMS
        AddDword(fixedInfo, 0u);               // dwFileDateLS

        List<byte> strings = new List<byte>();
        Append(strings, StringEntry("CompanyName", company));
        Append(strings, StringEntry("FileDescription", desc));
        Append(strings, StringEntry("FileVersion", version));
        Append(strings, StringEntry("InternalName", product));
        Append(strings, StringEntry("LegalCopyright", copyright));
        Append(strings, StringEntry("OriginalFilename", originalName));
        Append(strings, StringEntry("ProductName", product));
        Append(strings, StringEntry("ProductVersion", version));

        byte[] table = Block(0, 1, "040904B0", strings.ToArray());
        byte[] sfi = Block(0, 1, "StringFileInfo", table);

        List<byte> body = new List<byte>();
        Append(body, fixedInfo.ToArray());
        Append(body, sfi);
        return Block(fixedInfo.Count, 0, "VS_VERSION_INFO", body.ToArray());
    }

    // A version block: wLength, wValueLength, wType, key, padding, children, padding.
    private static byte[] Block(int valueLength, int type, string key, byte[] children)
    {
        List<byte> b = new List<byte>();
        AddWord(b, 0);                                  // wLength, patched below
        AddWord(b, valueLength);
        AddWord(b, type);
        Append(b, Encoding.Unicode.GetBytes(key + "\0"));
        Pad4(b);
        if (children != null) Append(b, children);
        Pad4(b);
        int len = b.Count;
        b[0] = (byte)(len & 0xFF);
        b[1] = (byte)((len >> 8) & 0xFF);
        return b.ToArray();
    }

    private static byte[] StringEntry(string key, string value)
    {
        string text = value ?? "";
        byte[] data = Encoding.Unicode.GetBytes(text + "\0");
        return Block(text.Length + 1, 1, key, data);
    }

    private static int[] ParseVersion(string v)
    {
        int[] r = { 1, 0, 0, 0 };
        try
        {
            string[] parts = (v ?? "").Split('.');
            for (int i = 0; i < 4 && i < parts.Length; i++)
            {
                int n;
                if (int.TryParse(parts[i], out n) && n >= 0) r[i] = n;
            }
        }
        catch { }
        return r;
    }

    private static void Append(List<byte> b, byte[] data) { if (data != null) b.AddRange(data); }

    private static void Pad4(List<byte> b) { while (b.Count % 4 != 0) b.Add(0); }

    private static void AddWord(List<byte> b, int v)
    {
        b.Add((byte)(v & 0xFF));
        b.Add((byte)((v >> 8) & 0xFF));
    }

    private static void AddDword(List<byte> b, uint v)
    {
        b.Add((byte)(v & 0xFF));
        b.Add((byte)((v >> 8) & 0xFF));
        b.Add((byte)((v >> 16) & 0xFF));
        b.Add((byte)((v >> 24) & 0xFF));
    }
}
