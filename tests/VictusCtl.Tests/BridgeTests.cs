using System.Text.Json;
using VictusCtl.Core;
using VictusCtl.Hardware;
using VictusCtl.UI;
using Xunit;

namespace VictusCtl.Tests;

public class BridgeTests
{
    [Fact]
    public void Parse_OpenWindow() => Assert.Equal("openWindow", Bridge.Parse("{\"type\":\"openWindow\"}")!.Type);

    [Fact]
    public void Parse_Logo_KnownOnly()
    {
        Assert.Equal("victus", Bridge.Parse("{\"type\":\"logo\",\"logo\":\"victus\"}")!.Logo);
        Assert.Equal("gauge", Bridge.Parse("{\"type\":\"logo\",\"logo\":\"gauge\"}")!.Logo);
        Assert.Null(Bridge.Parse("{\"type\":\"logo\",\"logo\":\"..\\\\evil\"}"));
        Assert.Null(Bridge.Parse("{\"type\":\"logo\"}"));
    }

    [Fact]
    public void State_CarriesLogo()
    {
        var s = new PanelSnapshot(Mode.Default, new SensorReading(50, 40, 10, 5), true, false, null, false, null, (0, 0),
            new List<double[]>(), null, false, true, Logo: "victus");
        Assert.Equal("victus", JsonDocument.Parse(Bridge.ToStateJson(s)).RootElement.GetProperty("logo").GetString());
    }

    [Fact]
    public void Config_DefaultLogoIsOurs() => Assert.Equal("gauge", new Config().Logo);

    [Theory]
    [InlineData("60", 60)]
    [InlineData("0", 20)]    // never invisible
    [InlineData("500", 100)]
    public void HudOpacity_IsClamped(string sent, int expected) =>
        Assert.Equal(expected, Bridge.Parse($"{{\"type\":\"hudOpacity\",\"percent\":{sent}}}")!.Percent);

    [Fact]
    public void HudOpacity_NeedsANumber() => Assert.Null(Bridge.Parse("{\"type\":\"hudOpacity\",\"percent\":null}"));

    [Fact]
    public void HubOff_RoundTrips()
    {
        Assert.True(Bridge.Parse("{\"type\":\"hubOff\",\"on\":true}")!.On);
        var s = new PanelSnapshot(Mode.Default, new SensorReading(50, 40, 10, 5), true, false, null, false, null, (0, 0),
            new List<double[]>(), null, false, true, HubOff: true);
        Assert.True(JsonDocument.Parse(Bridge.ToStateJson(s)).RootElement.GetProperty("hubOff").GetBoolean());
    }

    [Fact]
    public void Parse_Mode_Valid()
    {
        var c = Bridge.Parse("{\"type\":\"mode\",\"mode\":\"Eco\"}");
        Assert.NotNull(c);
        Assert.Equal("mode", c!.Type);
        Assert.Equal(Mode.Eco, c.Mode);
    }

    [Theory]
    [InlineData("{x")]
    [InlineData("{\"type\":\"nuke\"}")]
    [InlineData("{\"type\":\"mode\",\"mode\":\"Turbo\"}")]
    [InlineData("{\"type\":\"mode\"}")]
    [InlineData("[]")]
    [InlineData("")]
    public void Parse_Garbage_ReturnsNull(string json) => Assert.Null(Bridge.Parse(json));

    [Theory]
    [InlineData("{\"type\":\"fanManual\",\"percent\":-5}", 0)]
    [InlineData("{\"type\":\"fanManual\",\"percent\":0}", 0)]
    [InlineData("{\"type\":\"fanManual\",\"percent\":150}", 100)]
    [InlineData("{\"type\":\"fanManual\",\"percent\":60}", 60)]
    [InlineData("{\"type\":\"fanManual\",\"percent\":null}", null)]
    public void Parse_FanManual_Clamps(string json, int? expected)
    {
        var c = Bridge.Parse(json);
        Assert.NotNull(c);
        Assert.Equal("fanManual", c!.Type);
        Assert.Equal(expected, c.Percent);
    }

    [Fact]
    public void Parse_Curve_Valid()
    {
        var c = Bridge.Parse("{\"type\":\"curve\",\"kind\":\"Quiet\",\"points\":[[30,0],[40,10],[60,25],[80,60],[90,100]]}");
        Assert.NotNull(c);
        Assert.Equal("curve", c!.Type);
        Assert.Equal(CurveKind.Quiet, c.Kind);
        Assert.Equal(5, c.Points!.Length);
        Assert.Equal(new[] { 60.0, 25.0 }, c.Points[2]);
    }

    [Theory]
    [InlineData("{\"type\":\"curve\",\"kind\":\"Quiet\",\"points\":[[30,0],[40,10],[60,25],[80,60]]}")]
    [InlineData("{\"type\":\"curve\",\"kind\":\"Quiet\",\"points\":[[30,0],[40,10],[35,25],[80,60],[90,100]]}")]
    [InlineData("{\"type\":\"curve\",\"kind\":\"Quiet\",\"points\":[[30,0],[40,\"x\"],[60,25],[80,60],[90,100]]}")]
    [InlineData("{\"type\":\"curve\",\"kind\":\"Quiet\",\"points\":[[30,0],[40,null],[60,25],[80,60],[90,100]]}")]
    [InlineData("{\"type\":\"curve\",\"kind\":\"quiet\",\"points\":[[30,0],[40,10],[60,25],[80,60],[90,100]]}")]
    [InlineData("{\"type\":\"curve\",\"kind\":\"Turbo\",\"points\":[[30,0],[40,10],[60,25],[80,60],[90,100]]}")]
    [InlineData("{\"type\":\"curve\",\"points\":[[30,0],[40,10],[60,25],[80,60],[90,100]]}")]
    [InlineData("{\"type\":\"curve\",\"kind\":\"Quiet\"}")]
    public void Parse_Curve_Invalid_ReturnsNull(string json) => Assert.Null(Bridge.Parse(json));

