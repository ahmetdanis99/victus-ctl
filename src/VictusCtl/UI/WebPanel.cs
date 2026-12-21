using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace VictusCtl.UI;

/// <summary>Borderless tray popup hosting Web/panel.html in WebView2. Created on first open, then kept alive hidden.</summary>
public sealed class WebPanel : Form
{
    readonly WebView2 _web = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(13, 13, 16) };
    bool _ready;
    string? _pending;

    public event Action<PanelCommand>? Command;
    /// <summary>WebView2 could not start (runtime missing, profile locked). The panel is unusable; dispose it.</summary>
    public event Action<string>? Failed;

    public WebPanel()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(13, 13, 16);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(LogicalToDeviceUnits(360), LogicalToDeviceUnits(600));
        Controls.Add(_web);
        Deactivate += (_, _) => Hide();
        _ = InitSafeAsync();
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
        core.NavigateToString(LoadPage());
    }

    static string LoadPage()
    {
        using var s = typeof(WebPanel).Assembly.GetManifestResourceStream("panel.html")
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

    public void ShowNearTray()
    {
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 8, wa.Bottom - Height - 8);
        Show();
        Activate();
        _web.Focus();
    }
}
