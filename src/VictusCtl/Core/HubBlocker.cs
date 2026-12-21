using System.Diagnostics;
using System.Management;

namespace VictusCtl.Core;

/// <summary>
/// OMEN Hub's background process opens the Hub on the OMEN key (verified 2026-12-21 by stopping it).
/// "Hub off" also stops Hub's helpers and its HPOmenCap service to save RAM (~390 MB measured 2026-12-22);
/// the OMEN key and BIOS calls were verified to keep working with all of them stopped.
/// Nothing is touched while the Hub window is open: the user opened it on purpose.
/// </summary>
public static class HubBlocker
{
    public const string Background = "OmenCommandCenterBackground";
    public const string HubWindow = "HP.Omen.OmenCommandCenter";
    public const string Service = "HPOmenCap";
    public static readonly string[] Helpers = { "OverlayHelper", "OmenInstallMonitor" };

    static bool Is(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    // Helper names are generic ("OverlayHelper"): only HP's own copies count.
    static bool IsHp(string? path) => path != null &&
        (path.Contains(@"\HP\", StringComparison.OrdinalIgnoreCase) || path.Contains("OMENCommandCenter", StringComparison.OrdinalIgnoreCase));

    public static bool ShouldStop(bool enabled, IEnumerable<string> running) =>
        ToStop(enabled, false, running.Select(n => (n, (string?)null))).Contains(Background);

    public static IReadOnlyList<string> ToStop(bool blockHub, bool hubOff, IEnumerable<(string Name, string? Path)> running)
    {
        var procs = running.ToList();
        if (procs.Any(p => Is(p.Name, HubWindow))) return Array.Empty<string>();
        var result = new List<string>();
        if ((blockHub || hubOff) && procs.Any(p => Is(p.Name, Background))) result.Add(Background);
        if (hubOff)
            foreach (var h in Helpers)
                if (procs.Any(p => Is(p.Name, h) && IsHp(p.Path))) result.Add(h);
        return result;
    }

    static bool _weStoppedService;
    static readonly object Gate = new(); // the fan loop and the panel switch can both call Run

    /// <summary>Best effort; needs admin (Hub's processes and service run elevated). Called every 10 s off the UI thread.</summary>
    public static void Run(bool blockHub, bool hubOff)
    {
        lock (Gate) RunCore(blockHub, hubOff);
    }

    static void RunCore(bool blockHub, bool hubOff)
    {
        var procs = Process.GetProcesses();
        try
        {
            static bool Watched(string n) => Is(n, Background) || Is(n, HubWindow) || Helpers.Any(h => Is(n, h));
            var running = procs.Select(p => (Name: p.ProcessName, Path: Watched(p.ProcessName) ? PathOf(p) : null)).ToList();
            var stop = ToStop(blockHub, hubOff, running);
            foreach (var p in procs)
                if (stop.Any(n => Is(n, p.ProcessName)) && (Is(p.ProcessName, Background) || IsHp(PathOf(p))))
                    try { p.Kill(); } catch { }

            var hubOpen = running.Any(p => Is(p.Name, HubWindow));
            SetService(running: !hubOff || hubOpen);
        }
        finally { foreach (var p in procs) p.Dispose(); }
    }

    static string? PathOf(Process p)
    {
        try { return p.MainModule?.FileName; } catch { return null; }
    }

    // Stop HPOmenCap while "Hub off"; start it again only if we were the ones who stopped it (switch off, or Hub opened).
    static void SetService(bool running)
    {
        if (running && !_weStoppedService) return; // never start a service we didn't stop
        try
        {
            using var svc = new ManagementObject($"Win32_Service.Name='{Service}'");
            var state = (string)svc["State"];
            if (!running && state == "Running") { svc.InvokeMethod("StopService", null); _weStoppedService = true; }
            else if (running) { if (state == "Stopped") svc.InvokeMethod("StartService", null); _weStoppedService = false; }
        }
        catch { } // service missing (no Hub installed) or access denied: nothing to do
    }
}
