using System.Management;
using System.Runtime.InteropServices;
using VictusCtl.Core;
using VictusCtl.Input;

namespace VictusCtl.Hardware;

public static class Probe
{
    [DllImport("kernel32.dll")] private static extern bool AttachConsole(int pid);
    [DllImport("kernel32.dll")] private static extern bool AllocConsole();

    private static void Try(string name, Func<object?> f)
    {
        try { var r = f(); Console.WriteLine($"{name}: OK {r}"); }
        catch (HpBiosException e) { Console.WriteLine($"{name}: BIOS rc={e.ReturnCode}"); }
        catch (Exception e) { Console.WriteLine($"{name}: {e.GetType().Name} {e.Message}"); }
    }

    private static string Hex(byte[] d) => BitConverter.ToString(d.Take(16).ToArray());

    private static object? Q(int type, byte[] input, int size) =>
        Hex(HpBios.Call(BiosCodes.Command, type, input, size).Data);

    private static bool Ask(string what)
    {
        Console.Write($"Press Enter to run {what}, s to skip: ");
        return Console.ReadLine()?.Trim().ToLower() != "s";
    }

    // Temperature gate before every probe write step.
    private static bool Safe()
    {
        var why = ProbeGuard.Refuse(new Sensors().Read(false).CpuTemp);
        if (why != null) Console.WriteLine(why);
        return why == null;
    }

    private static void Pause() { Console.WriteLine("  ...5 s"); Thread.Sleep(5000); }

    public static int Run(string[] args)
    {
        // Own console window: an elevated WinExe can't share the parent's stdin cleanly.
        AllocConsole();
        var log = Path.Combine(AppContext.BaseDirectory, "probe-log.txt");
        using var file = new StreamWriter(log) { AutoFlush = true };
        var con = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
        Console.SetOut(new Tee(con, file));
        Console.SetIn(new StreamReader(Console.OpenStandardInput()));
        Console.WriteLine($"log: {log}");
        // Ctrl+C skips finally blocks: never leave fans at a test level.
        Console.CancelKeyPress += (_, _) => { try { Q(BiosCodes.MaxFanSet, new byte[] { 1 }, 0); } catch { } };
        if (args.Length > 1 && args[1] == "key") { Key(); return 0; }
        if (args.Length > 1 && args[1] == "status") { Status(); return 0; }

        Console.WriteLine("== read-only ==");
        Try("fan count", () => Q(BiosCodes.FanCount, Array.Empty<byte>(), 4));
        Try("fan speed", () => Q(BiosCodes.FanSpeedGet, Array.Empty<byte>(), 128));
        Try("fan level", () => Q(BiosCodes.FanLevelGet, Array.Empty<byte>(), 128));
        Try("max fan get", () => Q(BiosCodes.MaxFanGet, Array.Empty<byte>(), 4));
        Try("design data", () => Q(BiosCodes.DesignData, Array.Empty<byte>(), 128));
        Try("temperature", () => Q(BiosCodes.Temperature, new byte[] { 1 }, 4));
        Console.WriteLine(GpuSwitch.Run("powercfg", "/l").Out);
        Try("nvidia", () => { using var s = new ManagementObjectSearcher(@"SELECT PNPDeviceID,Status FROM Win32_PnPEntity WHERE PNPClass = 'Display' AND PNPDeviceID LIKE 'PCI\\VEN_10DE%'");
            return string.Join("; ", s.Get().Cast<ManagementObject>().Select(o => $"{o["PNPDeviceID"]} [{o["Status"]}]")); });

        Console.WriteLine("== write tests ==");
        foreach (var (name, mode) in new[] { ("Default", BiosCodes.ThermalDefault), ("Performance", BiosCodes.ThermalPerformance), ("Quiet", BiosCodes.ThermalQuiet) })
            if (Ask($"thermal {name}") && Safe())
            {
                Try($"thermal {name}", () => Q(BiosCodes.ThermalSet, new byte[] { 0xFF, mode, 0, 0 }, 0));
                Pause();
            }
        Try("restore thermal Default", () => Q(BiosCodes.ThermalSet, new byte[] { 0xFF, BiosCodes.ThermalDefault, 0, 0 }, 0));

        if (Ask("max fan on/off") && Safe())
        {
            Try("max fan on", () => Q(BiosCodes.MaxFanSet, new byte[] { 1 }, 0)); Pause();
            Try("fan speed", () => Q(BiosCodes.FanSpeedGet, Array.Empty<byte>(), 128));
            Try("max fan off", () => Q(BiosCodes.MaxFanSet, new byte[] { 0 }, 0));
        }
        if (Ask("fan level 30 then 45") && Safe())
        {
            try
            {
                foreach (byte lvl in new byte[] { 30, 45 })
                {
                    if (!Safe()) break;
                    Try($"fan level {lvl}", () => Q(BiosCodes.FanLevelSet, new[] { lvl, lvl }, 0));
                    bool hot = false;
                    for (int i = 0; i < 5 && !hot; i++)
                    {
                        Thread.Sleep(1000);
                        hot = !Safe();
                    }
                    if (hot) break; // finally sends max fan
                    Try("fan speed", () => Q(BiosCodes.FanSpeedGet, Array.Empty<byte>(), 128));
                }
            }
            finally
            {
                try { Q(BiosCodes.MaxFanSet, new byte[] { 1 }, 0); } catch { }
                Console.WriteLine("Fanlar maksimumda bırakıldı, yeniden başlatınca BIOS'a döner.");
            }
        }

        Console.WriteLine("== raw hpqBEvnt for 20 s: press OMEN, Shift+OMEN, Ctrl+OMEN ==");
        using (var w = new ManagementEventWatcher(new ManagementScope(@"root\wmi"), new WqlEventQuery("SELECT * FROM hpqBEvnt")))
        {
            w.EventArrived += (_, e) =>
            {
                Console.WriteLine($"event mods={OmenKeyListener.CurrentModifiers()}: " +
                    string.Join(", ", e.NewEvent.Properties.Cast<PropertyData>().Select(p => $"{p.Name}={(p.Value is byte[] b ? Hex(b) : p.Value)}")));
            };
            w.Start(); Thread.Sleep(20000); w.Stop();
        }
        Console.WriteLine("done. Press Enter."); Console.ReadLine();
        return 0;
    }

