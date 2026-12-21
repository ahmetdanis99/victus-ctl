using VictusCtl.Hardware;

namespace VictusCtl.Core;

public class FanController(IHardware hw, Func<CurveKind, FanCurve> curves)
{
    const double SafetyOn = 95, SafetyOff = 85, Hysteresis = 4;
    static readonly TimeSpan Resend = TimeSpan.FromSeconds(60);

    bool safety;
    bool clearMax; // after a release (max fan on) the curve has no effect until max fan is cleared
    int? lastLevel;
    double raiseTemp;
    DateTime lastSent;

    public CurveKind Curve { get; set; } = CurveKind.Normal;
    public int? ManualPercent { get; set; }
    public bool Failed { get; private set; }
    public bool InSafety => safety;
    public double? LastEffectiveTemp { get; private set; }
    public SensorReading? LastReading { get; private set; }
    public event Action<string>? Error;

    /// <summary>Call when fan control (re)starts: fans may still be at max from an earlier release.</summary>
    public void Reset()
    {
        safety = false;
        lastLevel = null;
        LastEffectiveTemp = null;
        Failed = false;
        clearMax = true;
    }

    public void Tick()
    {
        if (Failed) return;
        try { TickCore(); }
        catch (Exception ex)
        {
            Failed = true;
            Error?.Invoke(ex.Message);
            try { hw.SetMaxFan(true); } catch { } // never leave fans at an unknown low level
        }
    }

    // Floor for every level we send, curve or manual: level 0 stopped the fans at 100 °C (2026-12-21).
    const double MinPercent = 20;
    static bool Plausible(double? t) => t is > 0 and < 120; // BIOS returned 0 °C on real hardware

    void TickCore()
    {
        var r = hw.Read();
        LastReading = r;
        double? cpu = Plausible(r.CpuTemp) ? r.CpuTemp : null;
        double? gpu = Plausible(r.GpuTemp) ? r.GpuTemp : null;
        double? raw = cpu is null ? null : Math.Max(cpu.Value, gpu ?? cpu.Value);

        if (raw is null || (!safety && raw >= SafetyOn))
        {
            if (!safety) { hw.SetMaxFan(true); safety = true; }
            return;
        }
        if (safety)
        {
            if (raw >= SafetyOff) return;
            hw.SetMaxFan(false);
            safety = false;
            clearMax = false;
            lastLevel = null;
        }
        if (clearMax)
        {
            hw.SetMaxFan(false);
            clearMax = false;
        }

        var eff = curves(Curve).EffectiveTemp(r);
        LastEffectiveTemp = eff;
        var percent = Math.Max(ManualPercent ?? curves(Curve).PercentFor(eff), MinPercent);
        var level = Math.Max(1, (int)Math.Round(percent / 100 * hw.MaxFanLevel, MidpointRounding.AwayFromZero));

        if (ManualPercent is null && lastLevel is int last && level < last && eff > raiseTemp - Hysteresis)
            level = last;
        else if (lastLevel is null || level != lastLevel)
            raiseTemp = eff;

        if (level == lastLevel && DateTime.UtcNow - lastSent < Resend) return;
        hw.SetFanLevel(level, level);
        lastLevel = level;
        lastSent = DateTime.UtcNow;
    }
}
