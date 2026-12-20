// Ubuntu side of the hardware fingerprint: the motherboard serial from sysfs and the
// serial of the disk that holds "/". Same parts and same hash as the Windows build, so
// `shubbak --hwid` prints an ID the app and the licence server understand.
using System;
using System.Diagnostics;
using System.IO;
using Shubbak.Hwid;

internal static class HwidLinux
{
    public static string[] Parts()
    {
        return new[] { BoardSerial(), DiskSerial() };
    }

    public static string Id()
    {
        try { return Fingerprint.FromParts(Parts()); } catch { return ""; }
    }

    static string ReadFirst(params string[] paths)
    {
        foreach (string p in paths)
        {
            try
            {
                if (!File.Exists(p)) continue;
                string v = File.ReadAllText(p).Trim();
                if (v.Length > 0) return v;
            }
            catch { }
        }
        return "";
    }

    static string BoardSerial()
    {
        return ReadFirst("/sys/class/dmi/id/board_serial", "/sys/devices/virtual/dmi/id/board_serial",
                         "/sys/class/dmi/id/product_serial", "/sys/devices/virtual/dmi/id/product_serial");
    }

    // sda3 -> sda, nvme0n1p2 -> nvme0n1, mmcblk0p1 -> mmcblk0
    static string ParentDisk(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        int i = name.Length;
        while (i > 0 && char.IsDigit(name[i - 1])) i--;
        if (i > 0 && i < name.Length && name[i - 1] == 'p' && name.StartsWith("nvme")) return name.Substring(0, i - 1);
        if (i > 0 && i < name.Length && name[i - 1] == 'p' && name.StartsWith("mmcblk")) return name.Substring(0, i - 1);
        return i > 0 ? name.Substring(0, i) : name;
    }

    static string DiskSerial()
    {
        string dev = "";
        try
        {
            foreach (string line in File.ReadAllLines("/proc/mounts"))
            {
                string[] f = line.Split(' ');
                if (f.Length > 1 && f[1] == "/") { dev = f[0]; break; }
            }
        }
        catch { }

        string name = Path.GetFileName(dev);
        foreach (string n in new[] { name, ParentDisk(name) })
        {
            if (string.IsNullOrEmpty(n)) continue;
            string s = ReadFirst(
                "/sys/class/block/" + n + "/device/serial",
                "/sys/block/" + n + "/device/serial",
                "/sys/class/block/" + n + "/serial",
                "/sys/block/" + n + "/serial");
            if (s.Length > 0) return s;
        }
        return LsblkSerial();
    }

    // Last resort for LVM / overlay roots where /proc/mounts names the device something
    // like /dev/root: ask lsblk which disk carries "/" and read its serial.
    static string LsblkSerial()
    {
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("/bin/lsblk", "-no SERIAL,MOUNTPOINTS")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false
            };
            using (Process p = Process.Start(psi))
            {
                if (p == null) return "";
                string line;
                while ((line = p.StandardOutput.ReadLine()) != null)
                {
                    string[] f = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length >= 2 && f[f.Length - 1] == "/") return f[0];
                }
            }
        }
        catch { }
        return "";
    }
}
