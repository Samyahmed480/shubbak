using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Writes Win32 resources (icon, version info, splash picture) straight into a PE file.
// This is the Linux replacement for BeginUpdateResource/UpdateResource: the same result,
// done by editing the file's .rsrc section ourselves.
internal sealed class ResEntry
{
    public int Type;
    public int Name;
    public int Lang;
    public byte[] Data;
}

internal sealed class VersionInfo
{
    public string Description = "";
    public string Product = "";
    public string Company = "Code & Pixel";
    public string Copyright = "";
    public string OriginalName = "";
    public string Version = "1.0.0.0";
}

internal static class PeRes
{
    private const int RT_ICON = 3;
    private const int RT_GROUP_ICON = 14;
    private const int RT_VERSION = 16;
    private const int RT_RCDATA = 10;
    private const int IDI_APPLICATION = 32512;
    private const int SPLASH_ID = 40000;

    // ---------- public entry points ----------

    public static void Apply(string exePath, byte[] icoBytes, byte[] splash, VersionInfo vi)
    {
        List<ResEntry> list = Read(exePath);
        if (icoBytes != null && icoBytes.Length >= 6) ApplyIconEntries(list, icoBytes);
        if (splash != null && splash.Length > 0)
        {
            list.RemoveAll(e => e.Type == RT_RCDATA && e.Name == SPLASH_ID);
            list.Add(new ResEntry { Type = RT_RCDATA, Name = SPLASH_ID, Lang = 0, Data = splash });
        }
        if (vi != null)
        {
            list.RemoveAll(e => e.Type == RT_VERSION && e.Name == 1);
            list.Add(new ResEntry { Type = RT_VERSION, Name = 1, Lang = 0, Data = BuildVersionBlob(vi) });
        }
        Write(exePath, list);
    }

    public static void ApplyIcon(string exePath, byte[] icoBytes)
    {
        List<ResEntry> list = Read(exePath);
        ApplyIconEntries(list, icoBytes);
        Write(exePath, list);
    }

    public static void ApplyVersion(string exePath, VersionInfo vi)
    {
        List<ResEntry> list = Read(exePath);
        list.RemoveAll(e => e.Type == RT_VERSION && e.Name == 1);
        list.Add(new ResEntry { Type = RT_VERSION, Name = 1, Lang = 0, Data = BuildVersionBlob(vi) });
        Write(exePath, list);
    }

