using VictusCtl.Hardware;

namespace VictusCtl.Core;

public class FanCurve
{
    readonly (double Temp, double Percent)[] points;
    readonly double loadWeight;

    public FanCurve(IReadOnlyList<(double Temp, double Percent)> points, double loadWeight)
    {
        this.points = points.OrderBy(p => p.Temp).ToArray();
        this.loadWeight = loadWeight;
    }

    public double EffectiveTemp(SensorReading r) =>
        Math.Max(r.CpuTemp ?? 0, r.GpuTemp ?? r.CpuTemp ?? 0) + loadWeight * Math.Max(r.CpuLoad, r.GpuLoad);

    public double PercentFor(double t)
    {
        if (t <= points[0].Temp) return points[0].Percent;
        for (var i = 1; i < points.Length; i++)
        {
            if (t > points[i].Temp) continue;
            var (t0, p0) = points[i - 1];
            var (t1, p1) = points[i];
            return p0 + (p1 - p0) * (t - t0) / (t1 - t0);
        }
        return points[^1].Percent;
    }
}
