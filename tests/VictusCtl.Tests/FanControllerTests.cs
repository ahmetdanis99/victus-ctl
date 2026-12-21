using VictusCtl.Core;

namespace VictusCtl.Tests;

public class FanControllerTests
{
    static (FakeHardware hw, FanController fc) Make(CurveKind k = CurveKind.Normal)
    {
        var hw = new FakeHardware();
        return (hw, new FanController(hw, Curves.For) { Curve = k });
    }

    [Fact] public void Tick_Auto_SetsLevelFromCurve()
    {
        var (hw, fc) = Make();
        hw.Reading = new(70, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(28,28)" }, hw.Calls);
    }

    [Fact] public void Tick_Lowers_OnlyAfter4Degrees()
    {
        var (hw, fc) = Make();
        hw.Reading = new(80, null, 0, 0); fc.Tick();
        hw.Calls.Clear();
        hw.Reading = new(78, null, 0, 0); fc.Tick();
        Assert.Empty(hw.Calls);
        hw.Reading = new(75, null, 0, 0); fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(33,33)" }, hw.Calls);
    }

    [Fact] public void Tick_Manual_UsesManualPercent()
    {
        var (hw, fc) = Make();
        fc.ManualPercent = 60;
        hw.Reading = new(45, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(30,30)" }, hw.Calls);
    }

    [Fact] public void Tick_95_GoesMaxFan_EvenInManual()
    {
        var (hw, fc) = Make();
        fc.ManualPercent = 20;
        hw.Reading = new(95, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetMaxFan(True)" }, hw.Calls);
    }

    [Fact] public void Tick_Safety_HoldsUntilBelow85()
    {
        var (hw, fc) = Make();
        hw.Reading = new(95, null, 0, 0); fc.Tick();
        hw.Calls.Clear();
        hw.Reading = new(88, null, 0, 0); fc.Tick();
        Assert.Empty(hw.Calls);
        hw.Reading = new(84, null, 0, 0); fc.Tick();
        Assert.Equal("SetMaxFan(False)", hw.Calls[0]);
        Assert.StartsWith("SetFanLevel", hw.Calls[1]);
    }

    [Fact] public void Tick_NoCpuTemp_GoesMaxFan()
    {
        var (hw, fc) = Make();
        hw.Reading = new(null, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetMaxFan(True)" }, hw.Calls);
    }

    [Fact] public void Tick_SetFanThrows_StopsAndReportsOnce()
    {
        var (hw, fc) = Make();
        var errors = 0;
        fc.Error += _ => errors++;
        hw.ThrowOnSetFanLevel = true;
        fc.Tick(); fc.Tick();
        Assert.Equal(1, errors);
        Assert.True(fc.Failed);
        hw.ThrowOnSetFanLevel = false;
        fc.Tick();
        // On failure it falls back to max fan once, then sends nothing more.
        Assert.Equal(new[] { "SetMaxFan(True)" }, hw.Calls);
    }

    // Probe 2026-12-21: BIOS temperature query returned 0 °C on real hardware.
    [Theory]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(130.0)]
    public void Tick_ImplausibleCpuTemp_GoesMaxFan(double t)
    {
        var (hw, fc) = Make();
        hw.Reading = new(t, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetMaxFan(True)" }, hw.Calls);
    }

    // Final review C1: the Quiet curve starts at 0 %; level 0 stopped the fans at 100 °C on real hardware.
    [Fact] public void Tick_QuietCurveCold_NeverSendsLevelZero()
    {
        var (hw, fc) = Make(CurveKind.Quiet);
        hw.Reading = new(30, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(10,10)" }, hw.Calls);
    }

    // Final review I1: after a release (max fan on), re-enabling must clear max fan before the curve applies.
    [Fact] public void Reset_FirstTick_ClearsMaxThenSendsLevel()
    {
        var (hw, fc) = Make();
        hw.Reading = new(70, null, 0, 0);
        fc.Tick();
        hw.Calls.Clear();
        fc.Reset();
        fc.Tick();
        Assert.Equal(new[] { "SetMaxFan(False)", "SetFanLevel(28,28)" }, hw.Calls);
    }

    [Fact] public void Reset_WhileHot_KeepsMaxFan()
    {
        var (hw, fc) = Make();
        fc.Reset();
        hw.Reading = new(96, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetMaxFan(True)" }, hw.Calls);
    }

    [Fact] public void Tick_ExposesLastReading()
    {
        var (hw, fc) = Make();
        hw.Reading = new(70, 55, 10, 0);
        fc.Tick();
        Assert.Equal(hw.Reading, fc.LastReading);
    }

    [Fact] public void Tick_ManualZero_IsFlooredAt20Percent()
    {
        var (hw, fc) = Make();
        fc.ManualPercent = 0;
        hw.Reading = new(50, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(10,10)" }, hw.Calls);
    }
}
