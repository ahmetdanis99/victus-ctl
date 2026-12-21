using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace VictusCtl.UI;

/// <summary>
/// Hosts Web/panel.html in WebView2. Normal: app window, closing hides it (the app keeps running for the OMEN key).
/// Compact: small borderless tray popup near the clock that hides when it loses focus.
/// </summary>
public sealed class MainWindow : Form
{
    static readonly Color Navy = Color.FromArgb(12, 20, 40); // #0c1428, page background
    readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Navy };
    readonly bool _compact;
    bool _ready, _exiting;
    string? _pending;

    /// <summary>When the popup last hid itself; a tray click right after that is the same click, so don't reopen.</summary>
    public DateTime HiddenAt { get; private set; }

    public event Action<PanelCommand>? Command;
    /// <summary>WebView2 could not start (runtime missing, profile locked). The window is unusable; dispose it.</summary>
    public event Action<string>? Failed;

    public MainWindow(Icon icon, bool compact = false)
    {
        _compact = compact;
        Text = "victus-ctl";
        Icon = icon;
        BackColor = Navy;
        AutoScaleMode = AutoScaleMode.Dpi;
        if (compact)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(LogicalToDeviceUnits(360), LogicalToDeviceUnits(480));
            Deactivate += (_, _) => { Hide(); HiddenAt = DateTime.UtcNow; };
        }
        else
        {
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(LogicalToDeviceUnits(1000), LogicalToDeviceUnits(650));
            MinimumSize = SizeFromClientSize(new Size(LogicalToDeviceUnits(900), LogicalToDeviceUnits(600)));
        }
        Controls.Add(_web);
        FormClosing += (_, e) =>
        {
            if (_exiting || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true; // X hides to tray
            Hide();
        };
        _ = InitSafeAsync();
    }

    /// <summary>Lets the next Close() really close (app exit).</summary>
    public void AllowClose() => _exiting = true;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Dark title bar (Win10 20H1+) and navy caption (Win11); ignored where unsupported.
        int dark = 1, caption = 0x0B | 0x15 << 8 | 0x30 << 16; // COLORREF of #0b1530
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
    }

    async Task InitSafeAsync()
    {
        try { await InitAsync(); }
        catch (Exception ex) { Failed?.Invoke(ex.Message); }
    }

    async Task InitAsync()
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victus-ctl", "webview");
        var env = await CoreWebView2Environment.CreateAsync(null, data);
        await _web.EnsureCoreWebView2Async(env);
        var core = _web.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.NewWindowRequested += (_, e) => e.Handled = true; // never open an (elevated) popup window
        // Page is embedded and offline; block any navigation away from it.
        core.NavigationStarting += (_, e) => { if (_ready) e.Cancel = true; };
        core.WebMessageReceived += (_, e) =>
        {
            string json;
            try { json = e.WebMessageAsJson; } catch { return; }
            // Return from the WebView2 handler first: a MessageBox inside it would re-enter WebView2.
            if (Bridge.Parse(json) is { } cmd) BeginInvoke(() => Command?.Invoke(cmd));
        };
        core.NavigationCompleted += (_, _) =>
        {
            _ready = true;
            if (_pending != null) { core.PostWebMessageAsJson(_pending); _pending = null; }
        };
        var page = LoadPage();
        if (_compact) page = page.Replace("<html", "<html data-compact", StringComparison.Ordinal);
        core.NavigateToString(page);
    }

    static string LoadPage()
    {
        using var s = typeof(MainWindow).Assembly.GetManifestResourceStream("panel.html")
            ?? throw new InvalidOperationException("panel.html resource missing");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    /// <summary>Must be called on the UI thread.</summary>
    public void Push(string stateJson)
    {
        if (_ready) _web.CoreWebView2.PostWebMessageAsJson(stateJson);
        else _pending = stateJson;
    }

    public void ShowAndFocus()
    {
        if (_compact)
        {
            var wa = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(wa.Right - Width - 8, wa.Bottom - Height - 8);
        }
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        _web.Focus();
    }
}
