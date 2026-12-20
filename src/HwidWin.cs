// Windows side of the hardware fingerprint: the motherboard serial and the serial of
// the physical disk that holds Windows. Both come from WMI, so nothing here needs the
// registry or the machine name.
using System;
using System.Management;
using Shubbak.Hwid;

internal static class HwidWin
{
    public static string[] Parts()
    {
        return new[] { BoardSerial(), DiskSerial() };
    }

    // "" when the machine gives us nothing usable; callers must treat that as unknown.
    public static string Id()
    {
        try { return Fingerprint.FromParts(Parts()); } catch { return ""; }
    }

    static string BoardSerial()
    {
        try
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BaseBoard"))
            using (ManagementObjectCollection rows = s.Get())
                foreach (ManagementBaseObject o in rows)
                {
                    string sn = o["SerialNumber"] as string;
                    if (Fingerprint.Usable(sn)) return sn;
                }
        }
        catch { }
        return "";
    }

    static string DiskSerial()
    {
        // 1) the physical disk Windows itself is installed on.
        try
        {
            string sys = Environment.GetEnvironmentVariable("SystemDrive");
            if (string.IsNullOrEmpty(sys)) sys = "C:";
            string partition = null;
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                "ASSOCIATORS OF {Win32_LogicalDisk.DeviceID='" + sys + "'} WHERE AssocClass=Win32_LogicalDiskToPartition"))
            using (ManagementObjectCollection rows = s.Get())
                foreach (ManagementBaseObject o in rows) { partition = o["DeviceID"] as string; break; }
            if (!string.IsNullOrEmpty(partition))
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "ASSOCIATORS OF {Win32_DiskPartition.DeviceID='" + partition + "'} WHERE AssocClass=Win32_DiskDriveToDiskPartition"))
                using (ManagementObjectCollection rows = s.Get())
                    foreach (ManagementBaseObject o in rows)
                    {
                        string sn = o["SerialNumber"] as string;
                        if (Fingerprint.Usable(sn)) return sn;
                    }
            }
        }
        catch { }

        // 2) any physical disk that reports a real serial.
        try
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_DiskDrive"))
            using (ManagementObjectCollection rows = s.Get())
                foreach (ManagementBaseObject o in rows)
                {
                    string sn = o["SerialNumber"] as string;
                    if (Fingerprint.Usable(sn)) return sn;
                }
        }
        catch { }
        return "";
    }
}
