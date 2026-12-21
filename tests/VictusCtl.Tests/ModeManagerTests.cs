using VictusCtl.Core;

namespace VictusCtl.Tests;

public class ModeManagerTests
{
    static (FakeHardware hw, FanController fc, ModeManager mm) Make(Func<IReadOnlyList<string>, bool, bool>? confirm = null)
    {
        var hw = new FakeHardware();
        var fc = new FanController(hw, Curves.For);
        var mm = new ModeManager(hw, fc, new Config(), confirm ?? ((_, _) => true)) { HasExternalDisplay = () => false };
        return (hw, fc, mm);
    }

    [Fact] public async Task Request_Performance_AppliesProfile()
    {
        var (hw, fc, mm) = Make();
        Mode? changed = null;
        mm.Changed += m => changed = m;
        Assert.True(await mm.RequestAsync(Mode.Performance));
        Assert.Equal(new[] { "SetPowerPlan(HighPerformance)", "SetThermalPolicy(Performance)" }, hw.Calls);
        Assert.Equal(CurveKind.Aggressive, fc.Curve);
        Assert.Equal(Mode.Performance, changed);
    }

    [Fact] public async Task Eco_WithGpuProcess_AsksAndDisablesOnYes()
    {
        IReadOnlyList<string>? asked = null;
        var (hw, _, mm) = Make((p, _) => { asked = p; return true; });
        hw.Processes.Add("game.exe");
        Assert.True(await mm.RequestAsync(Mode.Eco));
        Assert.Equal(new[] { "game.exe" }, asked);
        Assert.Contains("SetDgpu(False)", hw.Calls);
    }

    [Fact] public async Task Eco_Cancelled_KeepsMode()
    {
        var (hw, _, mm) = Make((_, _) => false);
        hw.Processes.Add("game.exe");
        Assert.False(await mm.RequestAsync(Mode.Eco));
        Assert.Equal(Mode.Default, mm.Current);
        Assert.Empty(hw.Calls);
    }

    [Fact] public async Task LeavingEco_ReenablesDgpu()
    {
        var (hw, _, mm) = Make();
        await mm.RequestAsync(Mode.Eco);
        Assert.False(hw.DgpuOn);
        await mm.RequestAsync(Mode.Default);
        Assert.True(hw.DgpuOn);
        Assert.Equal("SetDgpu(True)", hw.Calls.Last(c => c.StartsWith("SetDgpu")));
    }

    // OMEN key mashed while a mode is applying (~1 s): every press counts for the next one, the last press wins.
    [Fact] public async Task Request_WhileApplying_LastWins()
    {
        var (hw, _, mm) = Make();
        hw.DgpuGate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = mm.RequestAsync(Mode.Eco);
        Assert.True(await mm.RequestAsync(Mode.Performance)); // queued, not dropped
        Assert.True(await mm.RequestAsync(Mode.Quiet));
        Assert.Equal(Mode.Quiet, mm.Target); // next key press computes from here, instantly
        hw.DgpuGate.SetResult();
        Assert.True(await first);
        Assert.Equal(Mode.Quiet, mm.Current);
        Assert.DoesNotContain("SetThermalPolicy(Performance)", hw.Calls); // skipped, superseded
    }

    [Fact] public async Task Target_IsCurrent_WhenIdle()
    {
        var (_, _, mm) = Make();
        await mm.RequestAsync(Mode.Performance);
        Assert.Equal(Mode.Performance, mm.Target);
    }

    [Fact] public async Task Eco_Cancelled_TargetFallsBack()
    {
        var hwProcs = Make((_, _) => false);
        hwProcs.hw.Processes.Add("game.exe");
        await hwProcs.mm.RequestAsync(Mode.Eco);
        Assert.Equal(Mode.Default, hwProcs.mm.Target);
    }

    [Fact] public async Task Reapply_SendsCurrentProfileAgain()
    {
        var (hw, _, mm) = Make();
        await mm.ReapplyAsync();
        Assert.Equal(new[] { "SetPowerPlan(Balanced)", "SetThermalPolicy(Default)" }, hw.Calls);
    }
}
