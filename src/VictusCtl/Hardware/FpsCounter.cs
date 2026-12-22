using System.Diagnostics;

namespace VictusCtl.Hardware;

/// <summary>Presents per process in a sliding 1 s window (ticks = Stopwatch ticks).</summary>
public sealed class FpsCounter
{
    readonly long _tps;
    readonly Dictionary<int, Queue<long>> _byPid = new();

    public FpsCounter(long ticksPerSecond = 0) => _tps = ticksPerSecond > 0 ? ticksPerSecond : Stopwatch.Frequency;

    public void Add(int pid, long ticks)
    {
        lock (_byPid)
        {
            if (!_byPid.TryGetValue(pid, out var q)) _byPid[pid] = q = new Queue<long>();
            q.Enqueue(ticks);
            while (q.Count > 0 && q.Peek() <= ticks - 2 * _tps) q.Dequeue(); // keep memory bounded
        }
    }

    public double? Fps(int pid, long nowTicks)
    {
        lock (_byPid)
        {
            if (!_byPid.TryGetValue(pid, out var q) || q.Count == 0) return null;
            // ETW delivers in ~1 s batches, so count back from the newest known frame, not from now:
            // a window ending now held zero, one or two batches and a steady 144 jumped around.
            var last = q.Max();
            if (nowTicks - last > 3 * _tps) return null;
            return q.Count(t => t > last - _tps);
        }
    }
}
