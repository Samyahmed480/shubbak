using System; using System.IO;
internal static class CfgTest { static void Main(string[] a) {
  ConfigRewriter rw = new ConfigRewriter("qr_attendance", "qruser", "p4ss");
  string root = a[0];
  foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) {
    string rel = f.Substring(root.Length).TrimStart('/','\\');
    byte[] nb = rw.Process(rel, File.ReadAllBytes(f));
    Console.WriteLine("=== " + rel + (nb == null ? "  (unchanged)" : "  (CHANGED)"));
    if (nb != null) Console.WriteLine(System.Text.Encoding.UTF8.GetString(nb));
  }
  Console.WriteLine("--- changes"); foreach (string c in rw.Changes) Console.WriteLine(c);
}}
