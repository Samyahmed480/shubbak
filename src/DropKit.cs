using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// ---------------------------------------------------------------------------
// File drops on Windows, made to work in the cases where the default WinForms
// handling silently does nothing:
//
//  1) OLE drag/drop (DragEnter / DragOver / DragDrop). Works for a normal
//     non-elevated app. A child control only gets these when it has its own
//     AllowDrop = true, so every control is wired individually.
//  2) WM_DROPFILES + ChangeWindowMessageFilterEx. A program started "as
//     administrator" (or from an elevated shell) is at a higher integrity
//     level than Explorer, and UIPI blocks the OLE drop completely: the
//     window never sees DragEnter. Allowing WM_DROPFILES / WM_COPYDATA /
//     WM_COPYGLOBALDATA through the filter is the documented way to get the
//     drop anyway. This path is registered on the form and on each field.
//
// Both paths end in BuilderForm.RouteDrop(control, paths), so it does not
// matter which one fires. Every attempt is appended to %TEMP%\shubbak-drop.log
// so a user who still sees nothing can tell us whether the app saw the drag.
internal static class DropKit
{
    public const int WM_DROPFILES = 0x0233;
    private const int WM_COPYDATA = 0x004A;
    private const int WM_COPYGLOBALDATA = 0x0049;
    private const uint MSGFLT_ALLOW = 1;

    [DllImport("shell32.dll", SetLastError = true)]
    private static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder lpszFile, uint cch);

    [DllImport("shell32.dll")]
    private static extern void DragFinish(IntPtr hDrop);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, uint message, uint action, IntPtr changeFilterStruct);

    public static void AcceptFiles(IntPtr hwnd, bool on)
    {
        try { if (hwnd != IntPtr.Zero) DragAcceptFiles(hwnd, on); } catch { }
    }

    public static void AllowElevatedDrop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try { ChangeWindowMessageFilterEx(hwnd, WM_DROPFILES, MSGFLT_ALLOW, IntPtr.Zero); } catch { }
        try { ChangeWindowMessageFilterEx(hwnd, WM_COPYDATA, MSGFLT_ALLOW, IntPtr.Zero); } catch { }
        try { ChangeWindowMessageFilterEx(hwnd, WM_COPYGLOBALDATA, MSGFLT_ALLOW, IntPtr.Zero); } catch { }
    }

    public static void Finish(IntPtr hDrop) { try { DragFinish(hDrop); } catch { } }

    public static string[] ReadFiles(IntPtr hDrop)
    {
        List<string> list = new List<string>();
        try
        {
            uint n = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
            for (uint i = 0; i < n && i < 16; i++)
            {
                StringBuilder sb = new StringBuilder(4096);
                uint len = DragQueryFile(hDrop, i, sb, (uint)sb.Capacity);
                if (len > 0) list.Add(sb.ToString());
            }
        }
        catch { }
        return list.ToArray();
    }

    public static string LogPath
    {
        get { try { return Path.Combine(Path.GetTempPath(), "shubbak-drop.log"); } catch { return null; } }
    }

    public static void Log(string line)
    {
        try
        {
            string p = LogPath;
            if (p == null) return;
            File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + "\r\n", Encoding.UTF8);
        }
        catch { }
    }
}

// One window-message hook per control: catches the WM_DROPFILES fallback and
// reports it with the control it landed on.
internal sealed class DropSink : NativeWindow
{
    private readonly Control target;
    private readonly Action<Control, string[]> onDrop;
    private bool attached;

    public DropSink(Control c, Action<Control, string[]> onDrop)
    {
        target = c;
        this.onDrop = onDrop;
    }

    public void Attach()
    {
        try
        {
            if (target.IsHandleCreated) Hook();
            else target.HandleCreated += delegate { Hook(); };
        }
        catch { }
    }

    private void Hook()
    {
        try
        {
            if (attached) return;
            AssignHandle(target.Handle);
            attached = true;
            DropKit.AcceptFiles(target.Handle, true);
            DropKit.AllowElevatedDrop(target.Handle);
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == DropKit.WM_DROPFILES)
        {
            string[] files = null;
            try
            {
                files = DropKit.ReadFiles(m.WParam);
                DropKit.Log("WM_DROPFILES on " + target.GetType().Name + " -> " + files.Length + " item(s)");
            }
            catch (Exception ex) { DropKit.Log("WM_DROPFILES read failed: " + ex.Message); }
            DropKit.Finish(m.WParam);
            if (files != null && files.Length > 0)
            {
                try { onDrop(target, files); } catch (Exception ex) { DropKit.Log("drop handler failed: " + ex.Message); }
            }
            return;
        }
        base.WndProc(ref m);
    }
}

