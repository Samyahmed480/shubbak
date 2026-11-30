using System; using System.Runtime.InteropServices; using System.Text;
class P{
 [DllImport("version.dll",CharSet=CharSet.Unicode)] static extern int GetFileVersionInfoSize(string f,out int h);
 [DllImport("version.dll",CharSet=CharSet.Unicode)] static extern bool GetFileVersionInfo(string f,int h,int len,byte[] d);
 [DllImport("version.dll",CharSet=CharSet.Unicode)] static extern bool VerQueryValue(byte[] b,string sub,out IntPtr p,out int len);
 static void Main(string[] a){
  int h; int n=GetFileVersionInfoSize(a[0],out h); Console.WriteLine("size="+n);
  if(n<=0)return; byte[] d=new byte[n]; GetFileVersionInfo(a[0],0,n,d);
  IntPtr p; int l;
  if(VerQueryValue(d,"\\VarFileInfo\\Translation",out p,out l)){ int t=Marshal.ReadInt32(p); Console.WriteLine("translation="+(t&0xFFFF).ToString("X4")+(((t>>16)&0xFFFF)).ToString("X4"));}
  foreach(string k in new[]{"FileDescription","FileVersion","ProductName","ProductVersion","OriginalFilename","CompanyName","LegalCopyright"})
   if(VerQueryValue(d,"\\StringFileInfo\\040904B0\\"+k,out p,out l)) Console.WriteLine(k+"="+Marshal.PtrToStringUni(p)+" (len "+l+")"); else Console.WriteLine(k+" MISSING");
  if(VerQueryValue(d,"\\",out p,out l)){ uint ms=(uint)Marshal.ReadInt32(p,8), ls=(uint)Marshal.ReadInt32(p,12); Console.WriteLine("fixed="+(ms>>16)+"."+(ms&0xFFFF)+"."+(ls>>16)+"."+(ls&0xFFFF)); }
 }}
