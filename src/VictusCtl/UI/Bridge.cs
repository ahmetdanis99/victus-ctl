using System.Text.Json;
using VictusCtl.Core;
using VictusCtl.Hardware;

namespace VictusCtl.UI;

public record PanelCommand(string Type, Mode? Mode = null, bool? On = null, int? Percent = null,
    CurveKind? Kind = null, double[][]? Points = null, string? Logo = null);

public record PanelSnapshot(
    Mode Mode, SensorReading Reading, bool DgpuOn, bool FanControl, int? FanManualPercent,
    bool FanSafety, string? FanError, (int Cpu, int Gpu) Rpm, IReadOnlyList<double[]> FanCurve,
    double? EffectiveTemp, bool StartWithWindows, bool BlockHub,
    IReadOnlyDictionary<CurveKind, List<double[]>>? FanCurves = null, CurveKind ActiveCurve = CurveKind.Normal,
    double FanFloorStopBelow = 50, double FanFloor = 20, bool HudOn = false, bool HudMoving = false, string Logo = "gauge", bool HubOff = false,
    int HudOpacity = 85);

public static class Bridge
{
    public static PanelCommand? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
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
                case "openWindow":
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
                case "hubOff":
                case "hud":
                case "hudMove":
                    if (!root.TryGetProperty("on", out var o) ||
                        (o.ValueKind != JsonValueKind.True && o.ValueKind != JsonValueKind.False)) return null;
                    return new PanelCommand(type, On: o.GetBoolean());
                case "fanManual":
                    if (!root.TryGetProperty("percent", out var p)) return null;
                    if (p.ValueKind == JsonValueKind.Null) return new PanelCommand(type);
                    if (p.ValueKind != JsonValueKind.Number || !p.TryGetDouble(out var d)) return null;
                    return new PanelCommand(type, Percent: (int)Math.Clamp(Math.Round(d), 0, 100));
                case "hudOpacity":
                    if (!root.TryGetProperty("percent", out var op) || op.ValueKind != JsonValueKind.Number || !op.TryGetDouble(out var od)) return null;
                    return new PanelCommand(type, Percent: (int)Math.Clamp(Math.Round(od), 20, 100));
                case "curve":
                case "curveReset":
                    if (!root.TryGetProperty("kind", out var kp) || kp.ValueKind != JsonValueKind.String) return null;
                    CurveKind? kind = null;
                    foreach (var v in Enum.GetValues<CurveKind>())
                        if (v.ToString() == kp.GetString()) kind = v;
                    if (kind is null) return null;
                    if (type == "curveReset") return new PanelCommand(type, Kind: kind);
                    if (!root.TryGetProperty("points", out var pp) || pp.ValueKind != JsonValueKind.Array) return null;
                    var pts = new List<double[]>();
                    foreach (var row in pp.EnumerateArray())
                    {
                        if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != 2) return null;
                        var pair = new double[2];
                        var i = 0;
                        foreach (var n in row.EnumerateArray())
                        {
                            if (n.ValueKind != JsonValueKind.Number || !n.TryGetDouble(out pair[i])) return null;
                            i++;
                        }
                        pts.Add(pair);
                    }
                    return Config.IsValidCurve(pts) ? new PanelCommand(type, Kind: kind, Points: pts.ToArray()) : null;
                case "logo":
                    if (!root.TryGetProperty("logo", out var lg) || lg.ValueKind != JsonValueKind.String) return null;
                    var logo = lg.GetString();
                    return AppIcon.Kinds.Contains(logo) ? new PanelCommand(type, Logo: logo) : null;
                default:
                    return null;
            }
        }
        catch (Exception) { return null; }
    }

    static int Load(double v) => double.IsFinite(v) ? (int)Math.Round(Math.Clamp(v, 0, 100)) : 0;

    static double? Temp(double? t) =>
        t is { } v && v > 0 && v < 120 ? Math.Round(v, 1) : null;

    public static string ToStateJson(PanelSnapshot s) => JsonSerializer.Serialize(new
    {
        type = "state",
        mode = s.Mode.ToString(),
        cpuTemp = Temp(s.Reading.CpuTemp),
        gpuTemp = Temp(s.Reading.GpuTemp),
        cpuLoad = Load(s.Reading.CpuLoad),
        gpuLoad = Load(s.Reading.GpuLoad),
        dgpuOn = s.DgpuOn,
        fanControl = s.FanControl,
        fanManualPercent = s.FanManualPercent,
        fanSafety = s.FanSafety,
        fanError = s.FanError,
        cpuRpm = s.Rpm.Cpu,
        gpuRpm = s.Rpm.Gpu,
        fanCurve = s.FanCurve.Where(p => p != null && p.All(double.IsFinite)).ToList(),
        fanCurves = (s.FanCurves ?? new Dictionary<CurveKind, List<double[]>> { [s.ActiveCurve] = s.FanCurve.ToList() })
            .ToDictionary(kv => kv.Key.ToString(), kv => kv.Value.Where(p => p != null && p.All(double.IsFinite)).ToList()),
        activeCurve = s.ActiveCurve.ToString(),
        fanFloor = new { stopBelow = s.FanFloorStopBelow, floor = s.FanFloor },
        effectiveTemp = Temp(s.EffectiveTemp),
        startWithWindows = s.StartWithWindows,
        blockHub = s.BlockHub,
        hubOff = s.HubOff,
        hudOn = s.HudOn,
        hudMoving = s.HudMoving,
        hudOpacity = s.HudOpacity,
        logo = s.Logo,
    });
}
