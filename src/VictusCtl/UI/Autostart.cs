using System.Diagnostics;

namespace VictusCtl.UI;

public static class Autostart
{
    const string Task = "victus-ctl";

    // --tray: at logon start hidden in the tray; a manual start shows the window.
    public static void Enable(string exePath) =>
        Run($"/create /tn {Task} /tr \"\\\"{exePath}\\\" --tray\" /sc onlogon /rl highest /f", throwOnFail: true);

    public static void Disable() => Run($"/delete /tn {Task} /f", throwOnFail: true);

    public static bool IsEnabled() => Run($"/query /tn {Task}", throwOnFail: false) == 0;

    static int Run(string args, bool throwOnFail)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks", args)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        p.StandardOutput.ReadToEnd();
        var err = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (throwOnFail && p.ExitCode != 0) throw new InvalidOperationException(err.Trim());
        return p.ExitCode;
    }
}
