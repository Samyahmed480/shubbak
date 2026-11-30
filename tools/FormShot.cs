using System; using System.Drawing; using System.Windows.Forms;
public static class T { [STAThread] public static int Main(string[] a) {
 Application.EnableVisualStyles();
 var j = new AndroidJob { Kind = "php" };
 var f = new AndroidForm(j, true, "نظام الإنتاج", "1.0.0"); f.Show(); Application.DoEvents();
 var bm = new Bitmap(f.ClientSize.Width, f.ClientSize.Height); f.DrawToBitmap(bm, new Rectangle(0, 0, bm.Width, bm.Height)); bm.Save(a[0]); return 0; } }
