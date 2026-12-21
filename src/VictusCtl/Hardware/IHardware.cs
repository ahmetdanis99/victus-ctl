using VictusCtl.Core;

namespace VictusCtl.Hardware;

/// <summary>Temperatures in °C (null = unreadable), loads 0–100.</summary>
public record SensorReading(double? CpuTemp, double? GpuTemp, double CpuLoad, double GpuLoad);

public interface IHardware
{
    SensorReading Read();
    (int Cpu, int Gpu) FanRpm();
    int MaxFanLevel { get; }
    /// <summary>Lowest level a running fan is sent (0 = no minimum). Level 0 (stop) is still allowed below 46 °C.</summary>
    int MinFanLevel { get; }
    void SetFanLevel(int cpu, int gpu);
    void SetMaxFan(bool on);
    void ReleaseFanControl();
    void SetThermalPolicy(ThermalPolicy p);
    bool DgpuOn { get; }
    void SetDgpu(bool on);
    IReadOnlyList<string> DgpuProcesses();
    void SetPowerPlan(PowerPlanKind k);
}
