using System; using System.Drawing; using System.Reflection; using System.Windows.Forms;
internal static class UiShim {
  static object F(object o, string n){ return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).GetValue(o); }
  static void SetF(object o, string n, object v){ o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).SetValue(o, v); }
  [STAThread] static void Main(string[] a){
    Application.EnableVisualStyles();
    Assembly asm = Assembly.LoadFrom(a[0]);
    if (a[1].StartsWith("guide")) {
      Type bt = asm.GetType("BuilderForm"); string php = (string)bt.GetField("ServerPhp", BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static).GetRawConstantValue();
      Form g = (Form)Activator.CreateInstance(asm.GetType("ServerGuideForm"), new object[]{ php });
      g.GetType().GetMethod("ShowPage").Invoke(g, new object[]{ int.Parse(a[1].Substring(5)) });
      Application.Run(g); return;
    }
    Form f = (Form)Activator.CreateInstance(asm.GetType("BuilderForm"), true);
    string mode = a[1]; if (mode=="offline0") {}
    if (a[1] == "wizard") {
      int n = 0; Timer w = new Timer(); w.Interval = 4000;
      MethodInfo go = f.GetType().GetMethod("WizGo", BindingFlags.NonPublic|BindingFlags.Instance);
      w.Tick += delegate {
        try {
          if (n == 0) { Type kt = asm.GetType("BuilderForm").GetNestedType("AppKind", BindingFlags.NonPublic); SetF(f, "appKind", Enum.ToObject(kt, 2)); go.Invoke(f, new object[]{1}); }
          else if (n == 1) go.Invoke(f, new object[]{1});
          else if (n == 2) { ((Control)F(f,"folderBox")).Text = @"Z:\home\sandbox\site"; SetF(f, "currentLogo", new Bitmap(64,64)); go.Invoke(f, new object[]{1}); }
          else if (n < 7) go.Invoke(f, new object[]{1});
          else if (n == 7) go.Invoke(f, new object[]{-1});
        } catch (Exception e) { System.IO.File.WriteAllText("/tmp/shim_err.txt", e.ToString()); }
        n++;
      };
      w.Start();
    }
    if (a[1] == "err") { Timer e1 = new Timer(); e1.Interval = 3000; e1.Tick += delegate { e1.Stop(); try { f.GetType().GetMethod("ShowBuildError", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f, new object[]{ new NotSupportedException("Specified method is not supported.") }); } catch (Exception x) { System.IO.File.WriteAllText("/tmp/shim_err.txt", x.ToString()); } }; e1.Start(); }
    Timer t = new Timer(); t.Interval = 3000;
    t.Tick += delegate {
      t.Stop(); if (mode == "wizard" || mode == "err") return;
      try {
        Type kt = asm.GetType("BuilderForm").GetNestedType("AppKind", BindingFlags.NonPublic);
        SetF(f, "appKind", Enum.ToObject(kt, mode=="link"?0:mode.EndsWith("static")?1:2));
        ((Control)F(f,"folderBox")).Text = mode.EndsWith("static") ? @"Z:\home\sandbox\sts" : @"Z:\home\sandbox\site"; ((Control)F(f,"urlBox")).Text = "https://example.com/";
        ((Control)F(f,"phpDirBox")).Text = mode=="mariaw7" ? @"Z:\home\sandbox\php74" : @"Z:\home\sandbox\php";
        ((Control)F(f,"creditBox")).Text = "Test";
        if (mode=="ffstatic") ((CheckBox)F(f,"embedBrowser")).Checked = true;
        SetF(f, "currentLogo", new Bitmap(64,64));
        ((Control)F(f,"dbNameBox")).Text = "";
        if (mode!="link" && !mode.EndsWith("static")) ((CheckBox)F(f,"licEnable")).Checked = true;
        F(f,"licDaysBox").GetType().GetProperty("Value").SetValue(F(f,"licDaysBox"), (decimal)((mode=="offline0"||mode=="setup")?0:1), null);
        F(f,"licAfterKind").GetType().GetProperty("SelectedIndex").SetValue(F(f,"licAfterKind"), 2, null);
        ((Control)F(f,"licAfterMsg")).Text = "EXPIRED-MSG-TEST";
        if (mode == "server") { F(f,"licMode").GetType().GetProperty("SelectedIndex").SetValue(F(f,"licMode"), 1, null); ((Control)F(f,"licUrl")).Text = "http://127.0.0.1:8766/check.php"; F(f,"licDevBox").GetType().GetProperty("Value").SetValue(F(f,"licDevBox"), 2m, null); }
        if (mode == "setup") { F(f,"licOutKind").GetType().GetProperty("SelectedIndex").SetValue(F(f,"licOutKind"), 1, null); ((Control)F(f,"licSetupName")).Text = "MyApp"; }
        if (mode.StartsWith("maria")) { ((Control)F(f,"dbNameBox")).Text = "erp"; ((Control)F(f,"dbUserBox")).Text = "erpuser"; ((Control)F(f,"dbPassBox")).Text = "pw"; ((Control)F(f,"mariaDirBox")).Text = (mode=="mariaw7" ? @"Z:\home\sandbox\dbt\app104\maria" : @"Z:\home\sandbox\dbt\app\maria"); ((Control)F(f,"sqlBox")).Text = mode=="mariabad" ? @"Z:\home\sandbox\dbt\bad.sql" : (mode=="mariaq" || mode=="mariaw7") ? @"Z:\home\sandbox\dbt\q.sql" : mode=="mariap" ? @"Z:\home\sandbox\dbt\p.sql" : @"Z:\home\sandbox\dbt\good.sql"; }
        if (mode.StartsWith("shot")) { f.GetType().GetMethod("SetAppKind", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f, new object[]{ Enum.ToObject(kt, 2) }); ((Control)F(f,"folderBox")).Text = @"Z:\home\sandbox\site3"; f.GetType().GetMethod("AutoDetectFolder", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f, null); f.GetType().GetMethod("ShowSection", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f, new object[]{ int.Parse(mode.Substring(4)) }); return; }
        if (mode=="setupver") { ((Control)F(f,"versionBox")).Text = "3.7.2"; ((Control)F(f,"licDaysBox")).GetType().GetProperty("Value").SetValue(F(f,"licDaysBox"), 0m, null); F(f,"licOutKind").GetType().GetProperty("SelectedIndex").SetValue(F(f,"licOutKind"), 2, null); ((Control)F(f,"licSetupName")).Text = "VerApp"; }
        if (mode=="savesrv") { f.GetType().GetMethod("ShowSection", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f, new object[]{ 6 }); F(f,"licMode").GetType().GetProperty("SelectedIndex").SetValue(F(f,"licMode"), 1, null); System.Threading.Thread.Sleep(300); ((Button)F(f,"licSaveBtn")).PerformClick(); return; }
        if (mode=="progress") f.GetType().GetMethod("ShowSection", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f, new object[]{5});
        f.GetType().GetMethod("BuildExe", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f, new object[]{ F(f,"buildButton"), EventArgs.Empty });
      } catch (Exception e) { System.IO.File.WriteAllText("/tmp/shim_err.txt", e.ToString()); }
    };
    Timer t2 = new Timer(); t2.Interval = 5000; t2.Tick += delegate { try { System.IO.File.AppendAllText("/tmp/shim_status.txt", DateTime.Now.ToString("T") + " " + ((Control)F(f,"statusLabel")).Text + "\n"); } catch {} }; t2.Start();
    t.Start();
    Application.Run(f);
  }
}
