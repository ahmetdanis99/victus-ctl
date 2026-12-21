using VictusCtl.Hardware;
using VictusCtl.UI;

namespace VictusCtl;

internal static class Program
{
    internal const string MutexName = @"Global\victus-ctl";
    internal const string ExitEventName = @"Global\victus-ctl-exit";

    [STAThread]
    private static int Main(string[] args)
    {
        // args: "probe" | "probe key" | "--exit" | "--tray"
        if (args.Length > 0 && args[0] == "probe") return Probe.Run(args);
        // Setup/uninstall: ask the running instance to quit the normal way (fans released to max), never kill it.
        if (args.Contains("--exit")) return SignalExit();

        using var mutex = new Mutex(true, MutexName, out bool first);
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

    /// <summary>Signals a running instance to exit and waits (max 10 s) until it has released its mutex.</summary>
    static int SignalExit()
    {
        if (!EventWaitHandle.TryOpenExisting(ExitEventName, out var ev)) return 0; // not running
        using (ev) ev.Set();
        using var m = new Mutex(false, MutexName);
        try { if (m.WaitOne(10_000)) m.ReleaseMutex(); else return 1; }
        catch (AbandonedMutexException) { } // it exited without releasing: still gone
        return 0;
    }
}
