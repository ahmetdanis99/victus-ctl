using System.Diagnostics;

namespace VictusCtl.Core;

/// <summary>
/// OMEN Hub's background process opens the Hub on the OMEN key (verified 2026-12-21 by stopping it).
/// We stop that process, except while the Hub window is open: the user opened it on purpose.
/// </summary>
public static class HubBlocker
{
    public const string Background = "OmenCommandCenterBackground";
    public const string HubWindow = "HP.Omen.OmenCommandCenter";

    public static bool ShouldStop(bool enabled, IEnumerable<string> running)
    {
        if (!enabled) return false;
        var names = running.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return names.Contains(Background) && !names.Contains(HubWindow);
    }

    /// <summary>Best effort; needs admin (the process runs elevated).</summary>
    public static void Run(bool enabled)
    {
        var procs = Process.GetProcesses();
        try
        {
            if (!ShouldStop(enabled, procs.Select(p => p.ProcessName))) return;
            foreach (var p in procs.Where(p => p.ProcessName.Equals(Background, StringComparison.OrdinalIgnoreCase)))
                try { p.Kill(); } catch { }
        }
        finally { foreach (var p in procs) p.Dispose(); }
    }
}
