using Microsoft.Win32;
using VictusCtl.Core;
using VictusCtl.Hardware;
using VictusCtl.Input;

namespace VictusCtl.UI;

public sealed class TrayApp : ApplicationContext
{
    readonly Config _cfg = Config.Load(Config.DefaultPath);
    readonly VictusHardware _hw = new();
    readonly FanController _fans;
    readonly ModeManager _modes;
    readonly OmenKeyListener _key = new();
    readonly NotifyIcon _tray;
    readonly PanelForm _panel;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };

    public TrayApp()
    {
        _fans = new FanController(_hw, _cfg.CurveFor) { ManualPercent = _cfg.ManualPercent };
        _fans.Error += msg => _panel!.BeginInvoke(() => Balloon($"Fan hatası, fanlar maksimuma alındı: {msg}"));
        _modes = new ModeManager(_hw, _fans, _cfg, EcoConfirm.Ask);
        _modes.Changed += OnChanged;

        _cfg.StartWithWindows = Autostart.IsEnabled(); // reflect the real task, never create it unasked
        _panel = new PanelForm(m => Request(m), OnManual, OnAutostart, _cfg.FanControl, OnBlockHub);
        _ = _panel.Handle; // create the handle so BeginInvoke works from WMI/timer threads

        var menu = new ContextMenuStrip();
        menu.Items.Add("Çıkış", null, (_, _) => ExitThread());
        _tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "victus-ctl", Visible = true, ContextMenuStrip = menu };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) { Refresh(); _panel.ShowNearTray(); } };

        _key.Pressed += mods => _panel.BeginInvoke(() => Request(KeyMap.Next(_modes.Current, mods)));
        _key.Start();

        int ticks = 0;
        _timer.Tick += (_, _) =>
        {
            if (_cfg.FanControl) _fans.Tick();
            if (_panel.Visible) Refresh();
            if (ticks++ % 5 == 0) Task.Run(() => HubBlocker.Run(_cfg.BlockHub)); // every 10 s, off the UI thread
        };
        _timer.Start();

        SystemEvents.PowerModeChanged += OnPower;
        Request(_cfg.Mode, startup: true);
    }

    async void Request(Mode m, bool startup = false)
    {
        // Overlay first, hardware after: applying takes ~1 s and the user felt the lag. Eco asks first, so it shows on success.
        if (m != Mode.Eco) ShowOsd(m);
        try
        {
            if (startup) { await _modes.ReapplyAsync(); OnChanged(m); }
            else if (await _modes.RequestAsync(m) && m == Mode.Eco) ShowOsd(m);
        }
        catch (Exception ex)
        {
            Osd.Show("HATA", $"{m} uygulanamadı");
            Balloon($"Mod uygulanamadı ({m}): {ex.Message}");
        }
    }

    void ShowOsd(Mode m) => Osd.Show(m.ToString().ToUpperInvariant(), Subtitle(m));

    void OnChanged(Mode m)
    {
        _cfg.Save(Config.DefaultPath);
        _tray.Text = $"victus-ctl — {m}";
        if (_panel.Visible) Refresh();
    }

    string? Subtitle(Mode m) =>
        m == Mode.Eco ? "NVIDIA kapalı"
        : !_cfg.FanControl ? null
        : _cfg.ManualPercent is int p ? $"Fan: Manuel %{p}" : "Fan: Auto";

    void OnManual(int? percent)
    {
        _cfg.ManualPercent = _fans.ManualPercent = percent;
        _cfg.Save(Config.DefaultPath);
    }

    void OnAutostart(bool on)
    {
        try { if (on) Autostart.Enable(Application.ExecutablePath); else Autostart.Disable(); _cfg.StartWithWindows = on; }
        catch (Exception ex) { Balloon($"Otomatik başlatma ayarlanamadı: {ex.Message}"); }
        _cfg.Save(Config.DefaultPath);
        Refresh();
    }

    void OnBlockHub(bool on)
    {
        _cfg.BlockHub = on;
        _cfg.Save(Config.DefaultPath);
    }

    void OnPower(object? s, PowerModeChangedEventArgs e)
    {
        if (e.Mode is PowerModes.Resume or PowerModes.StatusChange)
            _panel.BeginInvoke(async () =>
            {
                try { await _modes.ReapplyAsync(); } catch (Exception ex) { Balloon($"Mod yeniden uygulanamadı: {ex.Message}"); }
            });
    }

    void Refresh()
    {
        SensorReading r;
        (int Cpu, int Gpu) rpm = (0, 0);
        try { r = _hw.Read(); } catch { r = new(null, null, 0, 0); }
        if (_cfg.FanControl) try { rpm = _hw.FanRpm(); } catch { }
        static double? Ok(double? t) => t is > 0 and < 120 ? t : null;
        _panel.UpdateState(new PanelState(_modes.Current, Ok(r.CpuTemp), Ok(r.GpuTemp), _hw.DgpuOn, rpm.Cpu, rpm.Gpu,
            _cfg.ManualPercent, _cfg.StartWithWindows, _fans.Failed ? "Fan kontrolü durdu, fanlar maksimumda." : null,
            _cfg.BlockHub));
    }

    void Balloon(string msg) => _tray.ShowBalloonTip(4000, "victus-ctl", msg, ToolTipIcon.Warning);

    /// <summary>Best effort; only touches fans when this app controls them.</summary>
    public void ReleaseFans()
    {
        if (_cfg.FanControl) _hw.ReleaseFanControl();
    }

    protected override void ExitThreadCore()
    {
        SystemEvents.PowerModeChanged -= OnPower;
        _timer.Stop();
        _key.Dispose();
        ReleaseFans();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}
