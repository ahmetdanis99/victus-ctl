using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using VictusCtl.Hardware;

namespace VictusCtl.UI;

/// <summary>Always-on-top click-through game HUD: CPU · GPU · FPS groups, colour-coded. Draggable in edit mode.</summary>
// shortcut: not visible over exclusive-fullscreen games (only borderless/windowed); a DirectX hook would be needed for that.
public static class Hud
{
    static HudForm? _form;

    public record Segment(string Label, string Value, Color Color);

    static readonly Color Cool = ColorTranslator.FromHtml("#4fd1c5"), Warm = ColorTranslator.FromHtml("#ffd166"),
        Hot = ColorTranslator.FromHtml("#ff8a1f"), Danger = ColorTranslator.FromHtml("#ff4d4d"),
        Muted = ColorTranslator.FromHtml("#8a95b5"), Text = ColorTranslator.FromHtml("#dfe5f5");

    public static Color TempColor(double t) => t >= 90 ? Danger : t >= 80 ? Hot : t >= 70 ? Warm : Cool;
    public static Color FpsColor(double f) => f >= 60 ? Cool : f >= 30 ? Warm : Danger;

    static bool Ok(double? t) => t is > 0 and < 120;

    static Segment Chip(string label, double load, double? temp) =>
        new(label, $"%{load:0}  {(Ok(temp) ? $"{temp:0}°" : "—")}", Ok(temp) ? TempColor(temp!.Value) : Text);

    public static IReadOnlyList<Segment> Segments(SensorReading r, bool dgpuOn, double? fps) => new[]
    {
        Chip("CPU", r.CpuLoad, r.CpuTemp),
        dgpuOn ? Chip("GPU", r.GpuLoad, r.GpuTemp) : new Segment("GPU", "kapalı", Muted),
        fps is { } f ? new Segment("FPS", $"{f:0}", FpsColor(f)) : new Segment("FPS", "—", Muted),
    };

    /// <summary>Keeps the HUD fully on screen (a saved spot may come from another monitor layout).</summary>
    public static Point Clamp(Point p, Size s, Rectangle wa) =>
        new(Math.Clamp(p.X, wa.Left, Math.Max(wa.Left, wa.Right - s.Width)), Math.Clamp(p.Y, wa.Top, Math.Max(wa.Top, wa.Bottom - s.Height)));

    /// <summary>A window covering the whole screen is in front (a game; the taskbar is behind it).</summary>
    public static bool IsFullscreen(Rectangle bounds, Rectangle? foreground) => foreground is { } f && f.Contains(bounds);

    /// <summary>Saved position (null = top-left). Must be set on the UI thread.</summary>
    public static Point? Position { get; set; }

    static int _opacity = 85;
    /// <summary>Percent, 20–100. Must be set on the UI thread.</summary>
    public static int Opacity
    {
        get => _opacity;
        set { _opacity = Math.Clamp(value, 20, 100); _form?.ApplyOpacity(); }
    }

    /// <summary>Must be called on the UI thread.</summary>
    public static void Show(SensorReading r, bool dgpuOn, double? fps) => (_form ??= new HudForm()).Display(Segments(r, dgpuOn, fps));

    public static void Hide() => _form?.Hide();

    /// <summary>Edit mode: the HUD takes the mouse so it can be dragged; double-click ends it.</summary>
    public static void Edit(bool on, Action<Point> moved, Action done) => (_form ??= new HudForm()).SetEdit(on, moved, done);

    sealed class HudForm : Form
    {
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOOLWINDOW = 0x80;
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        static readonly IntPtr HWND_TOPMOST = new(-1);
        const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        readonly Font _value, _label;
        IReadOnlyList<Segment> _segs = Array.Empty<Segment>();
        bool _edit, _dragging;
        Action<Point>? _moved;
        Action? _done;

        public HudForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = ColorTranslator.FromHtml("#0c1428");
            ApplyOpacity();
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            float s = DeviceDpi / 96f;
            _value = new Font("Segoe UI Semibold", 18f * s, GraphicsUnit.Pixel);
            _label = new Font("Segoe UI", 12f * s, GraphicsUnit.Pixel);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string? title);
        [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        const int GWLP_HWNDPARENT = -8;
        IntPtr _owner;

        void SetOwner(IntPtr owner)
        {
            if (owner == _owner) return;
            SetWindowLongPtr(Handle, GWLP_HWNDPARENT, owner);
            _owner = owner;
        }

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);

        // The foreground window's rectangle, or null for the desktop itself (Progman/WorkerW cover the screen too).
        static Rectangle? ForegroundRect()
        {
            var h = GetForegroundWindow();
            if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return null;
            var cls = new System.Text.StringBuilder(32);
            GetClassName(h, cls, cls.Capacity);
            if (cls.ToString() is "Progman" or "WorkerW") return null;
            return Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
        }

