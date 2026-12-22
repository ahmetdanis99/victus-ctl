using VictusCtl.Core;
using VictusCtl.Hardware;

namespace VictusCtl.Tests;

public class FakeHardware : IHardware
{
    public List<string> Calls { get; } = new();
    public SensorReading Reading { get; set; } = new(50, null, 0, 0);
    public int MaxFanLevel => 50;
    public int MinFanLevelValue { get; set; }
    public int MinFanLevel => MinFanLevelValue;
    public bool DgpuOn { get; set; } = true;
    public List<string> Processes { get; } = new();
    public bool ThrowOnSetFanLevel { get; set; }
    public TaskCompletionSource? DgpuGate { get; set; }

    public SensorReading Read() => Reading;
    public (int Cpu, int Gpu) FanRpm() => (0, 0);
    public void SetFanLevel(int cpu, int gpu)
    {
        if (ThrowOnSetFanLevel) throw new InvalidOperationException("boom");
        Calls.Add($"SetFanLevel({cpu},{gpu})");
    }
    public void SetMaxFan(bool on) => Calls.Add($"SetMaxFan({on})");
    public void ReleaseFanControl() => Calls.Add("ReleaseFanControl");
    public void SetThermalPolicy(ThermalPolicy p) => Calls.Add($"SetThermalPolicy({p})");
    public void SetDgpu(bool on)
    {
        DgpuGate?.Task.Wait();
        if (DgpuOn == on) return; // same contract as VictusHardware: no-op when already right
        DgpuOn = on;
        Calls.Add($"SetDgpu({on})");
    }
    public IReadOnlyList<string> DgpuProcesses() => Processes;
    public void SetPowerPlan(PowerPlanKind k) => Calls.Add($"SetPowerPlan({k})");
}
