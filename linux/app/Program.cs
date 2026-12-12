using Avalonia;
namespace Shubbak {
  internal static class Program {
    [System.STAThread]
    public static void Main(string[] args) {
      if (args.Length > 0 && args[0] == "--cli") { System.Environment.Exit(Cli.Run(args)); return; }
      AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
  }
}
