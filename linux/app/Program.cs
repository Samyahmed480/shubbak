using Avalonia;
namespace Shubbak {
  internal static class Program {
    // Same test switches the Windows build has: open a given step (and a given
    // project kind) straight away, used for screenshots and UI checks.
    internal static int StartSection = 1;
    internal static int StartKind = 0;
    internal static bool Demo = false;
    // shubbak --hwid-gui : the Linux twin of the Shubbak-HWID window (review/screenshots).
    internal static bool HwidGui = false;

    [System.STAThread]
    public static void Main(string[] args) {
      if (args.Length > 0 && (args[0] == "--cli" || args[0] == "--hwid" || args[0] == "hwid"))
      {
        // --hwid needs no display: it only reads sysfs and prints the fingerprint.
        System.Environment.Exit(Cli.Run(args));
        return;
      }
      for (int i = 0; i < args.Length; i++) {
        string a = args[i] ?? "";
        int v;
        if (a.StartsWith("--section=") && int.TryParse(a.Substring(10), out v) && v >= 1 && v <= 8) StartSection = v;
        if (a.StartsWith("--kind=") && int.TryParse(a.Substring(7), out v) && v >= 0 && v <= 2) StartKind = v;
        if (a == "--demo") Demo = true;
        if (a == "--hwid-gui") HwidGui = true;
      }
      AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
  }
}
