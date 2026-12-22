using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Diagnostics.Tracing.Session;

namespace VictusCtl.Hardware;

/// <summary>Real-time ETW Present counter (needs admin). Any failure → ForegroundFps() is null.</summary>
public sealed class FpsMeter : IDisposable
{
    const string SessionName = "victus-ctl-fps";
    internal static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    internal static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");

    internal static bool IsPresent(Guid provider, int id) => (provider == Dxgi && id == 42) || (provider == D3D9 && id == 1);

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    readonly FpsCounter _counter = new();
    TraceEventSession? _session;
    bool _ok;

    public void Start()
    {
        try
        {
            try { TraceEventSession.GetActiveSession(SessionName)?.Dispose(); } catch { }
            var s = new TraceEventSession(SessionName);
            s.EnableProvider(Dxgi);
            s.EnableProvider(D3D9);
            // AllEvents, not Dynamic.All: DXGI/D3D9 are manifest providers; the dynamic parser never raises them.
            s.Source.AllEvents += d =>
            {
                // The event's own time (QPC, same clock as Stopwatch), not arrival time: events arrive in batches.
#pragma warning disable CS0618 // "discouraged", but it is the raw QPC value we need
                if (IsPresent(d.ProviderGuid, (int)d.ID)) _counter.Add(d.ProcessID, d.TimeStampQPC);
#pragma warning restore CS0618
            };
            _session = s;
            _ok = true;
            new Thread(() => { try { s.Source.Process(); } catch { _ok = false; } }) { IsBackground = true, Name = "fps-etw" }.Start();
        }
        catch { _ok = false; Dispose(); }
    }

    public double? ForegroundFps()
    {
        if (!_ok) return null;
        try
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
            if (pid == 0) return null;
            var now = Stopwatch.GetTimestamp();
            var own = _counter.Fps((int)pid, now);
            if (own != null) return own;
            // Browsers present from a separate process with the same exe name (firefox: verified 2026-12-21).
            using var fg = Process.GetProcessById((int)pid);
            var siblings = Process.GetProcessesByName(fg.ProcessName);
            try { return Pick(null, siblings.Select(p => _counter.Fps(p.Id, now))); }
            finally { foreach (var p in siblings) p.Dispose(); }
        }
        catch { return null; }
    }

    internal static double? Pick(double? own, IEnumerable<double?> siblings) => own ?? siblings.Max();

    public void Dispose()
    {
        _ok = false;
        try { _session?.Dispose(); } catch { }
        _session = null;
    }
}
