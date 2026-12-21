using VictusCtl.Core;

namespace VictusCtl.Tests;

public class FanCurveTests
{
    [Fact] public void PercentFor_Interpolates() => Assert.Equal(32.5, Curves.Quiet.PercentFor(65), 3);
    [Fact] public void PercentFor_ClampsLow() => Assert.Equal(0, Curves.Quiet.PercentFor(30));
    [Fact] public void PercentFor_ClampsHigh() => Assert.Equal(100, Curves.Quiet.PercentFor(99));
    [Fact] public void EffectiveTemp_AddsLoad() => Assert.Equal(85, Curves.Quiet.EffectiveTemp(new(60, 70, 100, 0)), 3);
    [Fact] public void EffectiveTemp_NoGpu_UsesCpu() => Assert.Equal(60, Curves.Quiet.EffectiveTemp(new(60, null, 0, 0)), 3);
}
