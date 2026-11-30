using System; using System.Collections.Generic;
public static class T { public static int Main(string[] a) {
 // kind folder-or-url template out pkg name [abis]
 var j = new AndroidJob { Kind = a[0], TemplateDir = a[2], OutDir = a[3], Package = a[4], Name = a[5] };
 if (a[0] == "link") j.Url = a[1]; else j.Folder = a[1];
 if (a.Length > 6) j.Abis = new List<string>(a[6].Split(','));
 try { AndroidBuilder.Run(j, Console.WriteLine); } catch (Exception e) { Console.WriteLine("ERR " + e); return 1; }
 Console.WriteLine("OK " + j.ApkPath + " " + j.AabPath + " db=" + j.DbUsed + " sql=" + j.SqlUsed); foreach (var n in j.Notes) Console.WriteLine("NOTE " + n); return 0; } }