    private static void ApplyIconEntries(List<ResEntry> list, byte[] ico)
    {
        int count = BitConverter.ToInt16(ico, 4);
        if (count <= 0) throw new IOException("ملف الأيقونة فاضي.");
        list.RemoveAll(e => e.Type == RT_ICON || (e.Type == RT_GROUP_ICON && e.Name == IDI_APPLICATION));
        int added = 0;
        for (int i = 0; i < count; i++)
        {
            int off = 6 + i * 16;
            if (off + 16 > ico.Length) break;
            int size = BitConverter.ToInt32(ico, off + 8);
            int dataOff = BitConverter.ToInt32(ico, off + 12);
            if (size <= 0 || dataOff < 0 || dataOff + size > ico.Length) continue;
            byte[] img = new byte[size];
            Buffer.BlockCopy(ico, dataOff, img, 0, size);
            added++;
            list.Add(new ResEntry { Type = RT_ICON, Name = added, Lang = 0, Data = img });
        }
        if (added == 0) throw new IOException("ملف الأيقونة مش صحيح.");
        using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter w = new BinaryWriter(ms))
        {
            w.Write(ico, 0, 6);
            int id = 0;
            for (int i = 0; i < count && id < added; i++)
            {
                int off = 6 + i * 16;
                if (off + 16 > ico.Length) break;
                int size = BitConverter.ToInt32(ico, off + 8);
                int dataOff = BitConverter.ToInt32(ico, off + 12);
                if (size <= 0 || dataOff < 0 || dataOff + size > ico.Length) continue;
                id++;
                w.Write(ico, off, 12);
                w.Write((short)id);
            }
            list.Add(new ResEntry { Type = RT_GROUP_ICON, Name = IDI_APPLICATION, Lang = 0, Data = ms.ToArray() });
        }
    }

    // ---------- reading existing resources ----------

    public static List<ResEntry> Read(string exePath)
    {
        List<ResEntry> list = new List<ResEntry>();
        try
        {
            byte[] f = File.ReadAllBytes(exePath);
            PeFile pe = PeFile.Parse(f);
            if (pe.RsrcRva == 0 || pe.RsrcSize == 0) return list;
            int baseOff = pe.RvaToOffset(pe.RsrcRva);
            if (baseOff < 0) return list;
            List<int[]> paths = new List<int[]>();
            WalkDir(f, baseOff, baseOff, 0, new int[3], paths);
            foreach (int[] p in paths)
            {
                int dataEntry = p[3];
                uint rva = BitConverter.ToUInt32(f, dataEntry);
                int size = BitConverter.ToInt32(f, dataEntry + 4);
                int off = pe.RvaToOffset(rva);
                if (off < 0 || size <= 0 || off + size > f.Length) continue;
                byte[] data = new byte[size];
                Buffer.BlockCopy(f, off, data, 0, size);
                list.Add(new ResEntry { Type = p[0], Name = p[1], Lang = p[2], Data = data });
            }
        }
        catch { }
        return list;
    }

    // p[0]=type p[1]=name p[2]=lang p[3]=file offset of the IMAGE_RESOURCE_DATA_ENTRY
    private static void WalkDir(byte[] f, int baseOff, int dirOff, int level, int[] p, List<int[]> outList)
    {
        if (level > 2 || dirOff + 16 > f.Length) return;
        int named = BitConverter.ToUInt16(f, dirOff + 12);
        int ids = BitConverter.ToUInt16(f, dirOff + 14);
        int total = named + ids;
        if (total < 0 || total > 4096) return;
        for (int i = 0; i < total; i++)
        {
            int e = dirOff + 16 + i * 8;
            if (e + 8 > f.Length) return;
            int nameField = BitConverter.ToInt32(f, e);
            int offField = BitConverter.ToInt32(f, e + 4);
            bool isDir = (offField & unchecked((int)0x80000000)) != 0;
            int childOff = baseOff + (offField & 0x7FFFFFFF);
            int key = (nameField & unchecked((int)0x80000000)) != 0 ? -1 : nameField;
            if (isDir)
            {
                int[] np = (int[])p.Clone();
                np[level] = key;
                WalkDir(f, baseOff, childOff, level + 1, np, outList);
            }
            else if (level == 2)
            {
                int[] np = (int[])p.Clone();
                np[2] = key;
                np = new int[] { np[0], np[1], np[2], childOff };
                outList.Add(np);
            }
        }
    }

    // ---------- writing ----------

    public static void Write(string exePath, List<ResEntry> entries)
    {
        byte[] f = File.ReadAllBytes(exePath);
        PeFile pe = PeFile.Parse(f);
        List<int> dataEntryOffsets;
        int size;
        byte[] section = BuildSection(entries, out dataEntryOffsets, out size);

        PeSection existing = pe.RsrcRva != 0 ? pe.FindSection(pe.RsrcRva) : null;
        if (existing != null && section.Length <= existing.RawSize)
        {
            // fits in the section that is already there: overwrite in place
            Array.Clear(f, (int)existing.RawPtr, (int)existing.RawSize);
            Buffer.BlockCopy(section, 0, f, (int)existing.RawPtr, section.Length);
            AddRva(f, section, dataEntryOffsets, existing.VirtualAddress);
            PeFile.SetDword(f, pe.Opt + pe.SectionDirEntry(2) + 4, (uint)size);
            PeFile.SetDword(f, pe.SectionTable + existing.Index * 40 + 8, (uint)size);
            File.WriteAllBytes(exePath, f);
            return;
        }
        byte[] result = AppendSection(f, pe, section, dataEntryOffsets, size);
        File.WriteAllBytes(exePath, result);
    }

    private static void AddRva(byte[] file, byte[] section, List<int> dataEntryOffsets, uint rva)
    {
        foreach (int o in dataEntryOffsets)
        {
            uint v = BitConverter.ToUInt32(section, o);
            PeFile.SetDword(section, o, v + rva);
        }
    }

    private static byte[] AppendSection(byte[] f, PeFile pe, byte[] section, List<int> dataEntryOffsets, int size)
    {
        uint fileAlign = pe.FileAlign == 0 ? 0x200u : pe.FileAlign;
        uint sectAlign = pe.SectAlign == 0 ? 0x1000u : pe.SectAlign;

        uint lastEndRva = 0, lastEndRaw = (uint)f.Length;
        foreach (PeSection s in pe.Sections)
        {
            uint end = s.VirtualAddress + Math.Max(s.VirtualSize, s.RawSize);
            if (end > lastEndRva) lastEndRva = end;
            uint rend = s.RawPtr + s.RawSize;
            if (rend > lastEndRaw) lastEndRaw = rend;
        }
        uint newRva = Align(lastEndRva, sectAlign);
        uint newRaw = Align(lastEndRaw, fileAlign);

        // make room for one more 40-byte section header if the header area is full
        int hdrEnd = pe.SectionTable + pe.NumSections * 40;
        int slack = pe.FirstRaw - hdrEnd;
        byte[] work = f;
        if (slack < 40)
        {
            int need = 40 - slack;
            need = (int)Align((uint)need, fileAlign);
            byte[] grown = new byte[f.Length + need];
            Buffer.BlockCopy(f, 0, grown, 0, hdrEnd);
            Buffer.BlockCopy(f, hdrEnd, grown, hdrEnd + need, f.Length - hdrEnd);
            for (int i = 0; i < pe.NumSections; i++)
            {
                int o = pe.SectionTable + i * 40 + 20;
                uint rp = BitConverter.ToUInt32(grown, o);
                PeFile.SetDword(grown, o, rp + (uint)need);
            }
            work = grown;
            newRaw = Align((uint)work.Length, fileAlign);
        }

        int pad = (int)(newRaw - work.Length);
        if (pad < 0) pad = 0;
        byte[] result = new byte[newRaw + Align((uint)section.Length, fileAlign)];
        Buffer.BlockCopy(work, 0, result, 0, work.Length);
        Buffer.BlockCopy(section, 0, result, (int)newRaw, section.Length);
        AddRva(result, section, dataEntryOffsets, newRva);
        // AddRva patched the copy inside 'result'; the offsets are relative to the section start
        foreach (int o in dataEntryOffsets)
        {
            uint v = BitConverter.ToUInt32(section, o);
            PeFile.SetDword(result, (int)newRaw + o, v + newRva);
        }

        int hdrOff = pe.SectionTable + pe.NumSections * 40;
        byte[] nameBytes = new byte[8];
        Encoding.ASCII.GetBytes(".rsrc").CopyTo(nameBytes, 0);
        Buffer.BlockCopy(nameBytes, 0, result, hdrOff, 8);
        PeFile.SetDword(result, hdrOff + 8, (uint)size);              // VirtualSize
        PeFile.SetDword(result, hdrOff + 12, newRva);                 // VirtualAddress
        PeFile.SetDword(result, hdrOff + 16, (uint)Align((uint)section.Length, fileAlign)); // SizeOfRawData
        PeFile.SetDword(result, hdrOff + 20, newRaw);                 // PointerToRawData
        PeFile.SetDword(result, hdrOff + 36, 0x40000040);             // initialized data, read

        PeFile.SetWord(result, pe.Coff + 2, (ushort)(pe.NumSections + 1));
        uint imageSize = Align(newRva + (uint)Align((uint)section.Length, fileAlign), sectAlign);
        PeFile.SetDword(result, pe.Opt + 56, imageSize);              // SizeOfImage
        PeFile.SetDword(result, pe.Opt + pe.SectionDirEntry(2), newRva);
        PeFile.SetDword(result, pe.Opt + pe.SectionDirEntry(2) + 4, (uint)size);
        return result;
    }

    private static uint Align(uint v, uint a) { if (a == 0) return v; return (v + a - 1) / a * a; }

    // Builds a complete .rsrc section image. Directory and data-entry offsets are
    // section-relative; the data entries' OffsetToData fields are filled in later
    // once the section's RVA is known.
    private static byte[] BuildSection(List<ResEntry> entries, out List<int> dataEntryOffsets, out int size)
    {
        List<int> types = new List<int>();
        foreach (ResEntry e in entries) if (!types.Contains(e.Type)) types.Add(e.Type);
        types.Sort();

        List<byte> sec = new List<byte>();
        int rootSize = 16 + types.Count * 8;
        int offset = rootSize;
        Dictionary<int, int> typeDir = new Dictionary<int, int>();
        foreach (int t in types) { typeDir[t] = offset; offset += 16 + NameList(entries, t).Count * 8; }
        Dictionary<string, int> nameDir = new Dictionary<string, int>();
        foreach (int t in types)
            foreach (int n in NameList(entries, t)) { nameDir[t + "_" + n] = offset; offset += 16 + 8; }
        dataEntryOffsets = new List<int>();
        Dictionary<ResEntry, int> entryOff = new Dictionary<ResEntry, int>();
        foreach (ResEntry e in entries) { entryOff[e] = offset; dataEntryOffsets.Add(offset); offset += 16; }
        Dictionary<ResEntry, int> blobOff = new Dictionary<ResEntry, int>();
        int cur = offset;
        foreach (ResEntry e in entries) { blobOff[e] = cur; cur = (int)Align((uint)(cur + e.Data.Length), 4); }

        byte[] b = new byte[cur];
        DirHeader(b, 0, types.Count);
        for (int i = 0; i < types.Count; i++)
        {
            PeFile.SetDword(b, 16 + i * 8, (uint)types[i]);
            PeFile.SetDword(b, 20 + i * 8, 0x80000000u | (uint)typeDir[types[i]]);
        }
        foreach (int t in types)
        {
            List<int> names = NameList(entries, t);
            int d = typeDir[t];
            DirHeader(b, d, names.Count);
            for (int i = 0; i < names.Count; i++)
            {
                PeFile.SetDword(b, d + 16 + i * 8, (uint)names[i]);
                PeFile.SetDword(b, d + 20 + i * 8, 0x80000000u | (uint)nameDir[t + "_" + names[i]]);
            }
            foreach (int n in names)
            {
                ResEntry e = null;
                foreach (ResEntry x in entries) if (x.Type == t && x.Name == n) { e = x; break; }
                int ld = nameDir[t + "_" + n];
                DirHeader(b, ld, 1);
                PeFile.SetDword(b, ld + 16, (uint)e.Lang);
                PeFile.SetDword(b, ld + 20, (uint)entryOff[e]);
                PeFile.SetDword(b, entryOff[e], (uint)blobOff[e]);  // OffsetToData, fixed up with the RVA later
                PeFile.SetDword(b, entryOff[e] + 4, (uint)e.Data.Length);
                PeFile.SetDword(b, entryOff[e] + 8, 0);
                PeFile.SetDword(b, entryOff[e] + 12, 0);
                Buffer.BlockCopy(e.Data, 0, b, blobOff[e], e.Data.Length);
            }
        }
        size = cur;
        return b;
    }

    private static List<int> NameList(List<ResEntry> entries, int type)
    {
        List<int> names = new List<int>();
        foreach (ResEntry e in entries) if (e.Type == type && !names.Contains(e.Name)) names.Add(e.Name);
        names.Sort();
        return names;
    }

    private static void DirHeader(byte[] b, int off, int count)
    {
        for (int i = 0; i < 16; i++) b[off + i] = 0;
        b[off + 14] = (byte)(count & 0xFF);
        b[off + 15] = (byte)(count >> 8);
    }

    // ---------- version info ----------

    public static byte[] BuildVersionBlob(VersionInfo vi)
    {
        int[] v = ParseVersion(vi.Version);
        uint ms = (uint)((v[0] << 16) | v[1]);
        uint ls = (uint)((v[2] << 16) | v[3]);
        List<byte> fixedInfo = new List<byte>();
        AddDword(fixedInfo, 0xFEEF04BDu);
        AddDword(fixedInfo, 0x00010000u);
        AddDword(fixedInfo, ms); AddDword(fixedInfo, ls);
        AddDword(fixedInfo, ms); AddDword(fixedInfo, ls);
        AddDword(fixedInfo, 0x3Fu);
        AddDword(fixedInfo, 0);
        AddDword(fixedInfo, 0x00040004u);
        AddDword(fixedInfo, 1);
        AddDword(fixedInfo, 0); AddDword(fixedInfo, 0); AddDword(fixedInfo, 0);

        List<byte> strings = new List<byte>();
        AddString(strings, "CompanyName", vi.Company);
        AddString(strings, "FileDescription", vi.Description);
        AddString(strings, "FileVersion", vi.Version);
        AddString(strings, "InternalName", vi.Product);
        AddString(strings, "LegalCopyright", vi.Copyright);
        AddString(strings, "OriginalFilename", vi.OriginalName);
        AddString(strings, "ProductName", vi.Product);
        AddString(strings, "ProductVersion", vi.Version);
        List<byte> table = Block("040904B0", strings, 0, 1);
        List<byte> sfi = Block("StringFileInfo", table, 0, 1);

        List<byte> body = new List<byte>();
        AddKey(body, "VS_VERSION_INFO");
        PadBlock(body);
        body.AddRange(fixedInfo);
        body.AddRange(sfi);
        return BlockRaw(body, 52, 0).ToArray();
    }

    private static List<byte> Block(string key, List<byte> children, int valueLen, int type)
    {
        List<byte> body = new List<byte>();
        AddKey(body, key);
        PadBlock(body);
        body.AddRange(children);
        return BlockRaw(body, valueLen, type);
    }

    private static List<byte> BlockRaw(List<byte> body, int valueLen, int type)
    {
        List<byte> full = new List<byte>();
        int total = 6 + body.Count;
        full.Add((byte)(total & 0xFF)); full.Add((byte)(total >> 8));
        full.Add((byte)(valueLen & 0xFF)); full.Add((byte)(valueLen >> 8));
        full.Add((byte)(type & 0xFF)); full.Add((byte)(type >> 8));
        full.AddRange(body);
        return full;
    }

    private static void AddString(List<byte> list, string key, string value)
    {
        List<byte> body = new List<byte>();
        AddKey(body, key);
        PadBlock(body);
        body.AddRange(Encoding.Unicode.GetBytes(value ?? ""));
        body.Add(0); body.Add(0);
        PadBlock(body);
        int total = 6 + body.Count;
        list.Add((byte)(total & 0xFF)); list.Add((byte)(total >> 8));
        int vl = (value ?? "").Length + 1;
        list.Add((byte)(vl & 0xFF)); list.Add((byte)(vl >> 8));
        list.Add(1); list.Add(0);
        list.AddRange(body);
    }

    private static void AddKey(List<byte> b, string key)
    {
        b.AddRange(Encoding.Unicode.GetBytes(key));
        b.Add(0); b.Add(0);
    }

    private static void Pad4(List<byte> b) { while (b.Count % 4 != 0) b.Add(0); }

    // Padding inside a resource block is measured from the block's first byte, which
    // includes the 6-byte (length, value length, type) header.
    private static void PadBlock(List<byte> b) { while ((6 + b.Count) % 4 != 0) b.Add(0); }

    private static void AddDword(List<byte> b, uint v)
    {
        b.Add((byte)v); b.Add((byte)(v >> 8)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 24));
    }

    public static int[] ParseVersion(string v)
    {
        int[] p = { 0, 0, 0, 0 };
        try
        {
            string[] s = (v ?? "").Split('.');
            for (int i = 0; i < 4 && i < s.Length; i++) { int x; int.TryParse(s[i], out x); p[i] = Math.Max(0, Math.Min(65535, x)); }
        }
        catch { }
        return p;
    }
}

