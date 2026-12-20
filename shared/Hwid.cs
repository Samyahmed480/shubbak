// شبّاك — بصمة الجهاز | Shubbak — hardware fingerprint.
//
// Compiled into BOTH builders (Windows src/ and Ubuntu linux/app/), into the generated
// app (BundleApp.exe) and into the standalone HWID tool, so the ID a customer reads
// with the tool is exactly the ID the app checks at startup.
//
// The parts are hardware only: the motherboard serial and the serial of the disk that
// holds the system. MachineGuid and the machine name are deliberately NOT used: they
// change when Windows is reinstalled on the same hardware, and the fingerprint has to
// survive that.
//
// No System.Drawing / Avalonia / WMI types here: each platform supplies its own parts.
using System;
using System.Security.Cryptography;
using System.Text;

namespace Shubbak.Hwid
{
    public static class Fingerprint
    {
        // 32 symbols, no 0/O/1/I, so a printed ID can be read back without guessing.
        public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        public const int BodyLength = 15;
        public const int Length = 16;          // 15 hash symbols + 1 checksum
        const string Prefix = "shubbak-hwid-v1";

        // What a vendor writes when it has no real serial number.
        // Compared after Clean(), so "To be filled by O.E.M." and "TOBEFILLEDBYOEM" match.
        static readonly string[] Junk =
        {
            "", "0", "00", "NONE", "NULL", "NA", "NONE SPECIFIED", "UNKNOWN", "DEFAULT STRING",
            "TOBEFILLEDBYOEM", "SYSTEMSERIALNUMBER", "NOTSPECIFIED", "NOTAPPLICABLE",
            "INVALID", "00000000", "0000000000", "0123456789", "123456789", "OEM",
            "XX", "SERIAL", "CHASSISSERIAL", "BASESERIAL", "DEFAULTSERIAL"
        };

        public static string Clean(string s)
        {
            if (s == null) return "";
            StringBuilder b = new StringBuilder(s.Length);
            foreach (char ch in s.Trim().ToUpperInvariant())
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) b.Append(ch);
            return b.ToString();
        }

        public static bool Usable(string s)
        {
            string c = Clean(s);
            if (c.Length < 4) return false;
            foreach (string j in Junk) if (c == Clean(j)) return false;
            bool anyDigit = false, anyLetter = false;
            foreach (char ch in c) { if (ch >= '0' && ch <= '9') anyDigit = true; else anyLetter = true; }
            return anyDigit || anyLetter;
        }

        // 15 hash symbols, or "" when the machine gave us no usable part at all.
        public static string Body(string[] parts)
        {
            StringBuilder raw = new StringBuilder(Prefix);
            int used = 0;
            if (parts != null)
                foreach (string p in parts)
                    if (Usable(p)) { raw.Append('|').Append(Clean(p)); used++; }
            if (used == 0) return "";
            byte[] digest;
            using (SHA256 sha = SHA256.Create())
                digest = sha.ComputeHash(Encoding.UTF8.GetBytes(raw.ToString()));
            StringBuilder body = new StringBuilder(BodyLength);
            for (int i = 0; i < BodyLength; i++) body.Append(Alphabet[digest[i] % 32]);
            return body.ToString();
        }

        public static string Check(string body)
        {
            if (body == null || body.Length != BodyLength) return "";
            int sum = 0;
            for (int i = 0; i < body.Length; i++) sum += (i + 1) * Alphabet.IndexOf(body[i]);
            return Alphabet[((sum % 32) + 32) % 32].ToString();
        }

        // ABCD-1234-EFGH-5678, or "" when the machine has no usable hardware serial.
        public static string FromParts(string[] parts)
        {
            string body = Body(parts);
            if (body.Length == 0) return "";
            return Format(body + Check(body));
        }

        public static string Format(string raw)
        {
            string s = Normalize(raw);
            if (s.Length != Length) return raw ?? "";
            return s.Substring(0, 4) + "-" + s.Substring(4, 4) + "-" + s.Substring(8, 4) + "-" + s.Substring(12, 4);
        }

        // Strips dashes/spaces and upper-cases; anything else is dropped.
        public static string Normalize(string id)
        {
            if (id == null) return "";
            StringBuilder b = new StringBuilder(id.Length);
            foreach (char ch in id.Trim().ToUpperInvariant())
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) b.Append(ch);
            return b.ToString();
        }

        // True when the text is a well-formed ID (right length, known symbols, checksum ok).
        public static bool Valid(string id)
        {
            string s = Normalize(id);
            if (s.Length != Length) return false;
            for (int i = 0; i < BodyLength; i++) if (Alphabet.IndexOf(s[i]) < 0) return false;
            return s.Substring(BodyLength) == Check(s.Substring(0, BodyLength));
        }
    }
}
