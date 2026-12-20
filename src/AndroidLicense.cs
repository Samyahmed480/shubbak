using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

// Builds the licence block the Android app reads before it opens anything, plus the welcome
// card's QR image. Written into assets/ when the APK is packed, so the phone gets exactly the
// same words and the same rules the vendor set on step 6.
internal static class AndroidLicense
{
    internal sealed class Block
    {
        public string Mode = "sub";            // sub | trial
        public int Days = 14;                  // trial only
        public List<string> Hwids = new List<string>();
        public string DevName = "";
        public string DevPhone = "";
        public string Wa = "";                 // digits only, international
        public string WaMsg = "";
        public string DeniedText = "هذا البرنامج غير مخصص لهذا الجهاز.";
        public string WelcomeTitle = "مرحباً في النسخة التجريبية";
        public string WelcomeText = "";
        public int WelcomeSecs = 5;
        public string WelcomeMode = "once";    // once | always
        public string VideoUrl = "";           // QR image is generated from this
        public string EndTitle = "انتهت الفترة التجريبية";
        public string EndText = "";
    }

    static string J(string s)
    {
        if (s == null) return "";
        StringBuilder b = new StringBuilder();
        foreach (char c in s)
        {
            if (c == '"' || c == '\\') b.Append('\\').Append(c);
            else if (c == '\r') { }
            else if (c == '\n') b.Append("\\n");
            else if (c < ' ') b.Append(' ');
            else b.Append(c);
        }
        return b.ToString();
    }

    internal static byte[] Json(Block b)
    {
        StringBuilder s = new StringBuilder();
        s.Append("{\n");
        s.Append("  \"mode\": \"" + J(b.Mode) + "\",\n");
        s.Append("  \"days\": " + Math.Max(1, b.Days) + ",\n");
        s.Append("  \"hwids\": [");
        for (int i = 0; i < b.Hwids.Count; i++)
        {
            if (i > 0) s.Append(", ");
            s.Append("\"" + J(b.Hwids[i]) + "\"");
        }
        s.Append("],\n");
        s.Append("  \"devname\": \"" + J(b.DevName) + "\",\n");
        s.Append("  \"devphone\": \"" + J(b.DevPhone) + "\",\n");
        s.Append("  \"wa\": \"" + J(b.Wa) + "\",\n");
        s.Append("  \"wamsg\": \"" + J(b.WaMsg) + "\",\n");
        s.Append("  \"deniedtext\": \"" + J(b.DeniedText) + "\",\n");
        s.Append("  \"welcometitle\": \"" + J(b.WelcomeTitle) + "\",\n");
        s.Append("  \"welcometext\": \"" + J(b.WelcomeText) + "\",\n");
        s.Append("  \"welcomesecs\": " + Math.Max(1, b.WelcomeSecs) + ",\n");
        s.Append("  \"welcomemode\": \"" + J(b.WelcomeMode) + "\",\n");
        s.Append("  \"endtitle\": \"" + J(b.EndTitle) + "\",\n");
        s.Append("  \"endtext\": \"" + J(b.EndText) + "\",\n");
        s.Append("  \"qr\": " + (b.VideoUrl != null && b.VideoUrl.Trim().Length > 0 ? "\"welcome-qr.png\"" : "\"\"") + "\n");
        s.Append("}\n");
        return new UTF8Encoding(false).GetBytes(s.ToString());
    }

    // The demo-video QR, drawn with the same encoder the desktop tool uses.
    internal static byte[] QrPng(string url)
    {
        if (url == null || url.Trim().Length == 0) return null;
        try
        {
            bool[,] m = QrEnc.Encode(url.Trim());
            int n = m.GetLength(0), quiet = 4, total = n + quiet * 2, scale = 8, px = total * scale;
            using (Bitmap bmp = new Bitmap(px, px))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    using (SolidBrush dark = new SolidBrush(Color.FromArgb(6, 18, 32)))
                        for (int y = 0; y < n; y++)
                            for (int x = 0; x < n; x++)
                                if (m[y, x]) g.FillRectangle(dark, (x + quiet) * scale, (y + quiet) * scale, scale, scale);
                }
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    return ms.ToArray();
                }
            }
        }
        catch { return null; }
    }
}
