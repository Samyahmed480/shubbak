using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

// Logo editor: zoom, pan and rotate the client's logo before building.
// The square canvas is exactly what becomes the app icon - what you see is what you get.
//
// v4 notes (crash fix): the editor owns a private 32bpp copy of the logo and
// never disposes it while painting. Every GDI+ call that can throw on a bad
// size, a bad rectangle or a disposed image is guarded, and a paint failure
// can no longer take the whole app down.
internal sealed class LogoEditorForm : Form
{
    private static readonly Color Brand = Color.FromArgb(41, 163, 255);
    private const int MinCanvas = 16;
    private const int MaxRender = 2048;

    private readonly Bitmap source;      // owned by this form, always 32bpp ARGB
    private readonly Canvas canvas;
    private readonly TrackBar zoomBar;
    private readonly Label zoomLabel;

    private float zoom = 1.0f;           // multiplier on top of the fit scale
    private PointF pan = PointF.Empty;   // offset in canvas pixels
    private int quarterTurns = 0;        // 0..3 clockwise rotations
    private Bitmap rotatedCache;
    private int rotatedCacheTurns = -1;

    public bool Accepted { get; private set; }

    public LogoEditorForm(Image logo)
    {
        if (logo == null) throw new ArgumentNullException("logo");
        source = ImageLoader.Normalize(logo, ImageLoader.MaxDimension);

        Text = "تعديل اللوجو";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(440, 560);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(5, 14, 27);
        Font = new Font("Segoe UI", 9.75f);
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;

        Label hint = new Label();
        hint.Text = "ظبط اللوجو: اسحب الصورة عشان تحركها، واستعمل المؤشر أو عجلة الماوس للتكبير والتصغير. المربع اللي ظاهر هو اللي هيبقى أيقونة البرنامج.";
        hint.Location = new Point(16, 12);
        hint.Size = new Size(408, 44);
        hint.ForeColor = Color.FromArgb(147, 169, 199);
        hint.BackColor = Color.Transparent;
        hint.RightToLeft = RightToLeft.Yes;

        canvas = new Canvas(this);
        canvas.Location = new Point(20, 64);
        canvas.Size = new Size(400, 400);
        canvas.BackColor = Color.FromArgb(11, 27, 49);

        zoomBar = new TrackBar();
        zoomBar.Location = new Point(20, 478);
        zoomBar.Size = new Size(300, 30);
        zoomBar.Minimum = 10;
        zoomBar.Maximum = 500;
        zoomBar.TickFrequency = 50;
        zoomBar.Value = 100;
        zoomBar.ValueChanged += delegate { SetZoom(zoomBar.Value / 100f); };

        zoomLabel = new Label();
        zoomLabel.Location = new Point(330, 482);
        zoomLabel.Size = new Size(90, 22);
        zoomLabel.Text = "100%";
        zoomLabel.TextAlign = ContentAlignment.MiddleLeft;
        zoomLabel.ForeColor = Color.FromArgb(242, 247, 255);
        zoomLabel.BackColor = Color.Transparent;
        zoomLabel.RightToLeft = RightToLeft.No;

        Button rotateButton = MakeButton("تدوير 90°", 20, 516, 90);
        rotateButton.Click += delegate { Rotate(); };

        Button fitButton = MakeButton("احتواء", 118, 516, 70);
        fitButton.Click += delegate { Fit(false); };

        Button fillButton = MakeButton("ملء المربع", 196, 516, 90);
        fillButton.Click += delegate { Fit(true); };

        Button okButton = MakeButton("تم", 294, 516, 60);
        okButton.BackColor = Brand;
        okButton.ForeColor = Color.FromArgb(4, 18, 31);
        okButton.FlatAppearance.BorderSize = 0;
        okButton.Click += delegate { Accepted = true; DialogResult = DialogResult.OK; Close(); };

        Button cancelButton = MakeButton("إلغاء", 362, 516, 58);
        cancelButton.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

        Controls.Add(hint);
        Controls.Add(canvas);
        Controls.Add(zoomBar);
        Controls.Add(zoomLabel);
        Controls.Add(rotateButton);
        Controls.Add(fitButton);
        Controls.Add(fillButton);
        Controls.Add(okButton);
        Controls.Add(cancelButton);

        Fit(false);
    }

