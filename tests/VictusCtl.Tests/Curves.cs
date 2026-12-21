using VictusCtl.Core;

namespace VictusCtl.Tests;

public static class Curves
{
    static readonly Config Cfg = new();
    public static FanCurve Quiet => Cfg.CurveFor(CurveKind.Quiet);
    public static FanCurve Normal => Cfg.CurveFor(CurveKind.Normal);
    public static FanCurve Aggressive => Cfg.CurveFor(CurveKind.Aggressive);
    public static FanCurve For(CurveKind k) => Cfg.CurveFor(k);
}
