using System.Management;
using VictusCtl.Core;

namespace VictusCtl.Hardware;

public class VictusHardware : IHardware
{
    private readonly Sensors _sensors = new();
    private readonly string? _nvidiaId;

    public VictusHardware()
    {
        using var s = new ManagementObjectSearcher(@"SELECT PNPDeviceID FROM Win32_PnPEntity WHERE PNPClass = 'Display' AND PNPDeviceID LIKE 'PCI\\VEN_10DE%'"); // NVIDIA also exposes an HDMI audio device (probe 2026-12-21)
        _nvidiaId = s.Get().Cast<ManagementObject>().Select(o => (string?)o["PNPDeviceID"]).FirstOrDefault();
        DgpuOn = _nvidiaId != null && Status() == "OK";
    }

    private string? Status()
    {
        using var s = new ManagementObjectSearcher($"SELECT Status FROM Win32_PnPEntity WHERE PNPDeviceID = '{_nvidiaId!.Replace("\\", "\\\\")}'");
        return s.Get().Cast<ManagementObject>().Select(o => (string?)o["Status"]).FirstOrDefault();
    }

    public int MaxFanLevel => BiosCodes.MaxFanLevelFallback;
    public bool DgpuOn { get; private set; }

    public SensorReading Read() => _sensors.Read(DgpuOn);

    public (int Cpu, int Gpu) FanRpm()
    {
        var d = HpBios.Call(BiosCodes.Command, BiosCodes.FanSpeedGet, Array.Empty<byte>(), 128).Data;
        return (d[0] * 100, d[1] * 100);
    }

    public void SetFanLevel(int cpu, int gpu) =>
        HpBios.Call(BiosCodes.Command, BiosCodes.FanLevelSet, new[] { (byte)cpu, (byte)gpu }, 0);

    public void SetMaxFan(bool on) =>
        HpBios.Call(BiosCodes.Command, BiosCodes.MaxFanSet, new byte[] { (byte)(on ? 1 : 0) }, 0);

    // shortcut: a real "back to BIOS auto" command is unverified; level 0 stopped the fans at 100 °C (2026-12-21).
    // Until a safe release is verified, releasing means max fan.
    public void ReleaseFanControl()
    {
        try { SetMaxFan(true); } catch { }
    }

    public void SetThermalPolicy(ThermalPolicy p)
    {
        byte mode = p switch
        {
            ThermalPolicy.Performance => BiosCodes.ThermalPerformance,
            ThermalPolicy.Quiet => BiosCodes.ThermalQuiet,
            _ => BiosCodes.ThermalDefault,
        };
        HpBios.Call(BiosCodes.Command, BiosCodes.ThermalSet, new byte[] { 0xFF, mode, 0, 0 }, 0);
    }

    public void SetDgpu(bool on)
    {
        if (_nvidiaId == null) throw new InvalidOperationException("NVIDIA device not found");
        var r = GpuSwitch.Run("pnputil", $"{(on ? "/enable-device" : "/disable-device")} \"{_nvidiaId}\"");
        if (r.Code != 0) throw new InvalidOperationException($"pnputil failed ({r.Code}): {r.Out}");
        DgpuOn = on;
    }

    public IReadOnlyList<string> DgpuProcesses()
    {
        try { return GpuSwitch.ParseProcesses(GpuSwitch.Run(@"C:\Windows\System32\nvidia-smi.exe", "").Out); }
        catch { return Array.Empty<string>(); }
    }

    public void SetPowerPlan(PowerPlanKind k) => PowerPlan.Set(k);
}
