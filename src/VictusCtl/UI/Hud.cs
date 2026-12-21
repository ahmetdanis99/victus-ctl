using VictusCtl.Hardware;

namespace VictusCtl.UI;

/// <summary>Always-on-top click-through game HUD, top-left. Same window styles as <see cref="Osd"/>.</summary>
// shortcut: not visible over exclusive-fullscreen games (only borderless/windowed); a DirectX hook would be needed for that.
public static class Hud
{
    static HudForm? _form;

    static string T(double? t) => t is > 0 and < 120 ? $"{t:0}°" : "—";

    public static string Format(SensorReading r, bool dgpuOn, double? fps) =>
        $"CPU %{r.CpuLoad:0} {T(r.CpuTemp)} · " +
        (dgpuOn ? $"GPU %{r.GpuLoad:0} {T(r.GpuTemp)}" : "GPU kapalı") +
        $" · FPS {(fps is { } f ? $"{f:0}" : "—")}";

    /// <summary>Must be called on the UI thread.</summary>
    public static void Show(string text) => (_form ??= new HudForm()).Display(text);

    public static void Hide() => _form?.Hide();

    sealed class HudForm : Form
    {
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOOLWINDOW = 0x80;
        string _text = "";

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
            Font = new Font("Segoe UI Semibold", 13f * DeviceDpi / 96f, GraphicsUnit.Pixel);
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

        public void Display(string text)
        {
            _text = text;
            float s = DeviceDpi / 96f;
            var size = TextRenderer.MeasureText(_text, Font);
            Size = new Size(size.Width + (int)(20 * s), size.Height + (int)(10 * s));
            var wa = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(wa.Left + (int)(12 * s), wa.Top + (int)(12 * s));
            if (!Visible) Show();
            TopMost = true; // games that take topmost can push us down; re-assert each update
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            float s = DeviceDpi / 96f;
            TextRenderer.DrawText(e.Graphics, _text, Font, new Point((int)(10 * s), (int)(5 * s)), ColorTranslator.FromHtml("#dfe5f5"));
        }
    }
}
