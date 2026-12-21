using VictusCtl.Hardware;

namespace VictusCtl.Core;

public class FanController(IHardware hw, Func<CurveKind, FanCurve> curves)
{
    const double SafetyOn = 95, SafetyOff = 85, Hysteresis = 4;
    static readonly TimeSpan Resend = TimeSpan.FromSeconds(60);

    bool safety;
    int? lastLevel;
    double raiseTemp;
    DateTime lastSent;

    public CurveKind Curve { get; set; } = CurveKind.Normal;
    public int? ManualPercent { get; set; }
    public bool Failed { get; private set; }
    public bool InSafety => safety;
    public double? LastEffectiveTemp { get; private set; }
    public event Action<string>? Error;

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

    const double MinManualPercent = 20;
    static bool Plausible(double? t) => t is > 0 and < 120; // BIOS returned 0 °C on real hardware

    void TickCore()
    {
        var r = hw.Read();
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
            lastLevel = null;
        }

        var eff = curves(Curve).EffectiveTemp(r);
        LastEffectiveTemp = eff;
        var percent = ManualPercent is int m ? Math.Max(m, MinManualPercent) : curves(Curve).PercentFor(eff);
        var level = (int)Math.Round(percent / 100 * hw.MaxFanLevel, MidpointRounding.AwayFromZero);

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
