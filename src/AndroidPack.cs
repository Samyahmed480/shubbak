// Shubbak Android packer: patches a pre-built template APK/AAB (name, package, version, icon, payload) and signs it.
// No Java, no Android SDK: binary-manifest patching, zip rewrite, APK Signature Scheme v2, AAB jar signing, all in C#.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

public class AndroidOpts
{
    public string Package, Name, VersionName = "1.0";
    public int VersionCode = 1;
    public Func<int, byte[]> IconPng;                          // size -> png bytes (null keeps the template icon)
    public Dictionary<string, byte[]> Payload = new Dictionary<string, byte[]>(); // path inside assets/ -> bytes
    public List<string> RemovePrefixes = new List<string>();   // template assets removed first (relative to assets/)
    public List<string> Abis;                                  // APK only: keep these lib/<abi> (null = all)
}

public static class AndroidPack
{
    // ---------------------------------------------------------------- key (own ASN.1, works on any .NET 4.x, no CertificateRequest needed)
    public class KeyPair { public RSACryptoServiceProvider Rsa; public byte[] CertDer, Spki, IssuerDer, SerialDer; }

    static byte[] Tlv(int tag, byte[] c)
    {
        var m = new MemoryStream(); m.WriteByte((byte)tag);
        if (c.Length < 0x80) m.WriteByte((byte)c.Length);
        else if (c.Length < 0x100) { m.WriteByte(0x81); m.WriteByte((byte)c.Length); }
        else if (c.Length < 0x10000) { m.WriteByte(0x82); m.WriteByte((byte)(c.Length >> 8)); m.WriteByte((byte)c.Length); }
        else { m.WriteByte(0x83); m.WriteByte((byte)(c.Length >> 16)); m.WriteByte((byte)(c.Length >> 8)); m.WriteByte((byte)c.Length); }
        m.Write(c, 0, c.Length); return m.ToArray();
    }
    static byte[] Seq(params byte[][] a) { return Tlv(0x30, Cat(a)); }
    static byte[] SetOf(params byte[][] a) { return Tlv(0x31, Cat(a)); }
    static byte[] DInt(byte[] be) { int i = 0; while (i < be.Length - 1 && be[i] == 0) i++; var v = new byte[be.Length - i]; Buffer.BlockCopy(be, i, v, 0, v.Length); if ((v[0] & 0x80) != 0) v = Cat(new byte[] { 0 }, v); return Tlv(0x02, v); }
    static byte[] DIntV(int v) { return Tlv(0x02, new byte[] { (byte)v }); }
    static byte[] Oid(string o)
    {
        var p = o.Split('.'); var m = new MemoryStream(); m.WriteByte((byte)(int.Parse(p[0]) * 40 + int.Parse(p[1])));
        for (int i = 2; i < p.Length; i++) { long v = long.Parse(p[i]); var t = new List<byte>(); t.Add((byte)(v & 0x7f)); v >>= 7; while (v > 0) { t.Add((byte)(0x80 | (v & 0x7f))); v >>= 7; } t.Reverse(); foreach (var b in t) m.WriteByte(b); }
        return Tlv(0x06, m.ToArray());
    }
    static readonly byte[] Null = new byte[] { 5, 0 };
    static byte[] AlgSha256Rsa() { return Seq(Oid("1.2.840.113549.1.1.11"), Null); }

    static byte[] Aes(byte[] data, string pw, byte[] salt, byte[] iv, bool enc)
    {
        var kd = new Rfc2898DeriveBytes(pw, salt, 20000);
        using (var aes = new AesManaged { Key = kd.GetBytes(32), IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 })
        using (var t = enc ? aes.CreateEncryptor() : aes.CreateDecryptor()) return t.TransformFinalBlock(data, 0, data.Length);
    }

    static byte[] Rnd(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }

    // keyBase: path without extension. Creates keyBase.key (encrypted) and keyBase.password.txt; keyBase.cer = public certificate
    public static KeyPair LoadOrCreateKey(string keyBase, string subject)
    {
        string kf = keyBase + ".key", pf = keyBase + ".password.txt", cf = keyBase + ".cer";
        var kp = new KeyPair();
        if (File.Exists(kf) && File.Exists(pf) && File.Exists(cf))
        {
            string pw0 = File.ReadAllText(pf).Trim(); var raw = File.ReadAllBytes(kf);
            var salt = new byte[16]; var iv = new byte[16]; Buffer.BlockCopy(raw, 0, salt, 0, 16); Buffer.BlockCopy(raw, 16, iv, 0, 16);
            var body = new byte[raw.Length - 32]; Buffer.BlockCopy(raw, 32, body, 0, body.Length);
            var xml = Encoding.UTF8.GetString(Aes(body, pw0, salt, iv, false));
            kp.Rsa = new RSACryptoServiceProvider(); kp.Rsa.FromXmlString(xml);
            kp.CertDer = File.ReadAllBytes(cf); FillCertParts(kp); return kp;
        }
        string pw = Convert.ToBase64String(Rnd(18)).Replace('+', 'a').Replace('/', 'b').Replace('=', 'c');
        kp.Rsa = new RSACryptoServiceProvider(2048);
        var pr = kp.Rsa.ExportParameters(false);
        var spki = Seq(Seq(Oid("1.2.840.113549.1.1.1"), Null), Tlv(0x03, Cat(new byte[] { 0 }, Seq(DInt(pr.Modulus), DInt(pr.Exponent)))));
        var name = Seq(SetOf(Seq(Oid("2.5.4.3"), Tlv(0x0c, Encoding.UTF8.GetBytes(subject)))));
        var serial = Rnd(8); serial[0] &= 0x7f; if (serial[0] == 0) serial[0] = 1;
        Func<DateTime, byte[]> ut = d => d.Year < 2050 ? Tlv(0x17, Encoding.ASCII.GetBytes(d.ToString("yyMMddHHmmss") + "Z")) : Tlv(0x18, Encoding.ASCII.GetBytes(d.ToString("yyyyMMddHHmmss") + "Z"));
        var tbs = Seq(Tlv(0xa0, DIntV(2)), DInt(serial), AlgSha256Rsa(), name, Seq(ut(DateTime.UtcNow.AddDays(-1)), ut(DateTime.UtcNow.AddYears(30))), name, spki);
        var sig = kp.Rsa.SignData(tbs, CryptoConfig.MapNameToOID("SHA256"));
        kp.CertDer = Seq(tbs, AlgSha256Rsa(), Tlv(0x03, Cat(new byte[] { 0 }, sig)));
        var salt2 = Rnd(16); var iv2 = Rnd(16);
        File.WriteAllBytes(kf, Cat(salt2, iv2, Aes(Encoding.UTF8.GetBytes(kp.Rsa.ToXmlString(true)), pw, salt2, iv2, true)));
        File.WriteAllBytes(cf, kp.CertDer); File.WriteAllText(pf, pw + "\r\n");
        FillCertParts(kp); return kp;
    }

    static byte[] Tlv0(byte[] d, int at, out int hl, out int len, out int tag)
    {
        tag = d[at]; int l = d[at + 1]; hl = 2; if ((l & 0x80) != 0) { int nb = l & 0x7f; l = 0; for (int i = 0; i < nb; i++) l = (l << 8) | d[at + 2 + i]; hl = 2 + nb; }
        len = l; return null;
    }
    static void FillCertParts(KeyPair kp)
    {
        byte[] d = kp.CertDer; int hl, len, tag;
        Tlv0(d, 0, out hl, out len, out tag); int tbsAt = hl; Tlv0(d, tbsAt, out hl, out len, out tag); int q = tbsAt + hl;
        Tlv0(d, q, out hl, out len, out tag); if (tag == 0xa0) q += hl + len;
        int[] st = new int[7]; byte[][] parts = new byte[7][];
        for (int i = 0; i < 6; i++) { Tlv0(d, q, out hl, out len, out tag); parts[i] = new byte[hl + len]; Buffer.BlockCopy(d, q, parts[i], 0, parts[i].Length); q += hl + len; }
        kp.SerialDer = parts[0]; kp.IssuerDer = parts[2]; kp.Spki = parts[5];
    }

    // ---------------------------------------------------------------- zip
    class ZE { public string Name; public ushort Method; public uint Crc, CSize, USize; public byte[] Raw; public ushort Time = 0, Date = 0x21; }

