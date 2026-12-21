using System.Drawing.Drawing2D;

namespace VictusCtl.UI;

// shortcut: not visible over exclusive-fullscreen games (only borderless/windowed); a DirectX hook would be needed for that.
public static class Osd
{
    static OsdForm? _form;

    // Must be called on the UI thread.
    public static void Show(string title, string? subtitle) => (_form ??= new OsdForm()).Display(title, subtitle);

    sealed class OsdForm : Form
    {
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOOLWINDOW = 0x80;
        readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
        DateTime _start;
        string _title = "", _sub = "";

        public OsdForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = ColorTranslator.FromHtml("#0b1530");
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            _timer.Tick += (_, _) => Tick();
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public void Display(string title, string? sub)
        {
            _title = title;
            _sub = sub ?? "";
            float s = DeviceDpi / 96f;
            Size = new Size((int)(420 * s), (int)(_sub.Length > 0 ? 130 * s : 90 * s));
            using (var path = RoundRect(new Rectangle(Point.Empty, Size), (int)(18 * s)))
                Region = new Region(path);
            var wa = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - (int)(120 * s));
            Opacity = 0.9;
            _start = DateTime.UtcNow;
            Invalidate();
            if (!Visible) Show();
            _timer.Start();
        }

        void Tick()
        {
            var t = (DateTime.UtcNow - _start).TotalSeconds;
            if (t < 1.5) return;
            if (t >= 1.8) { _timer.Stop(); Hide(); return; }
            Opacity = 0.9 * (1.8 - t) / 0.3;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            float s = DeviceDpi / 96f;
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var big = new Font("Segoe UI", 26 * s * 0.75f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var small = new Font("Segoe UI", 15 * s * 0.75f, GraphicsUnit.Pixel);
            var top = _sub.Length > 0 ? new RectangleF(0, 0, Width, Height * 0.6f) : new RectangleF(0, 0, Width, Height);
            // Victus palette: navy card, title and underline in the red → orange → amber gradient.
            var titleSize = g.MeasureString(_title, big);
            var tx = (Width - titleSize.Width) / 2;
            using var grad = new LinearGradientBrush(new RectangleF(tx, 0, Math.Max(1, titleSize.Width), Height), Color.Black, Color.Black, 0f)
            {
                InterpolationColors = new ColorBlend
                {
                    Colors = new[] { ColorTranslator.FromHtml("#ff1a00"), ColorTranslator.FromHtml("#ff6a00"), ColorTranslator.FromHtml("#ffb800") },
                    Positions = new[] { 0f, 0.55f, 1f },
                },
            };
            using var muted = new SolidBrush(ColorTranslator.FromHtml("#a9b4d6"));
            g.DrawString(_title, big, grad, top, fmt);
            g.FillRectangle(grad, tx, Height - 4 * s, titleSize.Width, 3 * s);
            if (_sub.Length > 0)
                g.DrawString(_sub, small, muted, new RectangleF(0, Height * 0.6f, Width, Height * 0.35f), fmt);
        }

        static GraphicsPath RoundRect(Rectangle r, int d)
        {
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
