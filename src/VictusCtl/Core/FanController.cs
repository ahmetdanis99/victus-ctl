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
    public event Action<string>? Error;

    public void Tick()
    {
        if (Failed) return;
        try { TickCore(); }
        catch (Exception ex)
        {
            Failed = true;
            Error?.Invoke(ex.Message);
        }
    }

    void TickCore()
    {
        var r = hw.Read();
        double? raw = r.CpuTemp is null ? null : Math.Max(r.CpuTemp.Value, r.GpuTemp ?? r.CpuTemp.Value);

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
        var percent = ManualPercent ?? curves(Curve).PercentFor(eff);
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
