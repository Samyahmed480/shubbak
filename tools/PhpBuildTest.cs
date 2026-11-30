using System; using System.IO; using System.Diagnostics; using System.IO.Compression;
internal static class PhpBuildTest { static void Main(string[] a) {
  BundleSpec s = new BundleSpec(); s.Kind="php"; s.WwwDir=a[1]; s.PhpDir=a[2]; s.DbName="qr_attendance"; s.DbUser="qruser"; s.DbPass="p4ss"; s.RewriteConfig=true;
  string lv = Environment.GetEnvironmentVariable("SHB_LEVEL"); if (lv=="opt") BundleBuilder.Level=CompressionLevel.Optimal; else if (lv=="none") BundleBuilder.Level=CompressionLevel.NoCompression; else BundleBuilder.Level=CompressionLevel.Fastest;
  Stopwatch sw = Stopwatch.StartNew(); int calls=0; BundleBuilder.Progress = delegate(long d,long t){ calls++; };
  byte[] ico; using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(64,64)) ico = BuildCore.IcoFromImage(b);
  BundleBuilder.Build(File.ReadAllBytes(a[0]), s, "1", "t", ico, a[3], "logo", 1, null, delegate(string m){});
  Console.WriteLine("level=" + (lv??"fast") + " secs=" + sw.Elapsed.TotalSeconds.ToString("0.0") + " size=" + (new FileInfo(a[3]).Length/1048576) + "MB progress_calls=" + calls);
}}
