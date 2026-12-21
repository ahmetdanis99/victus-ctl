using System.Runtime.InteropServices;
using VictusCtl.Core;

namespace VictusCtl.Hardware;

internal static class PowerPlan
{
    [DllImport("powrprof.dll")] private static extern uint PowerSetActiveOverlayScheme(ref Guid overlay);

    private static readonly Dictionary<PowerPlanKind, (string Scheme, string Overlay)> Map = new()
    {
        [PowerPlanKind.Saver] = ("a1841308-3541-4fab-bc81-f71556f20b4a", "961cc777-2547-4f9d-8174-7d86181b8a7a"),
        [PowerPlanKind.Balanced] = ("381b4222-f694-41f0-9685-ff5bb260df2e", "00000000-0000-0000-0000-000000000000"),
        [PowerPlanKind.HighPerformance] = ("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "ded574b5-45a0-4f42-8737-46345c09c238"),
    };

    // Installed schemes don't change while we run; listing them spawns a process (slow).
    private static readonly Lazy<string> Schemes = new(() => GpuSwitch.Run("powercfg", "/l").Out);

    public static void Set(PowerPlanKind k)
    {
        var (scheme, overlay) = Map[k];
        if (Schemes.Value.Contains(scheme, StringComparison.OrdinalIgnoreCase))
        {
            var r = GpuSwitch.Run("powercfg", $"/setactive {scheme}");
            if (r.Code != 0) throw new InvalidOperationException($"powercfg failed: {r.Code}");
            return;
        }
        var g = Guid.Parse(overlay);
        uint rc = PowerSetActiveOverlayScheme(ref g);
        if (rc != 0) throw new InvalidOperationException($"PowerSetActiveOverlayScheme failed: {rc}");
    }
}