    [Fact]
    public void Parse_CurveReset()
    {
        var c = Bridge.Parse("{\"type\":\"curveReset\",\"kind\":\"Aggressive\"}");
        Assert.Equal(CurveKind.Aggressive, c!.Kind);
        Assert.Null(Bridge.Parse("{\"type\":\"curveReset\"}"));
        Assert.Null(Bridge.Parse("{\"type\":\"curveReset\",\"kind\":\"x\"}"));
    }

    [Fact]
    public void ToState_HasCurvesAndFloor()
    {
        var curves = new Dictionary<CurveKind, List<double[]>>
        {
            [CurveKind.Quiet] = Config.DefaultCurve(CurveKind.Quiet),
            [CurveKind.Normal] = Config.DefaultCurve(CurveKind.Normal),
        };
        var s = Snap(new SensorReading(50, 50, 1, 1)) with { FanCurves = curves, ActiveCurve = CurveKind.Normal };
        using var doc = JsonDocument.Parse(Bridge.ToStateJson(s));
        var r = doc.RootElement;
        Assert.Equal(5, r.GetProperty("fanCurves").GetProperty("Quiet").GetArrayLength());
        Assert.Equal("Normal", r.GetProperty("activeCurve").GetString());
        Assert.Equal(50, r.GetProperty("fanFloor").GetProperty("stopBelow").GetDouble());
        Assert.Equal(20, r.GetProperty("fanFloor").GetProperty("floor").GetDouble());
    }

    [Fact]
    public void ToState_NullFanCurves_FallsBackToFanCurve()
    {
        using var doc = JsonDocument.Parse(Bridge.ToStateJson(Snap(new SensorReading(50, 50, 1, 1))));
        var r = doc.RootElement;
        Assert.Equal(2, r.GetProperty("fanCurves").GetProperty("Normal").GetArrayLength());
    }

    [Fact]
    public void Parse_Null_ReturnsNull() => Assert.Null(Bridge.Parse(null!));

    [Fact]
    public void Parse_NonNumericPercent_ReturnsNull() =>
        Assert.Null(Bridge.Parse("{\"type\":\"fanManual\",\"percent\":\"abc\"}"));

    [Fact]
    public void Parse_MissingPercent_ReturnsNull() =>
        Assert.Null(Bridge.Parse("{\"type\":\"fanManual\"}"));

    [Fact]
    public void ToState_NaNLoad_IsZero()
    {
        var json = Bridge.ToStateJson(Snap(new SensorReading(50, 50, double.NaN, double.PositiveInfinity)));
        Assert.Contains("\"cpuLoad\":0,", json);
        Assert.Contains("\"gpuLoad\":0,", json);
    }

    [Fact]
    public void ToState_NonFiniteCurvePoint_Dropped()
    {
        var s = Snap(new SensorReading(50, 50, 1, 1)) with
        {
            FanCurve = new List<double[]> { new[] { 45.0, 20.0 }, new[] { double.NaN, 50.0 }, new[] { 88.0, 100.0 } }
        };
        using var doc = JsonDocument.Parse(Bridge.ToStateJson(s));
        Assert.Equal(2, doc.RootElement.GetProperty("fanCurve").GetArrayLength());
    }

    [Fact]
    public void Parse_Toggle_NeedsBool()
    {
        Assert.Null(Bridge.Parse("{\"type\":\"autostart\"}"));
        Assert.Null(Bridge.Parse("{\"type\":\"blockHub\",\"on\":\"yes\"}"));
        var c = Bridge.Parse("{\"type\":\"fanControl\",\"on\":true}");
        Assert.True(c!.On);
        Assert.Equal("hide", Bridge.Parse("{\"type\":\"hide\"}")!.Type);
        Assert.Equal("ready", Bridge.Parse("{\"type\":\"ready\"}")!.Type);
    }

    static PanelSnapshot Snap(SensorReading r) => new(
        Mode.Default, r, true, false, null, false, null, (4400, 4800),
        new List<double[]> { new[] { 45.0, 20.0 }, new[] { 88.0, 100.0 } },
        72.44, false, true);

    [Fact]
    public void ToState_NullTemps_SerializesNull()
    {
        var json = Bridge.ToStateJson(Snap(new SensorReading(0, null, 10, 0)));
        Assert.Contains("\"cpuTemp\":null,\"gpuTemp\":null", json);
    }

    [Fact]
    public void ToState_HasAllKeys()
    {
        var json = Bridge.ToStateJson(Snap(new SensorReading(81.34, 55, 63.6, 3)));
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string[] keys =
        {
            "type", "mode", "cpuTemp", "gpuTemp", "cpuLoad", "gpuLoad", "dgpuOn", "fanControl",
            "fanManualPercent", "fanSafety", "fanError", "cpuRpm", "gpuRpm", "fanCurve",
            "effectiveTemp", "startWithWindows", "blockHub", "fanCurves", "activeCurve", "fanFloor"
        };
        foreach (var k in keys) Assert.True(root.TryGetProperty(k, out _), k);
        Assert.Equal("state", root.GetProperty("type").GetString());
        Assert.Equal("Default", root.GetProperty("mode").GetString());
        Assert.Equal(81.3, root.GetProperty("cpuTemp").GetDouble());
        Assert.Equal(64, root.GetProperty("cpuLoad").GetInt32());
        Assert.Equal(72.4, root.GetProperty("effectiveTemp").GetDouble());
        Assert.Equal(2, root.GetProperty("fanCurve").GetArrayLength());
    }
}
