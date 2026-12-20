// شبّاك — قرار الترخيص على الجهاز | the device decision, on its own.
//
// Kept free of UI and WinForms so it can be exercised by a plain test program: the rule is
// what protects the product, so it must be testable without opening a window.
using System.Collections.Generic;

namespace Shubbak.Licence
{
    public static class Rule
    {
        // registered: the fingerprints the vendor wrote into the app (already normalised).
        // fingerprint: what this machine reports, "" when it could not be read.
        // Returns null when the machine may open the app, or a short reason when it may not.
        public static string Device(List<string> registered, string fingerprint)
        {
            if (registered == null || registered.Count == 0) return "nodevices";
            string mine = Shubbak.Hwid.Fingerprint.Normalize(fingerprint);
            // An unreadable machine is a mismatch, never a free pass: that is exactly what a
            // copied build or a virtual machine looks like.
            if (mine.Length == 0) return "device";
            foreach (string r in registered)
                if (Shubbak.Hwid.Fingerprint.Normalize(r) == mine) return null;
            return "device";
        }
    }
}