        // Topmost again without activating: Form.TopMost = true activated the HUD (closed the tray menu, fought clicks).
        void RaiseTop()
        {
            if (IsHandleCreated && Visible)
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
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

        // Never quite 1: the click-through style needs a layered window. While moving it, keep it easy to see.
        public void ApplyOpacity() => Opacity = _edit ? 0.95 : Math.Min(0.99, Hud.Opacity / 100.0);

        public void SetEdit(bool on, Action<Point> moved, Action done)
        {
            _edit = on; _moved = moved; _done = done;
            var ex = GetWindowLong(Handle, -20); // GWL_EXSTYLE
            SetWindowLong(Handle, -20, on ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT);
            Cursor = on ? Cursors.SizeAll : Cursors.Default;
            ApplyOpacity();
            Display(_segs.Count > 0 ? _segs : Segments(new(null, null, 0, 0), true, null));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!_edit || e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2) { SetEdit(false, _moved!, _done!); _done?.Invoke(); return; }
            ReleaseCapture();
            _dragging = true; // the 1 s HUD update runs inside the move loop and must not snap the window back
            SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN on HTCAPTION: native drag; returns when released
            _dragging = false;
            Position = Location;
            _moved?.Invoke(Location);
        }

        // Layout in device px: [accent bar][pad] LABEL value [gap|gap] LABEL value ... [pad]
        float S => DeviceDpi / 96f;
        int Pad => (int)(18 * S);
        int Gap => (int)(16 * S);
        int LabelGap => (int)(7 * S);
        const string Hint = "sürükle · bitince çift tıkla";

        int Measure(string t, Font f) => TextRenderer.MeasureText(t, f, Size.Empty, Flags).Width;

        public void Display(IReadOnlyList<Segment> segs)
        {
            _segs = segs;
            int w = Pad * 2 + (int)(3 * S);
            foreach (var g in segs) w += Measure(g.Label, _label) + LabelGap + Measure(g.Value, _value);
            w += Gap * 2 * (segs.Count - 1);
            if (_edit) w += Gap * 2 + Measure(Hint, _label);
            var h = _value.Height + (int)(16 * S);
            // Only touch size/region when they change: re-setting the region every second made the HUD flicker.
            var size = new Size(w, h);
            if (size != Size || Region is null)
            {
                Size = size;
                using var path = Round(new Rectangle(Point.Empty, Size), (int)(10 * S));
                Region = new Region(path);
            }
            var screen = Screen.PrimaryScreen!.Bounds; // whole screen: the user parks it on the taskbar
            // Over the taskbar, the shell raises the taskbar above every topmost window on each click (flicker, verified
            // 2026-12-22). An owned window always stays above its owner, so on the desktop we ride on the taskbar as its
            // owned window. In a game the taskbar sits behind the game, so there we drop the owner and stay plain topmost.
            SetOwner(IsFullscreen(screen, ForegroundRect()) ? IntPtr.Zero : FindWindow("Shell_TrayWnd", null));
            if (!_dragging)
            {
                var at = Clamp(Position ?? new Point(screen.Left + (int)(12 * S), screen.Top + (int)(12 * S)), Size, screen);
                if (at != Location) Location = at;
            }
            if (!Visible) Show();
            RaiseTop(); // games that take topmost can push us down: re-assert each update too
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var accent = new SolidBrush(ColorTranslator.FromHtml("#ff6a00"))) g.FillRectangle(accent, 0, 0, (int)(3 * S), Height);
            using var divider = new Pen(ColorTranslator.FromHtml("#26335a"), Math.Max(1, S));
            int x = (int)(3 * S) + Pad, mid = Height / 2;
            for (int i = 0; i < _segs.Count; i++)
            {
                var sg = _segs[i];
                if (i > 0)
                {
                    g.DrawLine(divider, x + Gap, (int)(9 * S), x + Gap, Height - (int)(9 * S));
                    x += Gap * 2;
                }
                var lw = Measure(sg.Label, _label);
                TextRenderer.DrawText(g, sg.Label, _label, new Point(x, mid - _label.Height / 2 + (int)(1 * S)), Muted, Flags);
                x += lw + LabelGap;
                TextRenderer.DrawText(g, sg.Value, _value, new Point(x, mid - _value.Height / 2), sg.Color, Flags);
                x += Measure(sg.Value, _value);
            }
            if (_edit)
            {
                TextRenderer.DrawText(g, Hint, _label, new Point(x + Gap * 2, mid - _label.Height / 2), Muted, Flags);
                using var pen = new Pen(ColorTranslator.FromHtml("#ff6a00"), Math.Max(1, S)) { DashStyle = DashStyle.Dash };
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }

        static GraphicsPath Round(Rectangle r, int d)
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