    static ushort U16(byte[] b, int o) { return (ushort)(b[o] | (b[o + 1] << 8)); }
    static uint U32(byte[] b, int o) { return (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24)); }

    static List<ZE> ReadZip(byte[] z)
    {
        int eocd = -1;
        for (int i = z.Length - 22; i >= Math.Max(0, z.Length - 70000); i--) if (U32(z, i) == 0x06054b50) { eocd = i; break; }
        if (eocd < 0) throw new InvalidDataException("not a zip");
        int n = U16(z, eocd + 10); int cd = (int)U32(z, eocd + 16);
        var res = new List<ZE>();
        for (int k = 0; k < n; k++)
        {
            if (U32(z, cd) != 0x02014b50) throw new InvalidDataException("bad central directory");
            var e = new ZE();
            e.Method = U16(z, cd + 10); e.Time = U16(z, cd + 12); e.Date = U16(z, cd + 14); e.Crc = U32(z, cd + 16); e.CSize = U32(z, cd + 20); e.USize = U32(z, cd + 24);
            int nl = U16(z, cd + 28), el = U16(z, cd + 30), cl = U16(z, cd + 32); int lo = (int)U32(z, cd + 42);
            e.Name = Encoding.UTF8.GetString(z, cd + 46, nl);
            int lnl = U16(z, lo + 26), lel = U16(z, lo + 28); int ds = lo + 30 + lnl + lel;
            e.Raw = new byte[e.CSize]; Buffer.BlockCopy(z, ds, e.Raw, 0, (int)e.CSize);
            res.Add(e); cd += 46 + nl + el + cl;
        }
        return res;
    }

    static ZE Make(string name, byte[] data, bool store)
    {
        var e = new ZE { Name = name, USize = (uint)data.Length };
        uint c = Crc32(data); e.Crc = c;
        if (store || data.Length == 0) { e.Method = 0; e.Raw = data; }
        else
        {
            using (var ms = new MemoryStream())
            {
                using (var ds = new DeflateStream(ms, CompressionMode.Compress, true)) ds.Write(data, 0, data.Length);
                var d = ms.ToArray();
                if (d.Length >= data.Length) { e.Method = 0; e.Raw = data; } else { e.Method = 8; e.Raw = d; }
            }
        }
        e.CSize = (uint)e.Raw.Length; return e;
    }

    static byte[] Unpack(ZE e)
    {
        if (e.Method == 0) return e.Raw;
        using (var ms = new MemoryStream(e.Raw)) using (var ds = new DeflateStream(ms, CompressionMode.Decompress)) using (var o = new MemoryStream())
        { ds.CopyTo(o); return o.ToArray(); }
    }

    static uint[] crcTab;
    static uint Crc32(byte[] d)
    {
        if (crcTab == null) { crcTab = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; crcTab[i] = c; } }
        uint r = 0xFFFFFFFF; foreach (byte b in d) r = crcTab[(r ^ b) & 0xFF] ^ (r >> 8); return ~r;
    }

    static void W16(Stream s, int v) { s.WriteByte((byte)v); s.WriteByte((byte)(v >> 8)); }
    static void W32(Stream s, uint v) { W16(s, (int)(v & 0xFFFF)); W16(s, (int)(v >> 16)); }

    // align: stored entries are padded so their data starts on a 4-byte boundary (needed for resources.arsc on target 30+)
    static byte[] WriteZip(List<ZE> es)
    {
        var ms = new MemoryStream(); var offs = new List<uint>();
        foreach (var e in es)
        {
            offs.Add((uint)ms.Length);
            var nb = Encoding.UTF8.GetBytes(e.Name);
            int pad = 0;
            if (e.Method == 0) { long dataStart = ms.Length + 30 + nb.Length; pad = (int)((4 - (dataStart % 4)) % 4); }
            W32(ms, 0x04034b50); W16(ms, 20); W16(ms, 0x0800); W16(ms, e.Method); W16(ms, e.Time); W16(ms, e.Date);
            W32(ms, e.Crc); W32(ms, e.CSize); W32(ms, e.USize); W16(ms, nb.Length); W16(ms, pad);
            ms.Write(nb, 0, nb.Length); for (int i = 0; i < pad; i++) ms.WriteByte(0);
            ms.Write(e.Raw, 0, e.Raw.Length);
        }
        uint cdStart = (uint)ms.Length;
        for (int i = 0; i < es.Count; i++)
        {
            var e = es[i]; var nb = Encoding.UTF8.GetBytes(e.Name);
            W32(ms, 0x02014b50); W16(ms, 20); W16(ms, 20); W16(ms, 0x0800); W16(ms, e.Method); W16(ms, e.Time); W16(ms, e.Date);
            W32(ms, e.Crc); W32(ms, e.CSize); W32(ms, e.USize); W16(ms, nb.Length); W16(ms, 0); W16(ms, 0); W16(ms, 0); W16(ms, 0); W32(ms, 0); W32(ms, offs[i]);
            ms.Write(nb, 0, nb.Length);
        }
        uint cdLen = (uint)ms.Length - cdStart;
        W32(ms, 0x06054b50); W16(ms, 0); W16(ms, 0); W16(ms, es.Count); W16(ms, es.Count); W32(ms, cdLen); W32(ms, cdStart); W16(ms, 0);
        return ms.ToArray();
    }

    // ---------------------------------------------------------------- binary manifest (AXML)
    public static byte[] PatchAxml(byte[] x, string pkg, string label, string verName, int verCode)
    {
        if (U16(x, 0) != 0x0003) throw new InvalidDataException("not AXML");
        int poolOff = 8; if (U16(x, poolOff) != 0x0001) throw new InvalidDataException("no string pool");
        int psize = (int)U32(x, poolOff + 4); int scount = (int)U32(x, poolOff + 8); int stcount = (int)U32(x, poolOff + 12);
        uint flags = U32(x, poolOff + 16); int sstart = (int)U32(x, poolOff + 20);
        if (stcount != 0) throw new InvalidDataException("styled strings not supported");
        bool utf8 = (flags & 0x100) != 0;
        var strs = new string[scount];
        for (int i = 0; i < scount; i++)
        {
            int p = poolOff + sstart + (int)U32(x, poolOff + 28 + 4 * i);
            if (utf8)
            {
                int l = x[p++]; if ((l & 0x80) != 0) l = ((l & 0x7f) << 8) | x[p++];
                int bl = x[p++]; if ((bl & 0x80) != 0) bl = ((bl & 0x7f) << 8) | x[p++];
                strs[i] = Encoding.UTF8.GetString(x, p, bl);
            }
            else
            {
                int l = U16(x, p); p += 2; if ((l & 0x8000) != 0) { l = ((l & 0x7fff) << 16) | U16(x, p); p += 2; }
                strs[i] = Encoding.Unicode.GetString(x, p, l * 2);
            }
        }
        // walk element chunks, patch typed ints, remember string indices to rewrite
        int pos = poolOff + psize; var rewrite = new Dictionary<int, string>();
        var xr = (byte[])x.Clone();
        while (pos + 8 <= xr.Length)
        {
            int t = U16(xr, pos); int sz = (int)U32(xr, pos + 4);
            if (t == 0x0102)
            {
                int ext = pos + 16; int attrStart = U16(xr, ext + 8); int attrSize = U16(xr, ext + 10); int attrCount = U16(xr, ext + 12);
                int elName = (int)U32(xr, ext + 4);
                for (int a = 0; a < attrCount; a++)
                {
                    int ao = ext + attrStart + a * attrSize;
                    int nm = (int)U32(xr, ao + 4); string an = nm >= 0 && nm < scount ? strs[nm] : "";
                    int dtype = xr[ao + 15]; uint data = U32(xr, ao + 16);
                    string en = elName >= 0 && elName < scount ? strs[elName] : "";
                    if (en == "manifest" && an == "package" && dtype == 3) rewrite[(int)data] = pkg;
                    else if (en == "manifest" && an == "versionName" && dtype == 3) rewrite[(int)data] = verName;
                    else if (en == "manifest" && an == "versionCode") { xr[ao + 16] = (byte)verCode; xr[ao + 17] = (byte)(verCode >> 8); xr[ao + 18] = (byte)(verCode >> 16); xr[ao + 19] = (byte)(verCode >> 24); }
                    else if (en == "application" && an == "label" && dtype == 3) rewrite[(int)data] = label;
                }
            }
            if (sz <= 0) break; pos += sz;
        }
        foreach (var kv in rewrite) strs[kv.Key] = kv.Value;
        // rebuild pool
        var data2 = new MemoryStream(); var offs = new int[scount];
        for (int i = 0; i < scount; i++)
        {
            offs[i] = (int)data2.Length;
            if (utf8)
            {
                var b = Encoding.UTF8.GetBytes(strs[i]); int cl = strs[i].Length;
                if (cl > 0x7f) { data2.WriteByte((byte)(0x80 | (cl >> 8))); data2.WriteByte((byte)cl); } else data2.WriteByte((byte)cl);
                if (b.Length > 0x7f) { data2.WriteByte((byte)(0x80 | (b.Length >> 8))); data2.WriteByte((byte)b.Length); } else data2.WriteByte((byte)b.Length);
                data2.Write(b, 0, b.Length); data2.WriteByte(0);
            }
            else
            {
                var b = Encoding.Unicode.GetBytes(strs[i]); int cl = strs[i].Length;
                if (cl > 0x7fff) { W16(data2, 0x8000 | (cl >> 16)); W16(data2, cl & 0xffff); } else W16(data2, cl);
                data2.Write(b, 0, b.Length); W16(data2, 0);
            }
        }
        while (data2.Length % 4 != 0) data2.WriteByte(0);
        int newStart = 28 + 4 * scount; int newSize = newStart + (int)data2.Length;
        var o = new MemoryStream();
        o.Write(xr, 0, 8);                               // file header (size fixed below)
        W16(o, 1); W16(o, 28); W32(o, (uint)newSize); W32(o, (uint)scount); W32(o, 0); W32(o, flags); W32(o, (uint)newStart); W32(o, 0);
        foreach (int off in offs) W32(o, (uint)off);
        data2.WriteTo(o);
        o.Write(xr, poolOff + psize, xr.Length - (poolOff + psize));
        var res = o.ToArray(); res[4] = (byte)res.Length; res[5] = (byte)(res.Length >> 8); res[6] = (byte)(res.Length >> 16); res[7] = (byte)(res.Length >> 24);
        return res;
    }

    // ---------------------------------------------------------------- proto manifest (AAB)
    struct PF { public int F; public int W; public ulong V; public byte[] B; }
    static List<PF> PParse(byte[] d)
    {
        var l = new List<PF>(); int p = 0;
        while (p < d.Length)
        {
            ulong key = RV(d, ref p); var f = new PF { F = (int)(key >> 3), W = (int)(key & 7) };
            if (f.W == 0) f.V = RV(d, ref p);
            else if (f.W == 2) { int n = (int)RV(d, ref p); f.B = new byte[n]; Buffer.BlockCopy(d, p, f.B, 0, n); p += n; }
            else if (f.W == 5) { f.B = new byte[4]; Buffer.BlockCopy(d, p, f.B, 0, 4); p += 4; }
            else if (f.W == 1) { f.B = new byte[8]; Buffer.BlockCopy(d, p, f.B, 0, 8); p += 8; }
            else throw new InvalidDataException("proto wire " + f.W);
            l.Add(f);
        }
        return l;
    }
    static ulong RV(byte[] d, ref int p) { ulong r = 0; int s = 0; while (true) { byte b = d[p++]; r |= (ulong)(b & 0x7f) << s; if ((b & 0x80) == 0) break; s += 7; } return r; }
    static void WV(Stream s, ulong v) { while (v >= 0x80) { s.WriteByte((byte)(v | 0x80)); v >>= 7; } s.WriteByte((byte)v); }
    static byte[] PWrite(List<PF> l)
    {
        var s = new MemoryStream();
        foreach (var f in l)
        {
            WV(s, (ulong)((f.F << 3) | f.W));
            if (f.W == 0) WV(s, f.V); else if (f.W == 2) { WV(s, (ulong)f.B.Length); s.Write(f.B, 0, f.B.Length); } else s.Write(f.B, 0, f.B.Length);
        }
        return s.ToArray();
    }
    static string PStr(PF f) { return Encoding.UTF8.GetString(f.B); }
    static PF PS(int field, string v) { return new PF { F = field, W = 2, B = Encoding.UTF8.GetBytes(v) }; }

    static byte[] PatchItemStr(byte[] item, string val)
    {
        var f = PParse(item);
        for (int i = 0; i < f.Count; i++)
            if (f[i].W == 2 && (f[i].F == 2 || f[i].F == 3)) f[i] = new PF { F = f[i].F, W = 2, B = PWrite(new List<PF> { PS(1, val) }) };
        return PWrite(f);
    }
    static byte[] PatchItemInt(byte[] item, int val)
    {
        var f = PParse(item);
        for (int i = 0; i < f.Count; i++)
            if (f[i].F == 7 && f[i].W == 2)
            {
                var pr = PParse(f[i].B);
                for (int k = 0; k < pr.Count; k++) if (pr[k].F == 6 || pr[k].F == 7) pr[k] = new PF { F = pr[k].F, W = 0, V = (ulong)(uint)val };
                f[i] = new PF { F = 7, W = 2, B = PWrite(pr) };
            }
        return PWrite(f);
    }
    static byte[] PatchAttr(byte[] attr, string el, string pkg, string label, string vn, int vc)
    {
        var f = PParse(attr); string name = ""; foreach (var x in f) if (x.F == 2 && x.W == 2) name = PStr(x);
        string sval = null; int ival = 0; bool isInt = false;
        if (el == "manifest" && name == "package") sval = pkg;
        else if (el == "manifest" && name == "versionName") sval = vn;
        else if (el == "manifest" && name == "versionCode") { isInt = true; ival = vc; sval = vc.ToString(); }
        else if (el == "application" && name == "label") sval = label;
        if (sval == null) return attr;
        for (int i = 0; i < f.Count; i++)
        {
            if (f[i].F == 3 && f[i].W == 2) f[i] = PS(3, sval);
            else if (f[i].F == 6 && f[i].W == 2) f[i] = new PF { F = 6, W = 2, B = isInt ? PatchItemInt(f[i].B, ival) : PatchItemStr(f[i].B, sval) };
        }
        return PWrite(f);
    }
    static byte[] PatchElement(byte[] el, string pkg, string label, string vn, int vc)
    {
        var f = PParse(el); string name = ""; foreach (var x in f) if (x.F == 3 && x.W == 2) name = PStr(x);
        for (int i = 0; i < f.Count; i++)
        {
            if (f[i].F == 4 && f[i].W == 2) f[i] = new PF { F = 4, W = 2, B = PatchAttr(f[i].B, name, pkg, label, vn, vc) };
            else if (f[i].F == 5 && f[i].W == 2) f[i] = new PF { F = 5, W = 2, B = PatchNode(f[i].B, pkg, label, vn, vc) };
        }
        return PWrite(f);
    }
    static byte[] PatchNode(byte[] node, string pkg, string label, string vn, int vc)
    {
        var f = PParse(node);
        for (int i = 0; i < f.Count; i++) if (f[i].F == 1 && f[i].W == 2) f[i] = new PF { F = 1, W = 2, B = PatchElement(f[i].B, pkg, label, vn, vc) };
        return PWrite(f);
    }
    public static byte[] PatchProtoManifest(byte[] m, string pkg, string label, string vn, int vc) { return PatchNode(m, pkg, label, vn, vc); }

    // ---------------------------------------------------------------- common edit
    static readonly int[] IconSizes = { 48, 72, 96, 144, 192 };
    static List<ZE> Edit(List<ZE> es, string prefix, string manifestPath, bool aab, AndroidOpts o)
    {
        var res = new List<ZE>();
        foreach (var e in es)
        {
            string n = e.Name; string rel = n.StartsWith(prefix) ? n.Substring(prefix.Length) : n;
            if (rel.StartsWith("assets/"))
            {
                string a = rel.Substring(7); bool drop = false;
                foreach (var p in o.RemovePrefixes) if (a == p || a.StartsWith(p)) drop = true;
                if (drop) continue;
            }
            if (!aab && o.Abis != null && rel.StartsWith("lib/"))
            {
                string abi = rel.Substring(4, rel.IndexOf('/', 4) - 4); if (!o.Abis.Contains(abi)) continue;
            }
            if (n.StartsWith("META-INF/")) continue;
            if (n == manifestPath)
            {
                var data = Unpack(e);
                data = aab ? PatchProtoManifest(data, o.Package, o.Name, o.VersionName, o.VersionCode) : PatchAxml(data, o.Package, o.Name, o.VersionName, o.VersionCode);
                res.Add(Make(n, data, false)); continue;
            }
            if (o.IconPng != null && rel.StartsWith("res/mipmap-") && rel.EndsWith("/ic_launcher.png"))
            {
                int sz = 192; string d = rel.Substring(11, rel.IndexOf('-', 11) - 11);
                sz = d == "mdpi" ? 48 : d == "hdpi" ? 72 : d == "xhdpi" ? 96 : d == "xxhdpi" ? 144 : 192;
                res.Add(Make(n, o.IconPng(sz), true)); continue;
            }
            // resources.arsc must stay stored
            res.Add(e);
        }
        foreach (var kv in o.Payload) res.Add(Make(prefix + "assets/" + kv.Key.Replace('\\', '/'), kv.Value, false));
        return res;
    }

    // ---------------------------------------------------------------- APK
    public static void BuildApk(string template, string outPath, AndroidOpts o, KeyPair key)
    {
        var es = Edit(ReadZip(File.ReadAllBytes(template)), "", "AndroidManifest.xml", false, o);
        // resources.arsc stored
        for (int i = 0; i < es.Count; i++) if (es[i].Name == "resources.arsc" && es[i].Method != 0) es[i] = Make("resources.arsc", Unpack(es[i]), true);
        File.WriteAllBytes(outPath, SignV2(WriteZip(es), key));
    }

    static byte[] Sha256(params byte[][] parts) { using (var h = SHA256.Create()) { foreach (var p in parts) h.TransformBlock(p, 0, p.Length, null, 0); h.TransformFinalBlock(new byte[0], 0, 0); return h.Hash; } }
    static byte[] LE32(int v) { return new byte[] { (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24) }; }
    static byte[] LE64(long v) { var b = new byte[8]; for (int i = 0; i < 8; i++) b[i] = (byte)(v >> (8 * i)); return b; }
    static byte[] Cat(params byte[][] a) { var m = new MemoryStream(); foreach (var x in a) m.Write(x, 0, x.Length); return m.ToArray(); }
    static byte[] LP(byte[] x) { return Cat(LE32(x.Length), x); }

    public static byte[] SignV2(byte[] zip, KeyPair cert)
    {
        int eocd = -1; for (int i = zip.Length - 22; i >= 0; i--) if (U32(zip, i) == 0x06054b50) { eocd = i; break; }
        int cdOff = (int)U32(zip, eocd + 16);
        var secs = new List<byte[]>();
        var s1 = new byte[cdOff]; Buffer.BlockCopy(zip, 0, s1, 0, cdOff);
        var s3 = new byte[eocd - cdOff]; Buffer.BlockCopy(zip, cdOff, s3, 0, s3.Length);
        var s4 = new byte[zip.Length - eocd]; Buffer.BlockCopy(zip, eocd, s4, 0, s4.Length);
        var chunks = new List<byte[]>(); const int CH = 1 << 20;
        foreach (var s in new[] { s1, s3, s4 })
            for (int p = 0; p < s.Length; p += CH)
            {
                int n = Math.Min(CH, s.Length - p); var c = new byte[n]; Buffer.BlockCopy(s, p, c, 0, n);
                chunks.Add(Sha256(new byte[] { 0xa5 }, LE32(n), c));
            }
        var all = new List<byte[]> { new byte[] { 0x5a }, LE32(chunks.Count) }; all.AddRange(chunks);
        byte[] top = Sha256(all.ToArray());
        byte[] der = cert.CertDer;
        byte[] digests = LP(LP(Cat(LE32(0x0103), LP(top))));
        byte[] certs = LP(LP(der));
        byte[] signedData = Cat(digests, certs, LE32(0));
        byte[] sig;
        sig = cert.Rsa.SignData(signedData, CryptoConfig.MapNameToOID("SHA256"));
        byte[] sigs = LP(LP(Cat(LE32(0x0103), LP(sig))));
        byte[] spki = cert.Spki;
        byte[] signer = Cat(LP(signedData), sigs, LP(spki));
        byte[] value = LP(LP(signer));
        byte[] pair = Cat(LE64(4 + value.Length), LE32(0x7109871a), value);
        long blockSize = pair.Length + 24;
        byte[] block = Cat(LE64(blockSize), pair, LE64(blockSize), Encoding.ASCII.GetBytes("APK Sig Block 42"));
        var outZ = Cat(s1, block, s3, s4);
        int newEocd = s1.Length + block.Length + s3.Length;
        uint newCd = (uint)(s1.Length + block.Length);
        outZ[newEocd + 16] = (byte)newCd; outZ[newEocd + 17] = (byte)(newCd >> 8); outZ[newEocd + 18] = (byte)(newCd >> 16); outZ[newEocd + 19] = (byte)(newCd >> 24);
        return outZ;
    }

    // ---------------------------------------------------------------- AAB
    public static void BuildAab(string template, string outPath, AndroidOpts o, KeyPair key)
    {
        var es = Edit(ReadZip(File.ReadAllBytes(template)), "base/", "base/manifest/AndroidManifest.xml", true, o);
        // jar signing
        var mf = new StringBuilder("Manifest-Version: 1.0\r\nCreated-By: Shubbak\r\n\r\n");
        var sections = new List<KeyValuePair<string, string>>();
        foreach (var e in es)
        {
            if (e.Name.EndsWith("/")) continue;
            string sec = Wrap("Name: " + e.Name) + "SHA-256-Digest: " + Convert.ToBase64String(Sha256(Unpack(e))) + "\r\n\r\n";
            mf.Append(sec); sections.Add(new KeyValuePair<string, string>(e.Name, sec));
        }
        byte[] mfb = Encoding.UTF8.GetBytes(mf.ToString());
        var sf = new StringBuilder("Signature-Version: 1.0\r\nCreated-By: Shubbak\r\nSHA-256-Digest-Manifest: " + Convert.ToBase64String(Sha256(mfb)) + "\r\n\r\n");
        foreach (var s in sections)
            sf.Append(Wrap("Name: " + s.Key) + "SHA-256-Digest: " + Convert.ToBase64String(Sha256(Encoding.UTF8.GetBytes(s.Value))) + "\r\n\r\n");
        byte[] sfb = Encoding.UTF8.GetBytes(sf.ToString());
        byte[] sigv = key.Rsa.SignData(sfb, CryptoConfig.MapNameToOID("SHA256"));
        byte[] sha = Seq(Oid("2.16.840.1.101.3.4.2.1"), Null);
        byte[] si = Seq(DIntV(1), Seq(key.IssuerDer, key.SerialDer), sha, Seq(Oid("1.2.840.113549.1.1.1"), Null), Tlv(0x04, sigv));
        byte[] rsa = Seq(Oid("1.2.840.113549.1.7.2"), Tlv(0xa0, Seq(DIntV(1), SetOf(sha), Seq(Oid("1.2.840.113549.1.7.1")), Tlv(0xa0, key.CertDer), SetOf(si))));
        var outEs = new List<ZE> { Make("META-INF/MANIFEST.MF", mfb, false), Make("META-INF/KEY.SF", sfb, false), Make("META-INF/KEY.RSA", rsa, false) };
        outEs.AddRange(es);
        File.WriteAllBytes(outPath, WriteZip(outEs));
    }

    static string Wrap(string line)
    {
        var b = Encoding.UTF8.GetBytes(line); if (b.Length <= 70) return line + "\r\n";
        var sb = new StringBuilder(); int pos = 0; bool first = true;
        while (pos < b.Length)
        {
            int n = Math.Min(first ? 70 : 69, b.Length - pos);
            while (pos + n < b.Length && (b[pos + n] & 0xC0) == 0x80) n--;      // never split a UTF-8 char
            sb.Append(first ? "" : " ").Append(Encoding.UTF8.GetString(b, pos, n)).Append("\r\n"); pos += n; first = false;
        }
        return sb.ToString();
    }
}
