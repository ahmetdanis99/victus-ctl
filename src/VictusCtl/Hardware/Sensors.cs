using System.Diagnostics;
using VictusCtl.Core;

namespace VictusCtl.Hardware;

internal class Sensors
{
    private const string NvidiaSmi = @"C:\Windows\System32\nvidia-smi.exe";
    private readonly PerformanceCounter _cpu = new("Processor Information", "% Processor Utility", "_Total");

    public Sensors() => _cpu.NextValue(); // first sample is always 0

    public SensorReading Read(bool dgpuOn)
    {
        double load = Math.Clamp(_cpu.NextValue(), 0, 100);
        double? cpuT = null;
        try { cpuT = HpBios.Call(BiosCodes.Command, BiosCodes.Temperature, new byte[] { 1 }, 4).Data[0]; } catch { }
        double? gpuT = null; double gpuL = 0;
        if (dgpuOn)
        {
            try
            {
                // shortcut: spawns a process every 2 s (~30 ms); switch to NVML P/Invoke if CPU idle target is missed.
                var r = GpuSwitch.Run(NvidiaSmi, "--query-gpu=temperature.gpu,utilization.gpu --format=csv,noheader,nounits");
                var f = r.Out.Split(',');
                if (r.Code == 0 && f.Length >= 2) { gpuT = double.Parse(f[0].Trim()); gpuL = double.Parse(f[1].Trim()); }
            }
            catch { gpuT = null; gpuL = 0; }
        }
        return new SensorReading(cpuT, gpuT, load, gpuL);
    }
}
