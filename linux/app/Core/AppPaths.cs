using System;
using System.IO;
using System.Runtime.InteropServices;

// Where the app keeps downloaded runtimes. On Windows this is %APPDATA%; on Linux
// Environment.GetFolderPath can come back empty (no XDG config), which would put the
// cache in whatever directory the app happened to start from, so resolve it by hand.
internal static class AppPaths
{
    public static string Data
    {
        get
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (!string.IsNullOrEmpty(xdg) && Path.IsPathRooted(xdg)) return xdg;
            string home = Environment.GetEnvironmentVariable("HOME");
            if (string.IsNullOrEmpty(home)) home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (string.IsNullOrEmpty(home)) home = Path.GetTempPath();
            return Path.Combine(home, ".local", "share");
        }
    }
}
