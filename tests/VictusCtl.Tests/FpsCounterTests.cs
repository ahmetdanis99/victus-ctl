using VictusCtl.Hardware;

namespace VictusCtl.Tests;

public class FpsCounterTests
{
    const long S = 1000; // ticks per second in these tests

    // Browsers present from a separate same-named process (verified: firefox 50 fps from a non-window pid).
    [Fact] public void Pick_OwnWins() => Assert.Equal(60, FpsMeter.Pick(60, new double?[] { 144 }));
    [Fact] public void Pick_FallsBackToBusiestSibling() => Assert.Equal(50, FpsMeter.Pick(null, new double?[] { null, 50, 12 }));
    [Fact] public void Pick_NoneIsNull() => Assert.Null(FpsMeter.Pick(null, new double?[] { null }));

    [Fact]
    public void SixtyPresentsOverOneSecond_Is60()
    {
        var c = new FpsCounter(S);
        for (int i = 0; i < 60; i++) c.Add(1, i * S / 60);
        Assert.Equal(60, c.Fps(1, S - 1));
    }

    [Fact]
    public void PresentsOlderThanOneSecond_Excluded()
    {
        var c = new FpsCounter(S);
        c.Add(1, 0); c.Add(1, 500); c.Add(1, 1400);
        Assert.Equal(2, c.Fps(1, 1499));
    }

    [Fact]
    public void NoPresentForTwoSeconds_IsNull()
    {
        var c = new FpsCounter(S);
        c.Add(1, 0);
        Assert.Null(c.Fps(1, 2 * S + 1));
        Assert.Null(c.Fps(99, 0));
    }

    [Fact]
    public void PidsAreIsolated()
    {
        var c = new FpsCounter(S);
        c.Add(1, 100); c.Add(1, 200); c.Add(2, 300);
        Assert.Equal(2, c.Fps(1, 500));
        Assert.Equal(1, c.Fps(2, 500));
    }
}
