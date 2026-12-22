using VictusCtl.Hardware;

namespace VictusCtl.Core;

public class FanController(IHardware hw, Func<CurveKind, FanCurve> curves)
{
    const double SafetyOn = 95, SafetyOff = 85, Hysteresis = 4;
    static readonly TimeSpan Resend = TimeSpan.FromSeconds(60);

    const double LoadAlpha = 0.25;
    double? cpuLoad, gpuLoad;
    bool safety;
    bool clearMax; // after a release (max fan on) the curve has no effect until max fan is cleared
    int? lastLevel;
    bool wasManual;
    double raiseTemp;
    DateTime lastSent;

    public CurveKind Curve { get; set; } = CurveKind.Normal;
    /// <summary>null = Auto (curve), 100 = Max, otherwise a fixed speed.</summary>
    public int? ManualPercent { get; set; }
    public const int Max = 100;
    /// <summary>The hotkey's step: Max ↔ Auto (from a fixed speed it goes to Max first).</summary>
    public static int? ToggleMax(int? manual) => manual == Max ? null : Max;
    public bool Failed { get; private set; }
    public bool InSafety => safety;
    public double? LastEffectiveTemp { get; private set; }
    public SensorReading? LastReading { get; private set; }
    public event Action<string>? Error;

    /// <summary>Send the current level on the next tick even if unchanged (after a thermal-policy write re-arms the BIOS).</summary>
    public void ForceResend() => lastSent = DateTime.MinValue;

    /// <summary>Call when fan control (re)starts: fans may still be at max from an earlier release.</summary>
    public void Reset()
    {
        safety = false;
        lastLevel = null;
        LastEffectiveTemp = null;
        Failed = false;
        clearMax = true;
        CurrentFloor = MinPercent;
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

    // Level 0 stopped the fans at 100 °C (2026-12-21), so it is allowed only below StopBelow (with hysteresis).
    const double MinPercent = 20, StopBelow = 50, StopOff = 46;
    /// <summary>0 or 20; starts at 20 (conservative) until a reading below 46 °C.</summary>
    public double CurrentFloor { get; private set; } = MinPercent;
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

        // Smooth load (EMA, ~8 s at 2 s ticks): a single burst must not surge the fans. Temperature stays raw.
        cpuLoad = cpuLoad is double c0 ? c0 + LoadAlpha * (r.CpuLoad - c0) : r.CpuLoad;
        gpuLoad = gpuLoad is double g0 ? g0 + LoadAlpha * (r.GpuLoad - g0) : r.GpuLoad;
        var eff = curves(Curve).EffectiveTemp(r with { CpuLoad = cpuLoad.Value, GpuLoad = gpuLoad.Value });
        LastEffectiveTemp = eff;
        // Smart floor on the raw (not load-boosted) temp: 20 % from 50 °C, back to 0 % only below 46 °C.
        if (raw >= StopBelow) CurrentFloor = MinPercent;
        else if (raw < StopOff) CurrentFloor = 0;
        var manual = ManualPercent; // read once: the UI thread can change it mid-tick
        if (manual is null && wasManual) lastLevel = null; // back to Auto: hysteresis must not hold the manual speed
        wasManual = manual is not null;
        var percent = Math.Max(manual ?? curves(Curve).PercentFor(eff), CurrentFloor);
        var level = percent <= 0 ? 0
            : Math.Max(Math.Max(1, hw.MinFanLevel), (int)Math.Round(percent / 100 * hw.MaxFanLevel, MidpointRounding.AwayFromZero));

        if (manual is null && lastLevel is int last && level < last && eff > raiseTemp - Hysteresis)
            level = last;
        else if (lastLevel is null || level != lastLevel)
            raiseTemp = eff;

        if (level == lastLevel && DateTime.UtcNow - lastSent < Resend) return;
        hw.SetFanLevel(level, level);
        lastLevel = level;
        lastSent = DateTime.UtcNow;
    }
}
