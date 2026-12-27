using System.Diagnostics;
using System.Management;
using VictusCtl.Core;

namespace VictusCtl.Hardware;

internal class Sensors
{
    private const string NvidiaSmi = @"C:\Windows\System32\nvidia-smi.exe";
    // Not "% Processor Utility": it scales by clock speed, so 45 % busy at 60 % clock read as 27 %, and turbo read too high.
    private readonly PerformanceCounter _cpu = new("Processor Information", "% Processor Time", "_Total");

    // BIOS temperature query returns 0 on this laptop; the ACPI thermal zone tracks the CPU package (±1.1 °C vs Argus, 2026-12-21).
    // shortcut: assumes the first thermal zone is the CPU one (only \_TZ.THRM exists here); pick by name if a model has several.
    private readonly ManagementObjectSearcher _tz = new("SELECT HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation");

    public Sensors() => _cpu.NextValue(); // first sample is always 0

    /// <summary>Thermal zone reports tenths of a kelvin; 0 means no reading.</summary>
    internal static double? ThermalZoneCelsius(uint tenthsKelvin) => tenthsKelvin == 0 ? null : tenthsKelvin / 10.0 - 273.15;

    public SensorReading Read(bool dgpuOn)
    {
        double load = Math.Clamp(_cpu.NextValue(), 0, 100);
        double? cpuT = null;
        try { cpuT = ThermalZoneCelsius(Convert.ToUInt32(_tz.Get().Cast<ManagementObject>().First()["HighPrecisionTemperature"])); } catch { }
        double? gpuT = null; double gpuL = 0;
        if (dgpuOn)
        {
            try
            {
                // shortcut: spawns a process every 2 s (~30 ms); switch to NVML P/Invoke if CPU idle target is missed.
                var r = GpuSwitch.Run(NvidiaSmi, "--query-gpu=temperature.gpu,utilization.gpu --format=csv,noheader,nounits");
                if (r.Code == 0 && ParseNvidiaSmi(r.Out) is { } g) { gpuT = g.Temp; gpuL = g.Load; }
            }
            catch { gpuT = null; gpuL = 0; }
        }
        return new SensorReading(cpuT, gpuT, load, gpuL);
    }

    /// <summary>"38.84, 0" → (38.84, 0). nvidia-smi always uses '.', so parse invariant (tr-TR reads it as 3884).</summary>
    internal static (double Temp, double Load)? ParseNvidiaSmi(string output)
    {
        var f = output.Split(',');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        const System.Globalization.NumberStyles st = System.Globalization.NumberStyles.Float;
        return f.Length >= 2 && double.TryParse(f[0].Trim(), st, inv, out var t) && double.TryParse(f[1].Trim(), st, inv, out var l)
            ? (t, l) : null;
    }
}
