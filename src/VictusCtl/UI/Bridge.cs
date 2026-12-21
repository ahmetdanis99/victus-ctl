using System.Text.Json;
using VictusCtl.Core;
using VictusCtl.Hardware;

namespace VictusCtl.UI;

public record PanelCommand(string Type, Mode? Mode = null, bool? On = null, int? Percent = null);

public record PanelSnapshot(
    Mode Mode, SensorReading Reading, bool DgpuOn, bool FanControl, int? FanManualPercent,
    bool FanSafety, string? FanError, (int Cpu, int Gpu) Rpm, IReadOnlyList<double[]> FanCurve,
    double? EffectiveTemp, bool StartWithWindows, bool BlockHub);

public static class Bridge
{
    public static PanelCommand? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("type", out var t) || t.ValueKind != JsonValueKind.String) return null;
            var type = t.GetString()!;
            switch (type)
            {
                case "ready":
                case "hide":
                    return new PanelCommand(type);
                case "mode":
                    if (!root.TryGetProperty("mode", out var m) || m.ValueKind != JsonValueKind.String) return null;
                    var name = m.GetString();
                    foreach (var v in Enum.GetValues<Mode>())
                        if (v.ToString() == name) return new PanelCommand(type, Mode: v);
                    return null;
                case "fanControl":
                case "autostart":
                case "blockHub":
                    if (!root.TryGetProperty("on", out var o) ||
                        (o.ValueKind != JsonValueKind.True && o.ValueKind != JsonValueKind.False)) return null;
                    return new PanelCommand(type, On: o.GetBoolean());
                case "fanManual":
                    if (!root.TryGetProperty("percent", out var p)) return null;
                    if (p.ValueKind == JsonValueKind.Null) return new PanelCommand(type);
                    if (p.ValueKind != JsonValueKind.Number || !p.TryGetDouble(out var d)) return null;
                    return new PanelCommand(type, Percent: (int)Math.Clamp(Math.Round(d), 20, 100));
                default:
                    return null;
            }
        }
        catch (JsonException) { return null; }
    }

    static double? Temp(double? t) =>
        t is { } v && v > 0 && v < 120 ? Math.Round(v, 1) : null;

    public static string ToStateJson(PanelSnapshot s) => JsonSerializer.Serialize(new
    {
        type = "state",
        mode = s.Mode.ToString(),
        cpuTemp = Temp(s.Reading.CpuTemp),
        gpuTemp = Temp(s.Reading.GpuTemp),
        cpuLoad = (int)Math.Round(s.Reading.CpuLoad),
        gpuLoad = (int)Math.Round(s.Reading.GpuLoad),
        dgpuOn = s.DgpuOn,
        fanControl = s.FanControl,
        fanManualPercent = s.FanManualPercent,
        fanSafety = s.FanSafety,
        fanError = s.FanError,
        cpuRpm = s.Rpm.Cpu,
        gpuRpm = s.Rpm.Gpu,
        fanCurve = s.FanCurve,
        effectiveTemp = Temp(s.EffectiveTemp),
        startWithWindows = s.StartWithWindows,
        blockHub = s.BlockHub,
    });
}