    private Button MakeButton(string text, int x, int y, int w)
    {
        Button b = new Button();
        b.Text = text;
        b.Location = new Point(x, y);
        b.Size = new Size(w, 32);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = Color.FromArgb(36, 68, 105);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(16, 40, 66);
        b.BackColor = Color.FromArgb(13, 32, 56);
        b.ForeColor = Color.FromArgb(214, 231, 250);
        b.RightToLeft = RightToLeft.Yes;
        return b;
    }

    private void Rotate()
    {
        quarterTurns = (quarterTurns + 1) % 4;
        DropRotationCache();
        Fit(false);
    }

    // Never disposed by callers: returns the shared source or a cached rotation.
    private Image CurrentSource
    {
        get
        {
            if (quarterTurns == 0) return source;
            if (rotatedCache == null || rotatedCacheTurns != quarterTurns)
            {
                DropRotationCache();
                Bitmap rotated = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(rotated))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    if (quarterTurns == 1) g.TranslateTransform(source.Height, 0);
                    else if (quarterTurns == 2) g.TranslateTransform(source.Width, source.Height);
                    else if (quarterTurns == 3) g.TranslateTransform(0, source.Width);
                    g.RotateTransform(90f * quarterTurns);
                    g.DrawImage(source, 0, 0, source.Width, source.Height);
                }
                rotatedCache = rotated;
                rotatedCacheTurns = quarterTurns;
            }
            return rotatedCache;
        }
    }

    private void DropRotationCache()
    {
        if (rotatedCache != null)
        {
            Bitmap old = rotatedCache;
            rotatedCache = null;
            rotatedCacheTurns = -1;
            try { old.Dispose(); } catch { }
        }
    }

    private Size SourceSize
    {
        get
        {
            try
            {
                Image img = CurrentSource;
                if (img == null) return Size.Empty;
                return new Size(img.Width, img.Height);
            }
            catch
            {
                return Size.Empty;
            }
        }
    }

    // Fit = whole logo inside the square; Fill = logo covers the square (edges cropped).
    private void Fit(bool fill)
    {
        Size size = SourceSize;
        if (size.Width > 0 && size.Height > 0 && canvas.Width > 0 && canvas.Height > 0)
        {
            double fitScale = fill
                ? Math.Max((double)canvas.Width / size.Width, (double)canvas.Height / size.Height)
                : Math.Min((double)canvas.Width / size.Width, (double)canvas.Height / size.Height);
            double baseFit = Math.Min((double)canvas.Width / size.Width, (double)canvas.Height / size.Height);
            if (baseFit > 0 && !double.IsNaN(baseFit) && !double.IsInfinity(baseFit))
            {
                double z = fitScale / baseFit;
                if (!double.IsNaN(z) && !double.IsInfinity(z) && z > 0) zoom = (float)z;
            }
        }
        pan = PointF.Empty;

        int v = (int)Math.Round(zoom * 100.0);
        v = Math.Max(zoomBar.Minimum, Math.Min(zoomBar.Maximum, v));
        zoomBar.Value = v;
        zoomLabel.Text = v + "%";
        canvas.Invalidate();
    }

    private void SetZoom(float z)
    {
        if (float.IsNaN(z) || float.IsInfinity(z) || z <= 0) return;
        zoom = Math.Max(0.1f, Math.Min(5f, z));
        zoomLabel.Text = ((int)Math.Round(zoom * 100)) + "%";
        canvas.Invalidate();
    }

    internal void WheelZoom(int delta)
    {
        int v = zoomBar.Value + (delta > 0 ? 10 : -10);
        v = Math.Max(zoomBar.Minimum, Math.Min(zoomBar.Maximum, v));
        zoomBar.Value = v;
    }

    internal void AddPan(float dx, float dy)
    {
        if (float.IsNaN(dx) || float.IsNaN(dy) || float.IsInfinity(dx) || float.IsInfinity(dy)) return;
        pan = new PointF(pan.X + dx, pan.Y + dy);
        canvas.Invalidate();
    }

    // Where the image lands on the canvas with the current zoom and pan.
    // Returns RectangleF.Empty when it cannot be computed safely.
    private RectangleF ImageRect(int canvasW, int canvasH)
    {
        Size size = SourceSize;
        if (size.Width <= 0 || size.Height <= 0) return RectangleF.Empty;
        if (canvasW <= 0 || canvasH <= 0) return RectangleF.Empty;

        double baseFit = Math.Min((double)canvasW / size.Width, (double)canvasH / size.Height);
        if (double.IsNaN(baseFit) || double.IsInfinity(baseFit) || baseFit <= 0) return RectangleF.Empty;

        double scale = baseFit * zoom;
        float w = (float)(size.Width * scale);
        float h = (float)(size.Height * scale);
        float x = (canvasW - w) / 2f + pan.X;
        float y = (canvasH - h) / 2f + pan.Y;

        if (float.IsNaN(w) || float.IsNaN(h) || float.IsNaN(x) || float.IsNaN(y)) return RectangleF.Empty;
        if (float.IsInfinity(w) || float.IsInfinity(h) || float.IsInfinity(x) || float.IsInfinity(y)) return RectangleF.Empty;
        if (w < 0.5f || h < 0.5f) return RectangleF.Empty;
        return new RectangleF(x, y, w, h);
    }

    // Renders exactly what the canvas shows onto a transparent square of the given size.
    public Bitmap RenderSquare(int size)
    {
        if (size < 8) size = 8;
        if (size > MaxRender) size = MaxRender;

        Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        try
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(Color.Transparent);

                Image img = CurrentSource;
                int cw = Math.Max(MinCanvas, canvas.Width);
                int ch = Math.Max(MinCanvas, canvas.Height);
                RectangleF r = ImageRect(cw, ch);
                if (img != null && r.Width > 0 && r.Height > 0)
                {
                    float k = (float)size / cw;
                    RectangleF dst = new RectangleF(r.X * k, r.Y * k, r.Width * k, r.Height * k);
                    g.DrawImage(img, dst);
                }
            }
        }
        catch
        {
            // Never throw out of a render: a transparent square is a safe result.
        }
        return bmp;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        DropRotationCache();
        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DropRotationCache();
            try { source.Dispose(); } catch { }
        }
        base.Dispose(disposing);
    }

    private sealed class Canvas : Control
    {
        private readonly LogoEditorForm owner;
        private Point dragStart;
        private bool dragging;

        public Canvas(LogoEditorForm owner)
        {
            this.owner = owner;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            try
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // checkerboard so transparent areas are visible
                using (Brush a = new SolidBrush(Color.FromArgb(13, 30, 52)), b = new SolidBrush(Color.FromArgb(20, 42, 68)))
                {
                    int s = 20;
                    for (int y = 0; y < Height; y += s)
                        for (int x = 0; x < Width; x += s)
                            g.FillRectangle(((x / s + y / s) % 2 == 0) ? a : b, x, y, s, s);
                }

                // The image is owned by the form and is never disposed here.
                Image img = owner.CurrentSource;
                RectangleF r = owner.ImageRect(Width, Height);
                if (img != null && r.Width > 0 && r.Height > 0)
                {
                    g.DrawImage(img, r);
                }

                using (Pen p = new Pen(Brand, 2))
                {
                    g.DrawRectangle(p, 1, 1, Math.Max(0, Width - 3), Math.Max(0, Height - 3));
                }
            }
            catch
            {
                // A broken paint must never crash the editor: show a plain canvas instead.
                try
                {
                    g.ResetTransform();
                    g.Clear(Color.FromArgb(11, 27, 49));
                }
                catch { }
            }
            base.OnPaint(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                dragStart = e.Location;
                Cursor = Cursors.SizeAll;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                owner.AddPan(e.X - dragStart.X, e.Y - dragStart.Y);
                dragStart = e.Location;
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            Cursor = Cursors.Default;
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            owner.WheelZoom(e.Delta);
            base.OnMouseWheel(e);
        }
    }
}
