namespace VictusCtl.Core;

public enum Mode { Eco, Quiet, Default, Performance }

public enum ThermalPolicy { Quiet, Default, Performance }

public enum CurveKind { Quiet, Normal, Aggressive }

public enum PowerPlanKind { Saver, Balanced, HighPerformance }

[Flags]
public enum Modifiers { None = 0, Shift = 1, Ctrl = 2, Alt = 4, NumDivide = 8 }

public record ModeProfile(ThermalPolicy Policy, bool DgpuOn, CurveKind Curve, PowerPlanKind Plan);
