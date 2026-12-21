using System.Runtime.InteropServices;
using VictusCtl.Hardware;

namespace VictusCtl.UI;

/// <summary>Always-on-top click-through game HUD. Draggable while in edit mode. Same window styles as <see cref="Osd"/>.</summary>
// shortcut: not visible over exclusive-fullscreen games (only borderless/windowed); a DirectX hook would be needed for that.
public static class Hud
{
    static HudForm? _form;

    static string T(double? t) => t is > 0 and < 120 ? $"{t:0}°" : "—";

    public static string Format(SensorReading r, bool dgpuOn, double? fps) =>
        $"CPU %{r.CpuLoad:0} {T(r.CpuTemp)} · " +
        (dgpuOn ? $"GPU %{r.GpuLoad:0} {T(r.GpuTemp)}" : "GPU kapalı") +
        $" · FPS {(fps is { } f ? $"{f:0}" : "—")}";

    /// <summary>Keeps the HUD fully inside the work area (a saved spot may come from another monitor layout).</summary>
    public static Point Clamp(Point p, Size s, Rectangle wa) =>
        new(Math.Clamp(p.X, wa.Left, Math.Max(wa.Left, wa.Right - s.Width)), Math.Clamp(p.Y, wa.Top, Math.Max(wa.Top, wa.Bottom - s.Height)));

    /// <summary>Saved position (null = top-left). Must be set on the UI thread.</summary>
    public static Point? Position { get; set; }

    /// <summary>Must be called on the UI thread.</summary>
    public static void Show(string text) => (_form ??= new HudForm()).Display(text);

    public static void Hide() => _form?.Hide();

    /// <summary>Edit mode: the HUD takes the mouse so it can be dragged; double-click ends it.</summary>
    public static void Edit(bool on, Action<Point> moved, Action done) => (_form ??= new HudForm()).SetEdit(on, moved, done);

    sealed class HudForm : Form
    {
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOOLWINDOW = 0x80;
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        string _text = "";
        bool _edit;
        Action<Point>? _moved;
        Action? _done;

        public HudForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = ColorTranslator.FromHtml("#0c1428");
            Opacity = 0.8;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI Semibold", 18f * DeviceDpi / 96f, GraphicsUnit.Pixel);
        }

        bool _dragging;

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

        public void SetEdit(bool on, Action<Point> moved, Action done)
        {
            _edit = on; _moved = moved; _done = done;
            var ex = GetWindowLong(Handle, -20); // GWL_EXSTYLE
            SetWindowLong(Handle, -20, on ? ex & ~WS_EX_TRANSPARENT : ex | WS_EX_TRANSPARENT);
            Cursor = on ? Cursors.SizeAll : Cursors.Default;
            Opacity = on ? 0.95 : 0.8;
            Display(_text.Length > 0 ? _text : "CPU — · GPU — · FPS —");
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

        string DisplayText => _edit ? _text + "   ·   sürükle, bitince çift tıkla" : _text;

        public void Display(string text)
        {
            _text = text;
            float s = DeviceDpi / 96f;
            var size = TextRenderer.MeasureText(DisplayText, Font);
            Size = new Size(size.Width + (int)(24 * s), size.Height + (int)(10 * s));
            var wa = Screen.PrimaryScreen!.Bounds; // whole screen, not WorkingArea: the user may park it over the taskbar edge
            if (!_dragging) Location = Clamp(Position ?? new Point(wa.Left + (int)(12 * s), wa.Top + (int)(12 * s)), Size, wa);
            if (!Visible) Show();
            TopMost = true; // games that take topmost can push us down; re-assert each update
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float s = DeviceDpi / 96f;
            TextRenderer.DrawText(e.Graphics, DisplayText, Font, new Point((int)(12 * s), (int)(5 * s)), ColorTranslator.FromHtml("#dfe5f5"));
            if (_edit)
            {
                using var pen = new Pen(ColorTranslator.FromHtml("#ff6a00"), Math.Max(1, s)) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
