using VictusCtl.Core;

namespace VictusCtl.Tests;

public class ModeTests
{
    [Fact] public void Eco_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Quiet, false, CurveKind.Quiet, PowerPlanKind.Saver), ModeProfiles.For(Mode.Eco));
    [Fact] public void Quiet_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Quiet, true, CurveKind.Quiet, PowerPlanKind.Balanced), ModeProfiles.For(Mode.Quiet));
    [Fact] public void Default_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Default, true, CurveKind.Normal, PowerPlanKind.Balanced), ModeProfiles.For(Mode.Default));
    [Fact] public void Performance_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Performance, true, CurveKind.Aggressive, PowerPlanKind.HighPerformance), ModeProfiles.For(Mode.Performance));
}
