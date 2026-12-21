using System.Diagnostics;
using System.Text.RegularExpressions;

namespace VictusCtl.Hardware;

internal static class GpuSwitch
{
    // "|    0   N/A  N/A   12856    C+G   ...path\A.exe      N/A      |"
    private static readonly Regex Row = new(@"^\|\s+\d+\s+\S+\s+\S+\s+\d+\s+\S+\s+(.+?)\s+\S+\s+\|\s*$");

    public static IReadOnlyList<string> ParseProcesses(string nvidiaSmiOutput)
    {
        var names = new List<string>();
        bool inTable = false;
        foreach (var line in nvidiaSmiOutput.Split('\n'))
        {
            if (line.Contains("Processes:")) { inTable = true; continue; }
            if (!inTable) continue;
            var m = Row.Match(line.TrimEnd('\r'));
            if (!m.Success) continue;
            var name = m.Groups[1].Value.Split('\\').Last();
            if (name != "N/A") names.Add(name);
        }
        return names;
    }

    public static (int Code, string Out) Run(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args)
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
        var err = p.StandardError.ReadToEndAsync();
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o + err.Result);
    }
}
