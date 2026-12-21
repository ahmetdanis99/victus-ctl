using System.Text.Json;
using VictusCtl.Core;
using VictusCtl.Hardware;
using VictusCtl.UI;
using Xunit;

namespace VictusCtl.Tests;

public class BridgeTests
{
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
    [InlineData("{\"type\":\"fanManual\",\"percent\":5}", 20)]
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
            "effectiveTemp", "startWithWindows", "blockHub"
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
