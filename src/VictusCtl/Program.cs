using VictusCtl.Hardware;
using VictusCtl.UI;

namespace VictusCtl;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // args: "probe" | "probe key"
        if (args.Length > 0 && args[0] == "probe") return Probe.Run(args);

        using var mutex = new Mutex(true, @"Global\victus-ctl", out bool first);
        if (!first) return 0;

        ApplicationConfiguration.Initialize();
        var app = new TrayApp(startHidden: args.Contains("--tray")); // autostart passes --tray
        void Release() { try { app.ReleaseFans(); } catch { } }
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Release();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Release();
        Application.ThreadException += (_, e) =>
        {
            Release();
            MessageBox.Show(e.Exception.Message, "victus-ctl hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        Application.Run(app);
        return 0;
    }
}
