using System.Text.Json;
using System.Text.Json.Serialization;

namespace VictusCtl.Core;

public class Config
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "victus-ctl", "config.json");

    public Mode Mode { get; set; } = Mode.Default;
    /// <summary>Off: fans stay with the BIOS, the app sends no fan commands. Off until fan commands are verified safely.</summary>
    public bool FanControl { get; set; }
    /// <summary>Stop OMEN Hub's background process so the OMEN key no longer opens the Hub.</summary>
    public bool BlockHub { get; set; } = true;
    /// <summary>Also stop OMEN Hub's helpers and its HPOmenCap service (RAM), except while the Hub window is open.</summary>
    public bool HubOff { get; set; }
    /// <summary>Always-on-top game HUD (CPU/GPU load and temp, FPS).</summary>
    public bool HudOn { get; set; }
    /// <summary>HUD position in screen pixels; null = top-left default.</summary>
    public int? HudX { get; set; }
    public int? HudY { get; set; }
    /// <summary>HUD opacity in percent (20–100).</summary>
    public int HudOpacity { get; set; } = 85;
    public int? ManualPercent { get; set; }
    public bool StartWithWindows { get; set; } = true;
    /// <summary>App/tray/panel mark: "gauge" (ours, default) or "victus" (HP's V; personal use, HP trademark).</summary>
    public string Logo { get; set; } = "gauge";
    public double LoadWeight { get; set; } = 0.15;
    public Dictionary<CurveKind, List<double[]>> Curves { get; set; } = new()
    {
        [CurveKind.Quiet] = DefaultCurve(CurveKind.Quiet),
        [CurveKind.Normal] = DefaultCurve(CurveKind.Normal),
        [CurveKind.Aggressive] = DefaultCurve(CurveKind.Aggressive),
    };

    public static List<double[]> DefaultCurve(CurveKind k) => k switch
    {
        CurveKind.Quiet => new() { new[] { 50.0, 20 }, new[] { 60.0, 25 }, new[] { 70.0, 40 }, new[] { 80.0, 60 }, new[] { 90.0, 100 } },
        CurveKind.Normal => new() { new[] { 45.0, 20 }, new[] { 60.0, 35 }, new[] { 70.0, 55 }, new[] { 80.0, 75 }, new[] { 88.0, 100 } },
        _ => new() { new[] { 40.0, 30 }, new[] { 55.0, 50 }, new[] { 65.0, 70 }, new[] { 75.0, 90 }, new[] { 82.0, 100 } },
    };

    /// <summary>Exactly 5 finite points; temps strictly increasing in [30,100]; percents in [0,100], non-decreasing.</summary>
    public static bool IsValidCurve(IReadOnlyList<double[]>? pts)
    {
        if (pts is not { Count: 5 }) return false;
        for (var i = 0; i < 5; i++)
        {
            var p = pts[i];
            if (p is not { Length: 2 } || !double.IsFinite(p[0]) || !double.IsFinite(p[1])) return false;
            if (p[0] < 30 || p[0] > 100 || p[1] < 0 || p[1] > 100) return false;
            if (i > 0 && (p[0] <= pts[i - 1][0] || p[1] < pts[i - 1][1])) return false;
        }
        return true;
    }

    public static Config Load(string path)
    {
        Config cfg;
        try
        {
            cfg = File.Exists(path)
                ? JsonSerializer.Deserialize<Config>(File.ReadAllText(path), Json) ?? new()
                : new();
        }
        catch (JsonException)
        {
            cfg = new();
            cfg.Save(path);
            return cfg;
        }
        foreach (var k in Enum.GetValues<CurveKind>())
            if (!cfg.Curves.ContainsKey(k)) cfg.Curves[k] = new Config().Curves[k];
        foreach (var k in cfg.Curves.Keys.ToList())
        {
            var sorted = (cfg.Curves[k] ?? new()).Where(p => p is { Length: 2 }).OrderBy(p => p[0]).ToList();
            cfg.Curves[k] = IsValidCurve(sorted) ? sorted : DefaultCurve(k);
        }
        return cfg;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
    }

    public FanCurve CurveFor(CurveKind k) =>
        new(Curves[k].Select(p => (p[0], p[1])).ToList(), LoadWeight);
}