// Minimal PE header reader/writer helpers.
internal sealed class PeSection
{
    public int Index;
    public uint VirtualSize, VirtualAddress, RawSize, RawPtr;
}

internal sealed class PeFile
{
    public byte[] F;
    public int Coff, Opt, SectionTable, NumSections, FirstRaw;
    public uint FileAlign, SectAlign, RsrcRva, RsrcSize;
    public List<PeSection> Sections = new List<PeSection>();

    public static PeFile Parse(byte[] f)
    {
        PeFile p = new PeFile();
        p.F = f;
        int lfanew = BitConverter.ToInt32(f, 0x3C);
        p.Coff = lfanew + 4;
        p.NumSections = BitConverter.ToUInt16(f, p.Coff + 2);
        int optSize = BitConverter.ToUInt16(f, p.Coff + 16);
        p.Opt = p.Coff + 20;
        bool pe32plus = BitConverter.ToUInt16(f, p.Opt) == 0x20b;
        p.SectAlign = BitConverter.ToUInt32(f, p.Opt + 32);
        p.FileAlign = BitConverter.ToUInt32(f, p.Opt + 36);
        p.SectionTable = p.Opt + optSize;
        int ddOff = p.Opt + (pe32plus ? 112 : 96);
        p.RsrcRva = BitConverter.ToUInt32(f, ddOff + 16);
        p.RsrcSize = BitConverter.ToUInt32(f, ddOff + 20);
        for (int i = 0; i < p.NumSections; i++)
        {
            int o = p.SectionTable + i * 40;
            PeSection s = new PeSection();
            s.Index = i;
            s.VirtualSize = BitConverter.ToUInt32(f, o + 8);
            s.VirtualAddress = BitConverter.ToUInt32(f, o + 12);
            s.RawSize = BitConverter.ToUInt32(f, o + 16);
            s.RawPtr = BitConverter.ToUInt32(f, o + 20);
            p.Sections.Add(s);
        }
        p.FirstRaw = p.Sections.Count > 0 ? (int)p.Sections[0].RawPtr : p.SectionTable + p.NumSections * 40;
        return p;
    }

    public int SectionDirEntry(int index) { return (BitConverter.ToUInt16(F, Opt) == 0x20b ? 112 : 96) + index * 8; }

    public PeSection FindSection(uint rva)
    {
        foreach (PeSection s in Sections)
            if (rva >= s.VirtualAddress && rva < s.VirtualAddress + Math.Max(s.VirtualSize, s.RawSize)) return s;
        return null;
    }

    public int RvaToOffset(uint rva)
    {
        PeSection s = FindSection(rva);
        if (s == null) return -1;
        return (int)(s.RawPtr + (rva - s.VirtualAddress));
    }

    public static void SetDword(byte[] b, int off, uint v)
    {
        b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); b[off + 2] = (byte)(v >> 16); b[off + 3] = (byte)(v >> 24);
    }

    public static void SetWord(byte[] b, int off, ushort v) { b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); }
}
