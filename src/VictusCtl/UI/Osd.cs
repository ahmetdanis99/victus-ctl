using System.Drawing.Drawing2D;

namespace VictusCtl.UI;

// shortcut: not visible over exclusive-fullscreen games (only borderless/windowed); a DirectX hook would be needed for that.
public static class Osd
{
    static OsdForm? _form;

    // Must be called on the UI thread.
    public static void Show(string title, string? subtitle) => (_form ??= new OsdForm()).Display(title, subtitle);

    const double Full = 0.9, In = 0.18, Out = 0.3, Hold = 1.3, RiseDp = 16, LiftDp = 10;

    /// <summary>
    /// Opacity and vertical offset (in 96-dpi px, + = lower) at t seconds after appearing.
    /// Animated: slides up 16 px while fading in (0.18 s, ease-out), holds, then fades out drifting up 10 px (0.3 s, ease-in).
    /// Not animated (Windows animation effects off): plain hold then fade, no movement.
    /// </summary>
    public static (double Opacity, double Dy, bool Done) Frame(double t, bool animate)
    {
        if (!animate)
            return t < 1.5 ? (Full, 0, false) : t < 1.8 ? (Full * (1.8 - t) / 0.3, 0, false) : (0, 0, true);
        if (t < In) { var k = 1 - Math.Pow(1 - t / In, 3); return (Full * k, RiseDp * (1 - k), false); }
        if (t < Hold) return (Full, 0, false);
        if (t < Hold + Out) { var e = Math.Pow((t - Hold) / Out, 2); return (Full * (1 - e), -LiftDp * e, false); }
        return (0, 0, true);
    }

    sealed class OsdForm : Form
    {
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOOLWINDOW = 0x80;
        readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 }; // ~60 fps for the 0.18 s entry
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
            _baseY = wa.Bottom - Height - (int)(120 * s);
            Location = new Point(wa.Left + (wa.Width - Width) / 2, _baseY);
            // Already on screen (rapid presses): swap the text in place and restart the hold, no re-entry flicker.
            _start = Visible && Opacity > 0.5 ? DateTime.UtcNow.AddSeconds(-In) : DateTime.UtcNow;
            _animate = SystemInformation.UIEffectsEnabled;
            Apply();
            Invalidate();
            if (!Visible) Show();
            _timer.Start();
        }

        int _baseY;
        bool _animate;

        void Tick()
        {
            if (Apply()) { _timer.Stop(); Hide(); }
        }

        bool Apply()
        {
            var f = Frame((DateTime.UtcNow - _start).TotalSeconds, _animate);
            Opacity = f.Opacity;
            Top = _baseY + (int)(f.Dy * DeviceDpi / 96f);
            return f.Done;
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