// Real placeholder text: a label painted on top of an empty field, in the field
// colour, that disappears the moment the field gets focus or content. It is not
// the field's Text, so a sample path can never end up in a build.
internal static class Placeholder
{
    public static void Attach(TextBox box, string text)
    {
        try
        {
            if (box == null || box.Parent == null || string.IsNullOrEmpty(text)) return;
            Label l = new Label();
            l.Text = text;
            l.Font = box.Font;
            l.ForeColor = Color.FromArgb(104, 128, 160);
            l.BackColor = box.BackColor;
            l.AutoSize = false;
            l.UseMnemonic = false;
            l.RightToLeft = box.RightToLeft;
            l.TextAlign = box.RightToLeft == RightToLeft.Yes ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
            l.Bounds = new Rectangle(box.Left + 3, box.Top + 1, Math.Max(10, box.Width - 8), Math.Max(10, box.Height - 2));
            l.Cursor = Cursors.IBeam;
            l.Tag = "placeholder";
            box.Parent.Controls.Add(l);
            l.BringToFront();

            EventHandler sync = delegate(object s, EventArgs ea)
            {
                try { l.Visible = box.Text.Length == 0; } catch { }
            };
            box.TextChanged += sync;
            box.Enter += delegate { try { l.Visible = false; } catch { } };
            box.Leave += sync;
            box.VisibleChanged += sync;
            l.Click += delegate { try { box.Focus(); } catch { } };
            l.MouseDown += delegate { try { box.Focus(); } catch { } };
            sync(null, EventArgs.Empty);
        }
        catch { }
    }
}

// A visible drop target: same look as a note bar, plus a dashed edge and a
// bright highlight while something is being dragged over it.
internal sealed class DropZone : Panel
{
    private readonly Font font;
    private readonly string caption;
    private bool hot;

    public DropZone(string text)
    {
        caption = text ?? "";
        font = new Font("Segoe UI", 8.5f);
        BackColor = Color.FromArgb(12, 34, 58);
        DoubleBuffered = true;
        AllowDrop = true;
        RightToLeft = RightToLeft.Yes;
    }

    public bool Hot
    {
        get { return hot; }
        set { if (hot != value) { hot = value; try { Invalidate(); } catch { } } }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        try
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = hot ? Color.FromArgb(46, 30, 12) : BackColor;
            using (GraphicsPath path = ImageLoader.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (SolidBrush b = new SolidBrush(fill))
                e.Graphics.FillPath(b, path);
            using (GraphicsPath path = ImageLoader.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (Pen p = new Pen(hot ? Theme.Orange : Color.FromArgb(44, 84, 128), hot ? 2f : 1f))
            {
                p.DashStyle = DashStyle.Dash;
                e.Graphics.DrawPath(p, path);
            }
            string text = hot ? "سيبها هنا" : caption;
            TextRenderer.DrawText(e.Graphics, text, font, new Rectangle(10, 0, Math.Max(10, Width - 20), Height),
                hot ? Theme.Orange : Theme.Muted,
                TextFormatFlags.RightToLeft | TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
        catch { }
        base.OnPaint(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && font != null) { try { font.Dispose(); } catch { } }
        base.Dispose(disposing);
    }
}

// The modern Explorer folder dialog (IFileOpenDialog with FOS_PICKFOLDERS).
// The old FolderBrowserDialog is the washed-out, cramped tree dialog; on a
// right-to-left form it also comes out mirrored. Fall back to it only if the
// COM dialog cannot be created or fails.
internal static class FolderPicker
{
    private const uint FOS_PICKFOLDERS = 0x00000020;
    private const uint FOS_FORCEFILESYSTEM = 0x00000040;
    private const uint FOS_PATHMUSTEXIST = 0x00000800;
    private const uint SIGDN_FILESYSPATH = 0x80058000;

    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialog
    {
        [PreserveSig] int Show(IntPtr hwndOwner);
        void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(IntPtr pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(out IShellItem ppsi);
        void GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
        void AddPlace(IShellItem psi, int fdap);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close([MarshalAs(UnmanagedType.Error)] int hr);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(IntPtr pFilter);
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdnName, out IntPtr ppszName);
        void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
        void Compare(IShellItem psi, uint hint, out int piOrder);
    }

    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    private class FileOpenDialogRcw { }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern IShellItem SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid);

    public static string Pick(IWin32Window owner, string title, string initialDir)
    {
        try
        {
            IFileDialog dlg = (IFileDialog)new FileOpenDialogRcw();
            uint opts;
            dlg.GetOptions(out opts);
            dlg.SetOptions(opts | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST);
            if (!string.IsNullOrEmpty(title)) dlg.SetTitle(title);
            if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir))
            {
                try
                {
                    Guid iid = typeof(IShellItem).GUID;
                    IShellItem item = SHCreateItemFromParsingName(initialDir, IntPtr.Zero, ref iid);
                    if (item != null) dlg.SetFolder(item);
                }
                catch { }
            }
            IntPtr hwnd = owner == null ? IntPtr.Zero : owner.Handle;
            if (dlg.Show(hwnd) != 0) return null;
            IShellItem res;
            dlg.GetResult(out res);
            if (res == null) return null;
            IntPtr name;
            res.GetDisplayName(SIGDN_FILESYSPATH, out name);
            if (name == IntPtr.Zero) return null;
            string path = Marshal.PtrToStringUni(name);
            Marshal.FreeCoTaskMem(name);
            return path;
        }
        catch (Exception ex)
        {
            DropKit.Log("IFileOpenDialog failed: " + ex.Message + " - using the old dialog");
        }
        try
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = title;
                d.ShowNewFolderButton = true;
                if (!string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir)) d.SelectedPath = initialDir;
                if (d.ShowDialog(owner) == DialogResult.OK) return d.SelectedPath;
            }
        }
        catch { }
        return null;
    }
}
