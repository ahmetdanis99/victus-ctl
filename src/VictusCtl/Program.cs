using VictusCtl.Hardware;

namespace VictusCtl;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // args: "probe" | "probe key"
        if (args.Length > 0 && args[0] == "probe") return Probe.Run(args);
        return 0; // tray app wired after the probe (plan Task 8)
    }
}
