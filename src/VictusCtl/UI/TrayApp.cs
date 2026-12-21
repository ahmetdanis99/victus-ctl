using Microsoft.Win32;
using VictusCtl.Core;
using VictusCtl.Hardware;
using VictusCtl.Input;

namespace VictusCtl.UI;

public sealed class TrayApp : ApplicationContext
{
    const string FanControlWarning =
        "Fan kontrolü deneyseldir. Fanlar program tarafından yönetilecek; 95°C'de fanlar maksimuma çıkar. " +
        "Bilgisayar boştayken açın. Devam edilsin mi?";

    readonly Config _cfg = Config.Load(Config.DefaultPath);
    readonly VictusHardware _hw = new();
    readonly FanController _fans;
    readonly ModeManager _modes;
    readonly OmenKeyListener _key = new();
    readonly NotifyIcon _tray;
    readonly Control _ui = new(); // marshals WMI/timer callbacks onto the UI thread
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };
    Icon _icon; // swapped by the panel's logo picker
    MainWindow? _panel; // app window: created on first open, then kept alive (X only hides it)
    MainWindow? _popup; // small tray popup (compact layout)
    readonly FpsMeter _fps = new();
    readonly System.Windows.Forms.Timer _hudTimer = new() { Interval = 1000 };
    bool _fpsStarted;

    public TrayApp(bool startHidden = false)
    {
        _ = _ui.Handle;
        _fans = new FanController(_hw, _cfg.CurveFor) { ManualPercent = _cfg.ManualPercent };
        _fans.Error += msg => _ui.BeginInvoke(() => Balloon($"Fan hatası, fanlar maksimuma alındı: {msg}"));
        _modes = new ModeManager(_hw, _fans, _cfg, EcoConfirm.Ask);
        _modes.Changed += OnChanged;
        if (_cfg.FanControl) _fans.Reset(); // a previous run released to max fan

        _cfg.StartWithWindows = Autostart.IsEnabled(); // reflect the real task, never create it unasked
        if (!AppIcon.Kinds.Contains(_cfg.Logo)) _cfg.Logo = "gauge"; // hand-edited config
        _icon = AppIcon.Create(_cfg.Logo);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Aç", null, (_, _) => OpenPanel());
        menu.Items.Add("Çıkış", null, (_, _) => ExitThread());
        _tray = new NotifyIcon { Icon = _icon, Text = "victus-ctl", Visible = true, ContextMenuStrip = menu };
        // Left click: small popup. Double click or "Aç": the app window.
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) TogglePopup(); };
        _tray.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) OpenPanel(); };

        // Step from Target (last pressed), not Current (last applied): presses during a ~1 s apply must not lag.
        _key.Pressed += mods =>
        {
            var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            _ui.BeginInvoke(() =>
            {
                var queued = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
                if (mods.HasFlag(Modifiers.Alt)) SetHud(!_cfg.HudOn); // the HUD appearing/disappearing is the feedback
                else Request(KeyMap.Next(_modes.Target, mods), osd: true);
                LagLog($"key {mods}: wait {queued:0} ms, shown {System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds:0} ms");
            });
        };
        _key.Start();

        int ticks = 0;
        _timer.Tick += (_, _) =>
        {
            var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_cfg.FanControl) _fans.Tick();
            if (_panel is { Visible: true } || _popup is { Visible: true }) Push();
            var busy = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            if (busy > 50) LagLog($"timer blocked UI {busy:0} ms");
            if (ticks % 5 == 0) Task.Run(() => HubBlocker.Run(_cfg.BlockHub)); // every 10 s, off the UI thread
            if (_cfg.FanControl && ticks % 30 == 0) RearmFans(); // every 60 s: BIOS drops our levels ~2 min after a policy write
            ticks++;
        };
        _timer.Start();

        _hudTimer.Tick += (_, _) => { ShowHud(); RefreshHudReading(); };
        if (_cfg is { HudX: int hx, HudY: int hy }) Hud.Position = new Point(hx, hy);
        if (_cfg.HudOn) SetHud(true);

        SystemEvents.PowerModeChanged += OnPower;
        Request(_cfg.Mode, startup: true);
        if (!startHidden) OpenPanel();
    }

    /// <summary>
    /// HP BIOS honours fan-level writes only for ~2 min after a thermal-policy write (measured 2026-12-21 with probe fancal),
    /// so re-write the current mode's policy and resend the level.
    /// </summary>
    void RearmFans()
    {
        try { _hw.SetThermalPolicy(ModeProfiles.For(_modes.Current).Policy); } catch { }
        _fans.ForceResend();
    }

    void SetHud(bool on)
    {
        _cfg.HudOn = on;
        _cfg.Save(Config.DefaultPath);
        if (on)
        {
            // ETW session stays up once started; starting it takes a moment, so keep it off the UI thread.
            if (!_fpsStarted) { _fpsStarted = true; Task.Run(_fps.Start); }
            ShowHud(); // appear on the press itself, with the last reading, not on the next timer tick
            RefreshHudReading();
            _hudTimer.Start();
        }
        else { SetHudMove(false); _hudTimer.Stop(); Hud.Hide(); }
    }

    SensorReading _hudReading = new(null, null, 0, 0);
    bool _hudReadBusy;

    void ShowHud() => Hud.Show(_hudReading, _hw.DgpuOn, _fps.ForegroundFps());

    // WMI + nvidia-smi take a few hundred ms: read off the UI thread so a key press (Alt+OMEN, OMEN) is never queued behind it.
    void RefreshHudReading()
    {
        if (_cfg.FanControl && _fans.LastReading is { } last) { _hudReading = last; return; }
        if (_hudReadBusy) return;
        _hudReadBusy = true;
        Task.Run(() => { try { return _hw.Read(); } catch { return new SensorReading(null, null, 0, 0); } })
            .ContinueWith(t => _ui.BeginInvoke(() =>
            {
                _hudReading = t.Result;
                _hudReadBusy = false;
                if (_cfg.HudOn) ShowHud();
            }));
    }

    bool _hudMoving;

    // One choice for every place the mark shows: tray, taskbar/window icons; the page swaps its own image from state.
    void SetLogo(string kind)
    {
        if (kind == _cfg.Logo) return;
        _cfg.Logo = kind;
        _cfg.Save(Config.DefaultPath);
        var old = _icon;
        _icon = AppIcon.Create(kind);
        _tray.Icon = _icon;
        if (_panel != null) _panel.Icon = _icon;
        if (_popup != null) _popup.Icon = _icon;
        old.Dispose();
    }

    void SetHudMove(bool on)
    {
        if (on == _hudMoving) return;
        if (on && !_cfg.HudOn) SetHud(true);
        _hudMoving = on;
        Hud.Edit(on,
            moved: p => { _cfg.HudX = p.X; _cfg.HudY = p.Y; _cfg.Save(Config.DefaultPath); },
            done: () => { _hudMoving = false; Push(); }); // double-click on the HUD ends editing
    }

    MainWindow Host(bool compact)
    {
        var w = new MainWindow(_icon, compact);
        w.Command += OnCommand;
        w.Failed += msg =>
        {
            Balloon($"Panel açılamadı (Microsoft Edge WebView2 Runtime gerekli): {msg}");
            if (compact) _popup = null; else _panel = null; // next click retries
            w.Hide();
            w.Dispose();
        };
        return w;
    }

    void OpenPanel()
    {
        _popup?.Hide();
        _panel ??= Host(compact: false);
        Push();
        _panel.ShowAndFocus();
    }

    void TogglePopup()
    {
        _popup ??= Host(compact: true);
        // The click that steals focus already hid the popup (Deactivate); treat it as "close", not "reopen".
        if (_popup.Visible || DateTime.UtcNow - _popup.HiddenAt < TimeSpan.FromMilliseconds(300)) { _popup.Hide(); return; }
        Push();
        _popup.ShowAndFocus();
    }

    void OnCommand(PanelCommand c)
    {
        switch (c.Type)
        {
            case "mode" when c.Mode is Mode m: Request(m); break;
            case "fanManual": OnManual(c.Percent); break;
            case "fanControl" when c.On is bool on: OnFanControl(on); break;
            case "autostart" when c.On is bool on: OnAutostart(on); break;
            case "blockHub" when c.On is bool on: _cfg.BlockHub = on; _cfg.Save(Config.DefaultPath); break;
            case "hide": _popup?.Hide(); break; // only the compact popup sends hide (Esc)
            case "openWindow": OpenPanel(); return;
            case "hud" when c.On is bool on: SetHud(on); break;
            case "hudMove" when c.On is bool on: SetHudMove(on); break;
            case "logo" when c.Logo is string logo: SetLogo(logo); break;
            case "curve" when c.Kind is CurveKind k && c.Points is { } pts:
                _cfg.Curves[k] = pts.Select(p => new[] { p[0], p[1] }).ToList(); // Bridge already validated
                _cfg.Save(Config.DefaultPath);
                break;
            case "curveReset" when c.Kind is CurveKind k:
                _cfg.Curves[k] = Config.DefaultCurve(k);
                _cfg.Save(Config.DefaultPath);
                break;
        }
        Push(); // always re-sync: a cancelled dialog snaps the page's toggle back
    }

    // osd: only OMEN-key changes show the on-screen label; the panel already shows the mode where you clicked.
    async void Request(Mode m, bool startup = false, bool osd = false)
    {
        // Overlay first, hardware after: applying takes ~1 s and the user felt the lag. Eco asks first, so it shows on success.
        if (osd && m != Mode.Eco) ShowOsd(m);
        try
        {
            if (startup) { await _modes.ReapplyAsync(); OnChanged(m); }
            else if (await _modes.RequestAsync(m) && osd && m == Mode.Eco) ShowOsd(m);
        }
        catch (Exception ex)
        {
            if (osd) Osd.Show("HATA", $"{m} uygulanamadı");
            Balloon($"Mod uygulanamadı ({m}): {ex.Message}");
        }
        Push();
    }

    void ShowOsd(Mode m) => Osd.Show(m.ToString().ToUpperInvariant(), Subtitle(m));

    // shortcut: temporary lag diagnostics for the slow-OSD report (2026-12-21); delete once the cause is fixed.
    static readonly string LagFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "victus-ctl", "lag.log");
    static void LagLog(string line)
    {
        try { File.AppendAllText(LagFile, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}"); } catch { }
    }

    void OnChanged(Mode m)
    {
        _fans.ForceResend(); // the mode change just wrote a thermal policy: our level must be sent again
        _cfg.Save(Config.DefaultPath);
        _tray.Text = $"victus-ctl — {m}";
        Push();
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

    void OnFanControl(bool on)
    {
        if (on == _cfg.FanControl) return;
        if (on)
        {
            if (MessageBox.Show(FanControlWarning, "victus-ctl", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            _fans.Reset(); // fans may still be at max from an earlier release
            _cfg.FanControl = true;
            RearmFans();
        }
        else
        {
            _cfg.FanControl = false;
            try { _hw.ReleaseFanControl(); } catch { }
            Balloon("Fan kontrolü kapatıldı. Fanlar maksimumda; yeniden başlatınca BIOS'a döner.");
        }
        _cfg.Save(Config.DefaultPath);
    }

    void OnAutostart(bool on)
    {
        try { if (on) Autostart.Enable(Application.ExecutablePath); else Autostart.Disable(); _cfg.StartWithWindows = on; }
        catch (Exception ex) { Balloon($"Otomatik başlatma ayarlanamadı: {ex.Message}"); }
        _cfg.Save(Config.DefaultPath);
    }

    void OnPower(object? s, PowerModeChangedEventArgs e)
    {
        if (e.Mode is PowerModes.Resume or PowerModes.StatusChange)
            _ui.BeginInvoke(async () =>
            {
                try { await _modes.ReapplyAsync(); } catch (Exception ex) { Balloon($"Mod yeniden uygulanamadı: {ex.Message}"); }
            });
    }

    void Push()
    {
        if (_panel == null && _popup == null) return;
        SensorReading r;
        (int Cpu, int Gpu) rpm = (0, 0);
        // Reuse the fan loop's reading: a second read doubles WMI + nvidia-smi on the UI thread and skews CPU load.
        if (_cfg.FanControl && _fans.LastReading is { } last) r = last;
        else try { r = _hw.Read(); } catch { r = new(null, null, 0, 0); }
        try { rpm = _hw.FanRpm(); } catch { } // read-only; BIOS mode must not show "0 rpm" as if fans were dead
        var curve = ModeProfiles.For(_modes.Current).Curve;
        var snap = new PanelSnapshot(_modes.Target, r, _hw.DgpuOn, _cfg.FanControl, _cfg.ManualPercent,
            _fans.InSafety, _fans.Failed ? "Fan kontrolü durdu, fanlar maksimumda." : null, rpm,
            _cfg.Curves[curve],
            r.CpuTemp is not (> 0 and < 120) ? null : _cfg.FanControl ? _fans.LastEffectiveTemp : _cfg.CurveFor(curve).EffectiveTemp(r),
            _cfg.StartWithWindows, _cfg.BlockHub, _cfg.Curves, curve, HudOn: _cfg.HudOn, HudMoving: _hudMoving, Logo: _cfg.Logo);
        var json = Bridge.ToStateJson(snap);
        try { _panel?.Push(json); } catch { }
        try { _popup?.Push(json); } catch { }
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
        _hudTimer.Stop();
        Hud.Hide();
        _fps.Dispose();
        _key.Dispose();
        ReleaseFans();
        _panel?.AllowClose();
        _panel?.Dispose();
        _popup?.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}
