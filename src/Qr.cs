using System;
using System.Collections.Generic;
using System.Text;

// Minimal QR Code encoder (byte mode, error correction level M, versions 1-10) for the LAN address window.
internal static class QrEnc
{
    private static readonly int[] EccPerBlock = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
    private static readonly int[] NumBlocks = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };

    private static int RawModules(int ver)
    {
        int r = (16 * ver + 128) * ver + 64;
        if (ver >= 2) { int na = ver / 7 + 2; r -= (25 * na - 10) * na - 55; if (ver >= 7) r -= 36; }
        return r;
    }

    private static int DataCodewords(int ver) { return RawModules(ver) / 8 - EccPerBlock[ver] * NumBlocks[ver]; }

    public static bool[,] Encode(string text)
    {
        byte[] data = Encoding.UTF8.GetBytes(text);
        int ver = 1;
        for (; ver <= 4; ver++)
        {
            int cap = DataCodewords(ver) * 8;
            int ccBits = ver <= 9 ? 8 : 16;
            if (4 + ccBits + data.Length * 8 <= cap) break;
        }
        if (ver > 4) throw new ArgumentException("text too long");
        int ccb = ver <= 9 ? 8 : 16;
        List<bool> bits = new List<bool>();
        Append(bits, 4, 4); Append(bits, data.Length, ccb);
        foreach (byte b in data) Append(bits, b, 8);
        int capBits = DataCodewords(ver) * 8;
        Append(bits, 0, Math.Min(4, capBits - bits.Count));
        while (bits.Count % 8 != 0) bits.Add(false);
        for (int pad = 0xEC; bits.Count < capBits; pad ^= 0xEC ^ 0x11) Append(bits, pad, 8);
        byte[] dc = new byte[bits.Count / 8];
        for (int i = 0; i < bits.Count; i++) if (bits[i]) dc[i >> 3] |= (byte)(1 << (7 - (i & 7)));
        byte[] all = AddEccAndInterleave(dc, ver);
        int size = ver * 4 + 17;
        bool[,] mod = new bool[size, size]; bool[,] fn = new bool[size, size];
        DrawFunction(mod, fn, ver, size);
        DrawCodewords(mod, fn, all, size);
        int best = 0; int bestPen = int.MaxValue;
        for (int m = 0; m < 8; m++)
        {
            ApplyMask(mod, fn, m, size); DrawFormat(mod, fn, m, size);
            int pen = Penalty(mod, size);
            if (pen < bestPen) { bestPen = pen; best = m; }
            ApplyMask(mod, fn, m, size);
        }
        ApplyMask(mod, fn, best, size); DrawFormat(mod, fn, best, size);
        return mod;
    }

    private static void Append(List<bool> b, int val, int len) { for (int i = len - 1; i >= 0; i--) b.Add(((val >> i) & 1) != 0); }

    private static byte[] AddEccAndInterleave(byte[] data, int ver)
    {
        int nb = NumBlocks[ver], eb = EccPerBlock[ver], raw = RawModules(ver) / 8;
        int shortBlocks = nb - raw % nb, shortLen = raw / nb - eb;
        byte[] gen = RsGen(eb);
        List<byte[]> blocks = new List<byte[]>(); List<byte[]> eccs = new List<byte[]>();
        int k = 0;
        for (int i = 0; i < nb; i++)
        {
            int len = shortLen + (i < shortBlocks ? 0 : 1);
            byte[] d = new byte[len]; Array.Copy(data, k, d, 0, len); k += len;
            blocks.Add(d); eccs.Add(RsRem(d, gen));
        }
        List<byte> res = new List<byte>();
        for (int i = 0; i < shortLen + 1; i++)
            for (int j = 0; j < nb; j++) if (i < blocks[j].Length) res.Add(blocks[j][i]);
        for (int i = 0; i < eb; i++) for (int j = 0; j < nb; j++) res.Add(eccs[j][i]);
        return res.ToArray();
    }

    private static int GfMul(int x, int y) { int z = 0; for (int i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >> 7) * 0x11D); z ^= ((y >> i) & 1) * x; } return z; }

    private static byte[] RsGen(int deg)
    {
        byte[] r = new byte[deg]; r[deg - 1] = 1; int root = 1;
        for (int i = 0; i < deg; i++)
        {
            for (int j = 0; j < deg; j++) { r[j] = (byte)GfMul(r[j], root); if (j + 1 < deg) r[j] ^= r[j + 1]; }
            root = GfMul(root, 2);
        }
        return r;
    }

    private static byte[] RsRem(byte[] data, byte[] gen)
    {
        byte[] r = new byte[gen.Length];
        foreach (byte b in data)
        {
            int f = b ^ r[0];
            Array.Copy(r, 1, r, 0, r.Length - 1); r[r.Length - 1] = 0;
            for (int i = 0; i < r.Length; i++) r[i] ^= (byte)GfMul(gen[i], f);
        }
        return r;
    }

    private static void Set(bool[,] mod, bool[,] fn, int x, int y, bool v) { mod[y, x] = v; fn[y, x] = true; }

    private static void DrawFunction(bool[,] mod, bool[,] fn, int ver, int size)
    {
        for (int i = 0; i < size; i++) { Set(mod, fn, 6, i, i % 2 == 0); Set(mod, fn, i, 6, i % 2 == 0); }
        DrawFinder(mod, fn, 3, 3, size); DrawFinder(mod, fn, size - 4, 3, size); DrawFinder(mod, fn, 3, size - 4, size);
        int[] ap = AlignPos(ver, size); int n = ap.Length;
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++)
            if (!((i == 0 && j == 0) || (i == 0 && j == n - 1) || (i == n - 1 && j == 0))) DrawAlign(mod, fn, ap[i], ap[j]);
        DrawFormat(mod, fn, 0, size);
        if (ver >= 7)
        {
            int rem = ver;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int v = ver << 12 | rem;
            for (int i = 0; i < 18; i++) { bool bit = ((v >> i) & 1) != 0; int a = size - 11 + i % 3, b = i / 3; Set(mod, fn, a, b, bit); Set(mod, fn, b, a, bit); }
        }
    }

    private static int[] AlignPos(int ver, int size)
    {
        if (ver == 1) return new int[0];
        int n = ver / 7 + 2; int step = (ver * 8 + n * 3 + 5) / (n * 4 - 4) * 2;
        int[] r = new int[n]; r[0] = 6;
        for (int i = n - 1, pos = size - 7; i >= 1; i--, pos -= step) r[i] = pos;
        return r;
    }

    private static void DrawFinder(bool[,] mod, bool[,] fn, int cx, int cy, int size)
    {
        for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++)
        {
            int dist = Math.Max(Math.Abs(dx), Math.Abs(dy)); int x = cx + dx, y = cy + dy;
            if (x >= 0 && x < size && y >= 0 && y < size) Set(mod, fn, x, y, dist != 2 && dist != 4);
        }
    }

    private static void DrawAlign(bool[,] mod, bool[,] fn, int cx, int cy)
    {
        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) Set(mod, fn, cx + dx, cy + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
    }

    private static void DrawFormat(bool[,] mod, bool[,] fn, int mask, int size)
    {
        int data = 0 << 3 | mask; // level M = 0
        int rem = data;
        for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int bits = (data << 10 | rem) ^ 0x5412;
        for (int i = 0; i <= 5; i++) Set(mod, fn, 8, i, ((bits >> i) & 1) != 0);
        Set(mod, fn, 8, 7, ((bits >> 6) & 1) != 0); Set(mod, fn, 8, 8, ((bits >> 7) & 1) != 0); Set(mod, fn, 7, 8, ((bits >> 8) & 1) != 0);
        for (int i = 9; i < 15; i++) Set(mod, fn, 14 - i, 8, ((bits >> i) & 1) != 0);
        for (int i = 0; i < 8; i++) Set(mod, fn, size - 1 - i, 8, ((bits >> i) & 1) != 0);
        for (int i = 8; i < 15; i++) Set(mod, fn, 8, size - 15 + i, ((bits >> i) & 1) != 0);
        Set(mod, fn, 8, size - 8, true);
    }

    private static void DrawCodewords(bool[,] mod, bool[,] fn, byte[] data, int size)
    {
        int i = 0;
        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < size; vert++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j; bool up = ((right + 1) & 2) == 0; int y = up ? size - 1 - vert : vert;
                    if (!fn[y, x] && i < data.Length * 8) { mod[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0; i++; }
                }
        }
    }

    private static void ApplyMask(bool[,] mod, bool[,] fn, int m, int size)
    {
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            bool inv;
            switch (m)
            {
                case 0: inv = (x + y) % 2 == 0; break;
                case 1: inv = y % 2 == 0; break;
                case 2: inv = x % 3 == 0; break;
                case 3: inv = (x + y) % 3 == 0; break;
                case 4: inv = (x / 3 + y / 2) % 2 == 0; break;
                case 5: inv = x * y % 2 + x * y % 3 == 0; break;
                case 6: inv = (x * y % 2 + x * y % 3) % 2 == 0; break;
                default: inv = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
            }
            if (!fn[y, x] && inv) mod[y, x] = !mod[y, x];
        }
    }

    private static int Penalty(bool[,] mod, int size)
    {
        int res = 0;
        for (int pass = 0; pass < 2; pass++)
            for (int a = 0; a < size; a++)
            {
                int run = 1;
                for (int b = 1; b < size; b++)
                {
                    bool cur = pass == 0 ? mod[a, b] : mod[b, a], prev = pass == 0 ? mod[a, b - 1] : mod[b - 1, a];
                    if (cur == prev) { run++; if (run == 5) res += 3; else if (run > 5) res++; } else run = 1;
                }
            }
        for (int y = 0; y < size - 1; y++) for (int x = 0; x < size - 1; x++)
            if (mod[y, x] == mod[y, x + 1] && mod[y, x] == mod[y + 1, x] && mod[y, x] == mod[y + 1, x + 1]) res += 3;
        int dark = 0; foreach (bool b in mod) if (b) dark++;
        int total = size * size; int k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
        return res + Math.Max(k, 0) * 10;
    }
}
