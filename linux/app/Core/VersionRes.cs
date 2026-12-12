using System;

// Keeps the same entry point the builder already calls. On Windows this used
// BeginUpdateResource; here the version block is written into the PE's resource
// section by PeRes, which works the same on Linux.
internal static class VersionRes
{
    public static string LastReport = "";

    public static string NextVersion()
    {
        try
        {
            DateTime now = DateTime.Now;
            int build = (int)(now.Date - new DateTime(2026, 1, 1)).TotalDays;
            int rev = (now.Hour * 3600 + now.Minute * 60 + now.Second) / 2;
            return "1.0." + build + "." + rev;
        }
        catch { return "1.0.0.1"; }
    }

    public static void Apply(string exePath, string desc, string product, string company, string copyright,
        string originalName, string version)
    {
        try
        {
            PeRes.ApplyVersion(exePath, new VersionInfo
            {
                Description = desc,
                Product = product,
                Company = company,
                Copyright = copyright,
                OriginalName = originalName,
                Version = version
            });
            LastReport = "written: " + version + " (" + product + ")";
        }
        catch (Exception ex)
        {
            LastReport = "failed: " + ex.Message;
            throw;
        }
    }
}
