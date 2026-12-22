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

    [Theory]
    [InlineData(null, 100)]
    [InlineData(40, 100)]
    [InlineData(100, null)]
    public void ToggleMax_SwitchesBetweenMaxAndAuto(int? from, int? to) => Assert.Equal(to, FanController.ToggleMax(from));

    // Max/manual back to Auto: the 4° "don't slow down yet" rule must not hold the old manual speed.
    [Fact] public void Tick_ManualBackToAuto_FollowsTheCurveAtOnce()
    {
        var (hw, fc) = Make();
        hw.Reading = new(70, null, 0, 0);
        fc.ManualPercent = 100; fc.Tick();
        hw.Calls.Clear();
        fc.ManualPercent = null; fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(28,28)" }, hw.Calls);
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

    // Default Quiet starts at 20 %, so a cold reading yields level 10 (level 0 only via an edited curve below 50 °C).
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

    // Hardware 2026-12-21: BIOS honours fan levels only ~2 min after a thermal-policy write; after re-writing it
    // the controller must send its level again even though the level did not change.
    [Fact] public void ForceResend_SendsSameLevelAgain()
    {
        var (hw, fc) = Make();
        hw.Reading = new(70, null, 0, 0);
        fc.Tick();
        hw.Calls.Clear();
        fc.Tick();
        Assert.Empty(hw.Calls); // unchanged level is not resent within 60 s
        fc.ForceResend();
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(28,28)" }, hw.Calls);
    }

    // Hardware: levels below ~19 (1900 rpm) were never verified to keep the fan spinning; a running fan never goes below MinFanLevel.
    [Fact] public void Tick_RunningLevel_NotBelowMinFanLevel()
    {
        var (hw, fc) = Make();
        hw.MinFanLevelValue = 15;
        hw.Reading = new(55, null, 0, 0); // Normal curve ≈ 32 % of 50 → 16; floor 20 % → 10 would be too low
        fc.ManualPercent = 20;
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(15,15)" }, hw.Calls);
    }

    [Fact] public void Tick_StoppedFan_StaysZero_EvenWithMinFanLevel()
    {
        var (hw, fc) = Make();
        hw.MinFanLevelValue = 15;
        hw.Reading = new(40, null, 0, 0); // below 46 °C: floor 0
        fc.ManualPercent = 0;
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(0,0)" }, hw.Calls);
    }

    // fan.log 2026-12-21: level flipped 26↔36 every few seconds from load bursts; one spike must not jump the fan.
    [Fact] public void Tick_SingleLoadSpike_IsSmoothed()
    {
        var (hw, fc) = Make();
        hw.Reading = new(60, null, 0, 0); // Normal 60 °C → 35 % → 18
        fc.Tick();
        hw.Calls.Clear();
        hw.Reading = new(60, null, 100, 0); // raw would be eff 75 → 65 % → 33
        fc.Tick();
        var level = int.Parse(hw.Calls.Single().Split('(', ',')[1]);
        Assert.InRange(level, 19, 24); // a quarter of the spike, not all of it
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

    // Smart floor: 0 % only below 50 °C (hysteresis: back to 0 only below 46 °C), raw temp, not load-boosted.
    static FanCurve ZeroCurve() => new(new (double, double)[] { (30, 0), (40, 0), (55, 0), (80, 60), (90, 100) }, 0.15);
    static (FakeHardware hw, FanController fc) MakeZero()
    {
        var hw = new FakeHardware();
        return (hw, new FanController(hw, _ => ZeroCurve()) { Curve = CurveKind.Quiet });
    }

    [Fact] public void Floor_Below50_AllowsZero()
    {
        var (hw, fc) = MakeZero();
        hw.Reading = new(40, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(0,0)" }, hw.Calls);
        Assert.Equal(0, fc.CurrentFloor);
    }

    [Fact] public void Floor_At50_Is20()
    {
        var (hw, fc) = MakeZero();
        hw.Reading = new(50, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(10,10)" }, hw.Calls);
        Assert.Equal(20, fc.CurrentFloor);
    }

    [Fact] public void Floor_Hysteresis()
    {
        var (hw, fc) = MakeZero();
        hw.Reading = new(50, null, 0, 0); fc.Tick();
        hw.Calls.Clear();
        hw.Reading = new(48, null, 0, 0); fc.Tick();
        Assert.Empty(hw.Calls); // still 20 % → level 10, unchanged
        Assert.Equal(20, fc.CurrentFloor);
        hw.Reading = new(45, null, 0, 0); fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(0,0)" }, hw.Calls);
    }

    [Fact] public void Manual_Zero_At60_Is20()
    {
        var (hw, fc) = Make();
        fc.ManualPercent = 0;
        hw.Reading = new(60, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(10,10)" }, hw.Calls);
    }

    [Fact] public void Manual_Zero_At40_IsZero()
    {
        var (hw, fc) = Make();
        fc.ManualPercent = 0;
        hw.Reading = new(40, null, 0, 0);
        fc.Tick();
        Assert.Equal(new[] { "SetFanLevel(0,0)" }, hw.Calls);
    }
}
