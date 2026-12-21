using VictusCtl.Core;

namespace VictusCtl.Tests;

public class ConfigFanControlTests
{
    // Fan control stays off until fan commands are verified safely (fans stopped at 100 °C on 2026-12-21).
    [Fact] public void FanControl_IsOffByDefault() => Assert.False(new Config().FanControl);

    [Fact] public void FanControl_MissingFromOldFile_IsOff()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vc-{Guid.NewGuid()}.json");
        File.WriteAllText(path, "{\"Mode\":\"Eco\"}");
        try { Assert.False(Config.Load(path).FanControl); }
        finally { File.Delete(path); }
    }
}

public class ConfigTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "victus-test-" + Guid.NewGuid());
    string P => Path.Combine(dir, "config.json");
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    [Fact] public void Load_MissingFile_ReturnsDefaults()
    {
        var c = Config.Load(P);
        Assert.Equal(Mode.Default, c.Mode);
        Assert.Equal(3, c.Curves.Count);
    }

    [Fact] public void SaveThenLoad_RoundTrips()
    {
        new Config { Mode = Mode.Eco, ManualPercent = 40 }.Save(P);
        var c = Config.Load(P);
        Assert.Equal(Mode.Eco, c.Mode);
        Assert.Equal(40, c.ManualPercent);
    }

    [Fact] public void Load_CorruptFile_ReturnsDefaults()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(P, "{not json");
        Assert.Equal(Mode.Default, Config.Load(P).Mode);
        Assert.DoesNotContain("not json", File.ReadAllText(P));
        Assert.Equal(Mode.Default, Config.Load(P).Mode); // rewritten file parses
    }

    [Fact] public void Load_CurveWithUnsortedPoints_IsSorted()
    {
        var c = new Config();
        c.Curves[CurveKind.Quiet] = new() { new[] { 80.0, 60 }, new[] { 50.0, 0 }, new[] { 90.0, 100 }, new[] { 60.0, 25 }, new[] { 70.0, 40 } };
        c.Save(P);
        var l = Config.Load(P);
        Assert.Equal(50, l.Curves[CurveKind.Quiet][0][0]);
        Assert.Equal(0, l.Curves[CurveKind.Quiet][0][1]);
    }

    static List<double[]> Pts(params (double t, double p)[] a) => a.Select(x => new[] { x.t, x.p }).ToList();
    static List<double[]> Good() => Pts((30, 0), (40, 10), (60, 25), (80, 60), (90, 100));

    [Fact] public void IsValidCurve_Valid() => Assert.True(Config.IsValidCurve(Good()));
    [Fact] public void IsValidCurve_DefaultsValid()
    {
        foreach (var k in Enum.GetValues<CurveKind>()) Assert.True(Config.IsValidCurve(Config.DefaultCurve(k)));
    }
    [Fact] public void IsValidCurve_FourPoints() => Assert.False(Config.IsValidCurve(Good().Take(4).ToList()));
    [Fact] public void IsValidCurve_EqualTemps() => Assert.False(Config.IsValidCurve(Pts((30, 0), (40, 10), (40, 25), (80, 60), (90, 100))));
    [Fact] public void IsValidCurve_DecreasingPercent() => Assert.False(Config.IsValidCurve(Pts((30, 0), (40, 30), (60, 25), (80, 60), (90, 100))));
    [Fact] public void IsValidCurve_Temp25() => Assert.False(Config.IsValidCurve(Pts((25, 0), (40, 10), (60, 25), (80, 60), (90, 100))));
    [Fact] public void IsValidCurve_NaN() => Assert.False(Config.IsValidCurve(Pts((30, 0), (40, double.NaN), (60, 25), (80, 60), (90, 100))));

    [Fact] public void Load_InvalidCurve_FallsBackToDefault()
    {
        var c = new Config();
        c.Curves[CurveKind.Quiet] = Pts((50, 0), (80, 60));
        c.Save(P);
        var l = Config.Load(P);
        Assert.Equal(Config.DefaultCurve(CurveKind.Quiet).Select(p => p[0]), l.Curves[CurveKind.Quiet].Select(p => p[0]));
        Assert.Equal(5, l.Curves[CurveKind.Quiet].Count);
    }
}
