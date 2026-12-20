// شبّاك — أداة بصمة الجهاز | Shubbak HWID tool.
//
// Prints the hardware fingerprint of the machine it runs on, in the same form the app
// checks against a licence. Send this EXE to a customer, they run it, they read you the
// four groups, and you put them in the subscription's Hardware ID field.
//
//   Shubbak-HWID.exe            -> ABCD-1234-EFGH-5678
//   Shubbak-HWID.exe --parts    -> the same ID plus the serials it came from
//   Shubbak-HWID.exe --copy     -> copies the ID to the clipboard
//
// Everything printed here is ASCII on purpose: the Windows console cannot render Arabic
// in its default code page, and a customer reading "????" is worse than plain English.
using System;
using System.Windows.Forms;
using Shubbak.Hwid;

internal static class HwidToolProgram
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 65001 first, so anything else written later (an exception message, a serial
        // that happens to be non-ASCII) is not mangled either.
        try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
        try { Console.InputEncoding = System.Text.Encoding.UTF8; } catch { }

        bool parts = false, copy = false;
        foreach (string a in args)
        {
            if (a == "--parts" || a == "/parts" || a == "-p") parts = true;
            if (a == "--copy" || a == "/copy" || a == "-c") copy = true;
        }

        string[] p = HwidWin.Parts();
        string id = Fingerprint.FromParts(p);

        if (id.Length == 0)
        {
            Console.WriteLine("Could not read a hardware fingerprint: no usable disk or motherboard serial.");
            Console.WriteLine("Run this on the customer's PC, not in a virtual machine or a stripped-down Windows.");
            if (args.Length == 0) { try { Console.ReadKey(true); } catch { } }
            return 2;
        }

        Console.WriteLine(id);
        if (parts)
        {
            Console.WriteLine();
            Console.WriteLine("Board : " + (p.Length > 0 && p[0].Length > 0 ? p[0] : "-"));
            Console.WriteLine("Disk  : " + (p.Length > 1 && p[1].Length > 0 ? p[1] : "-"));
        }
        if (copy)
        {
            try { Clipboard.SetText(id); Console.WriteLine(Environment.NewLine + "Copied to the clipboard."); }
            catch (Exception ex) { Console.WriteLine(Environment.NewLine + "Could not copy: " + ex.Message); }
        }
        if (args.Length == 0)
        {
            Console.WriteLine();
            Console.WriteLine("Send this number to the developer.");
            Console.WriteLine("Press any key to close.");
            try { Console.ReadKey(true); } catch { }
        }
        return 0;
    }
}
