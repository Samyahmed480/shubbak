using System;
using System.IO;

// Headless mode, used for testing the build pipeline without the window.
//   shubbak --cli exe --input <folder|url> --out <file.exe> [--name NAME] [--phone PHONE] [--kind link|static|php]
internal static class Cli
{
    public static int Run(string[] args)
    {
        // Hardware fingerprint, same algorithm as the Windows build and the HWID tool.
        //   shubbak --hwid [--parts]
        if (Array.IndexOf(args, "--hwid") >= 0 || Array.IndexOf(args, "hwid") >= 0)
        {
            // Same ASCII-only output as Shubbak-HWID.exe, so the two tools read the same
            // on screen and in a screenshot.
            try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }
            string id = HwidLinux.Id();
            if (id.Length == 0)
            {
                Console.Error.WriteLine("Could not read a hardware fingerprint: no usable disk or motherboard serial.");
                return 2;
            }
            Console.WriteLine(id);
            if (Array.IndexOf(args, "--parts") > 0)
            {
                string[] p = HwidLinux.Parts();
                Console.WriteLine();
                Console.WriteLine("Board : " + (p[0].Length > 0 ? p[0] : "-"));
                Console.WriteLine("Disk  : " + (p[1].Length > 0 ? p[1] : "-"));
            }
            Console.WriteLine();
            Console.WriteLine("Send this number to the developer.");
            return 0;
        }
        string input = null, output = null, kind = null, name = null, phone = "", dbn = null, dbu = null, dbp = null;
        for (int i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--cli": break;
                case "exe": break;
                case "ico": break;
                case "--input": input = args[++i]; break;
                case "--out": output = args[++i]; break;
                case "--kind": kind = args[++i]; break;
                case "--name": name = args[++i]; break;
                case "--phone": phone = args[++i]; break;
                case "--dbname": dbn = args[++i]; break;
                case "--dbuser": dbu = args[++i]; break;
                case "--dbpass": dbp = args[++i]; break;
                default: Console.Error.WriteLine("unknown arg " + args[i]); return 2;
            }
        }
        if (input == null || output == null) { Console.Error.WriteLine("need --input and --out"); return 2; }
        if (args.Length > 1 && args[1] == "ico") { byte[] b = IcoTools.FromFile(input); File.WriteAllBytes(output, b); Console.WriteLine("OK ico " + b.Length); return 0; }
        Action<string> log = m => Console.WriteLine(m);
        try
        {
            if (kind == null) kind = File.Exists(input) ? "link" : "static";
            byte[] ico = IcoTools.FromFile(Embedded("shubbak.ico", null) != null ? DumpIco() : null);
            if (kind == "link")
            {
                byte[] stub = Embedded("SiteApp.exe", null);
                BuildCore.Generate(stub, input, phone, name ?? "Test", ico, output, "logo", 3, "", null, new Uri(input).Host);
            }
            else
            {
                BundleSpec s = new BundleSpec();
                s.Kind = kind;
                s.WwwDir = input;
                s.DbName = dbn ?? "app"; s.DbUser = dbu ?? "root"; s.DbPass = dbp ?? "";
                s.RewriteConfig = kind == "php";
                if (kind == "php")
                {
                    try { string[] sq = Directory.GetFiles(input, "*.sql"); if (sq.Length > 0) s.SqlFile = sq[0]; } catch { }
                    s.PhpDir = Runtimes.EnsurePhp("8.2.36", null, log);
                    if (!string.IsNullOrEmpty(s.SqlFile)) s.MariaDir = Runtimes.EnsureMaria(null, log);
                    s.CaFile = Runtimes.EnsureCa(log);
                }
                BundleBuilder.Progress = (d, t) => { };
                BundleBuilder.Build(Embedded("BundleApp.exe", null), s, phone, name ?? "Test", ico, output, "logo", 3, null, log);
            }
            Console.WriteLine("OK " + output + " " + new FileInfo(output).Length + " bytes");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL " + ex);
            return 1;
        }
    }

    private static string DumpIco()
    {
        string p = Path.Combine(Path.GetTempPath(), "shubbak-default.ico");
        File.WriteAllBytes(p, Embedded("shubbak.ico", null));
        return p;
    }

    private static byte[] Embedded(string name, string _)
    {
        using (Stream s = typeof(Cli).Assembly.GetManifestResourceStream(name))
        {
            if (s == null) throw new IOException("missing resource " + name);
            using (MemoryStream ms = new MemoryStream()) { s.CopyTo(ms); return ms.ToArray(); }
        }
    }
}
