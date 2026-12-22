using VictusCtl.Hardware;

namespace VictusCtl.Core;

public class ModeManager(IHardware hw, FanController fans, Config cfg, Func<IReadOnlyList<string>, bool, bool> confirmEco)
{
    int busy;
    Mode? pending; // latest request that arrived while applying; replaces any earlier one

    public Mode Current { get; private set; } = cfg.Mode;
    /// <summary>The mode the user last asked for (applied or still queued). The OMEN key steps from here, so presses never lag.</summary>
    public Mode Target { get; private set; } = cfg.Mode;
    public event Action<Mode>? Changed;
    public Func<bool> HasExternalDisplay { get; set; } = () => Screen.AllScreens.Length > 1;

    /// <summary>True when m was applied or queued; false when the user cancelled the Eco warning.</summary>
    public async Task<bool> RequestAsync(Mode m)
    {
        Target = m;
        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) { pending = m; return true; }
        try
        {
            var first = true;
            var result = true;
            while (true)
            {
                if (EcoCancelled(m)) { if (first) result = false; }
                else
                {
                    await Apply(m);
                    Current = m;
                    cfg.Mode = m;
                    Changed?.Invoke(m);
                }
                if (pending is not Mode next) break;
                pending = null;
                m = next;
                first = false;
            }
            Target = Current;
            return result;
        }
        finally { Volatile.Write(ref busy, 0); }
    }

    bool EcoCancelled(Mode m)
    {
        if (m != Mode.Eco || Current == Mode.Eco) return false;
        var procs = hw.DgpuProcesses();
        var external = HasExternalDisplay();
        return (procs.Count > 0 || external) && !confirmEco(procs, external);
    }

    public async Task ReapplyAsync()
    {
        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
        try { await Apply(Current); }
        finally { Volatile.Write(ref busy, 0); }
    }

    async Task Apply(Mode m)
    {
        var p = ModeProfiles.For(m);
        await Task.Run(() =>
        {
            hw.SetPowerPlan(p.Plan);
            hw.SetThermalPolicy(p.Policy);
            hw.SetDgpu(p.DgpuOn); // no-op when already right; checks the real card, which can change outside the app
        });
        fans.Curve = p.Curve;
    }
}
