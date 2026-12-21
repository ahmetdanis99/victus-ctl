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
    public int? ManualPercent { get; set; }
    public bool StartWithWindows { get; set; } = true;
    public double LoadWeight { get; set; } = 0.15;
    public Dictionary<CurveKind, List<double[]>> Curves { get; set; } = new()
    {
        [CurveKind.Quiet] = new() { new[] { 50.0, 20 }, new[] { 60.0, 25 }, new[] { 70.0, 40 }, new[] { 80.0, 60 }, new[] { 90.0, 100 } },
        [CurveKind.Normal] = new() { new[] { 45.0, 20 }, new[] { 60.0, 35 }, new[] { 70.0, 55 }, new[] { 80.0, 75 }, new[] { 88.0, 100 } },
        [CurveKind.Aggressive] = new() { new[] { 40.0, 30 }, new[] { 55.0, 50 }, new[] { 65.0, 70 }, new[] { 75.0, 90 }, new[] { 82.0, 100 } },
    };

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
            cfg.Curves[k] = cfg.Curves[k].OrderBy(p => p[0]).ToList();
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
