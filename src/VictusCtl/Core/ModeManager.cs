using VictusCtl.Hardware;

namespace VictusCtl.Core;

public class ModeManager(IHardware hw, FanController fans, Config cfg, Func<IReadOnlyList<string>, bool, bool> confirmEco)
{
    int busy;

    public Mode Current { get; private set; } = cfg.Mode;
    public event Action<Mode>? Changed;
    public Func<bool> HasExternalDisplay { get; set; } = () => Screen.AllScreens.Length > 1;

    public async Task<bool> RequestAsync(Mode m)
    {
        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return false;
        try
        {
            if (m == Mode.Eco && Current != Mode.Eco)
            {
                var procs = hw.DgpuProcesses();
                var external = HasExternalDisplay();
                if ((procs.Count > 0 || external) && !confirmEco(procs, external)) return false;
            }
            await Apply(m);
            Current = m;
            cfg.Mode = m;
            Changed?.Invoke(m);
            return true;
        }
        finally { Volatile.Write(ref busy, 0); }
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
            if (hw.DgpuOn != p.DgpuOn) hw.SetDgpu(p.DgpuOn);
        });
        fans.Curve = p.Curve;
    }
}
