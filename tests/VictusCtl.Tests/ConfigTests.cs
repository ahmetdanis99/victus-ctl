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
        c.Curves[CurveKind.Quiet] = new() { new[] { 80.0, 60 }, new[] { 50.0, 0 } };
        c.Save(P);
        var l = Config.Load(P);
        Assert.Equal(50, l.Curves[CurveKind.Quiet][0][0]);
    }
}