    private sealed class Tee(TextWriter a, TextWriter b) : TextWriter
    {
        public override System.Text.Encoding Encoding => a.Encoding;
        public override void Write(char c) { a.Write(c); b.Write(c); }
        public override void Write(string? s) { a.Write(s); b.Write(s); }
        public override void WriteLine(string? s) { a.WriteLine(s); b.WriteLine(s); }
    }

    /// <summary>Read-only: sends no write command. Samples fan state and temps 10 times, 1 s apart.</summary>
    private static void Status()
    {
        Console.WriteLine("== status (salt okuma, fanlara yazmaz) ==");
        var sensors = new Sensors();
        for (int i = 0; i < 10; i++)
        {
            var r = sensors.Read(true);
            Console.Write($"{DateTime.Now:HH:mm:ss} cpu={r.CpuTemp:0.0} gpu={r.GpuTemp:0.0} load={r.CpuLoad:0}% ");
            Try("maxfan", () => Q(BiosCodes.MaxFanGet, Array.Empty<byte>(), 4));
            Try("  level", () => Q(BiosCodes.FanLevelGet, Array.Empty<byte>(), 128));
            Try("  speed", () => Q(BiosCodes.FanSpeedGet, Array.Empty<byte>(), 128));
            Thread.Sleep(1000);
        }
        Console.WriteLine("done. Press Enter."); Console.ReadLine();
    }

    private static void Key()
    {
        using var l = new OmenKeyListener();
        l.Pressed += m => Console.WriteLine($"Pressed {m}");
        l.Start(); Console.WriteLine("listening 30 s..."); Thread.Sleep(30000);
    }
}
