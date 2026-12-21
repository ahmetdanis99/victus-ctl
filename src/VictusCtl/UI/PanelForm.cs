using VictusCtl.Core;

namespace VictusCtl.UI;

public record PanelState(Mode Mode, double? CpuTemp, double? GpuTemp, bool DgpuOn, int CpuRpm, int GpuRpm,
    int? ManualPercent, bool StartWithWindows, string? FanError, bool BlockHub = true);

public sealed class PanelForm : Form
{
    static readonly Color Bg = Color.FromArgb(32, 32, 36), Fg = Color.Gainsboro, Accent = Color.FromArgb(0, 120, 215);
    readonly Dictionary<Mode, Button> _modeBtns = new();
    readonly CheckBox _manual = new() { Text = "Manuel fan" };
    readonly TrackBar _slider = new() { Minimum = 0, Maximum = 100, TickFrequency = 10 };
    readonly Label _cpu = new(), _gpu = new(), _rpm = new(), _err = new() { ForeColor = Color.IndianRed, Visible = false };
    readonly CheckBox _auto = new() { Text = "Windows ile başlat" };
    readonly CheckBox _hub = new() { Text = "OMEN tuşu Hub'ı açmasın" };
    bool _updating;

    readonly bool _fanControl;

    public PanelForm(Action<Mode> onMode, Action<int?> onManual, Action<bool> onAutostart, bool fanControl = true,
        Action<bool>? onBlockHub = null)
    {
        _fanControl = fanControl;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Bg;
        ForeColor = Fg;
        Font = new Font("Segoe UI", 9.5f);
        ClientSize = new Size(300, 330);

        var names = new (Mode, string)[] { (Mode.Eco, "Eko"), (Mode.Quiet, "Sessiz"), (Mode.Default, "Varsayılan"), (Mode.Performance, "Performans") };
        int y = 12;
        foreach (var (m, text) in names)
        {
            var b = new Button { Text = text, Left = 12, Top = y, Width = 276, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Bg, ForeColor = Fg };
            b.FlatAppearance.BorderColor = Color.DimGray;
            var mode = m;
            b.Click += (_, _) => onMode(mode);
            _modeBtns[m] = b;
            Controls.Add(b);
            y += 36;
        }

        y += 4;
        _manual.SetBounds(12, y, 276, 24);
        _manual.CheckedChanged += (_, _) => { if (_updating) return; _slider.Enabled = _manual.Checked; onManual(_manual.Checked ? _slider.Value : null); };
        y += 26;
        _slider.SetBounds(8, y, 284, 40);
        _slider.Enabled = false;
        _slider.ValueChanged += (_, _) => { if (!_updating && _manual.Checked) onManual(_slider.Value); };
        y += 44;
        _cpu.SetBounds(12, y, 276, 20); y += 22;
        _gpu.SetBounds(12, y, 276, 20); y += 22;
        _rpm.SetBounds(12, y, 276, 20); y += 24;
        _auto.SetBounds(12, y, 276, 24);
        _auto.CheckedChanged += (_, _) => { if (!_updating) onAutostart(_auto.Checked); };
        y += 26;
        _hub.SetBounds(12, y, 276, 24);
        _hub.CheckedChanged += (_, _) => { if (!_updating) onBlockHub?.Invoke(_hub.Checked); };
        _hub.Visible = onBlockHub != null;
        y += 26;
        _err.SetBounds(12, y, 276, 36);
        Controls.AddRange(new Control[] { _manual, _slider, _cpu, _gpu, _rpm, _auto, _hub, _err });
        _manual.Visible = _slider.Visible = fanControl;
        ClientSize = new Size(300, y + 40);

        Deactivate += (_, _) => Hide();
        Paint += (_, e) => e.Graphics.DrawRectangle(Pens.DimGray, 0, 0, Width - 1, Height - 1);
    }

    public void UpdateState(PanelState s)
    {
        _updating = true;
        try
        {
            foreach (var (m, b) in _modeBtns) b.BackColor = m == s.Mode ? Accent : Bg;
            _manual.Checked = s.ManualPercent != null;
            _slider.Enabled = s.ManualPercent != null;
            if (s.ManualPercent is int p) _slider.Value = Math.Clamp(p, 0, 100);
            _cpu.Text = $"CPU: {(s.CpuTemp is double c ? $"{c:0}°C" : "—")}";
            _gpu.Text = !s.DgpuOn ? "GPU: kapalı" : $"GPU: {(s.GpuTemp is double g ? $"{g:0}°C" : "—")}";
            _rpm.Text = _fanControl ? $"Fan: CPU {s.CpuRpm} rpm · GPU {s.GpuRpm} rpm" : "Fan: BIOS kontrolünde";
            _auto.Checked = s.StartWithWindows;
            _hub.Checked = s.BlockHub;
            _err.Text = s.FanError ?? "";
            _err.Visible = s.FanError != null;
        }
        finally { _updating = false; }
    }

    public void ShowNearTray()
    {
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 8, wa.Bottom - Height - 8);
        Show();
        Activate();
    }
}
