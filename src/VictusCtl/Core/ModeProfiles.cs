namespace VictusCtl.Core;

public static class ModeProfiles
{
    public static ModeProfile For(Mode m) => m switch
    {
        Mode.Eco => new(ThermalPolicy.Quiet, false, CurveKind.Quiet, PowerPlanKind.Saver),
        Mode.Quiet => new(ThermalPolicy.Quiet, true, CurveKind.Quiet, PowerPlanKind.Balanced),
        Mode.Default => new(ThermalPolicy.Default, true, CurveKind.Normal, PowerPlanKind.Balanced),
        Mode.Performance => new(ThermalPolicy.Performance, true, CurveKind.Aggressive, PowerPlanKind.HighPerformance),
        _ => throw new ArgumentOutOfRangeException(nameof(m)),
    };
}
