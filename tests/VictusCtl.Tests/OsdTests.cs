using VictusCtl.UI;

namespace VictusCtl.Tests;

public class OsdTests
{
    [Fact] public void Animated_StartsBelowAndInvisible()
    {
        var f = Osd.Frame(0, animate: true);
        Assert.Equal(0, f.Opacity, 3);
        Assert.True(f.Dy > 0);
    }

    [Fact] public void Animated_SettlesAfterEntry() => Assert.Equal((0.9, 0.0, false), Osd.Frame(0.5, animate: true));

    [Fact] public void Animated_ExitsUpward()
    {
        var f = Osd.Frame(1.45, animate: true);
        Assert.True(f.Opacity is > 0 and < 0.9);
        Assert.True(f.Dy < 0);
    }

    [Fact] public void Animated_DoneAfterExit() => Assert.True(Osd.Frame(1.6, animate: true).Done);

    // Windows "animation effects" off: no movement, plain fade like before.
    [Fact] public void Static_NeverMoves()
    {
        Assert.Equal((0.9, 0.0, false), Osd.Frame(0, animate: false));
        Assert.Equal(0.0, Osd.Frame(1.6, animate: false).Dy);
        Assert.True(Osd.Frame(1.8, animate: false).Done);
    }

    // A press while the card is still showing (even fading out) shows the new label at full opacity at once.
    [Fact] public void RapidPress_JumpsToFull()
    {
        Assert.Equal(0.9, Osd.Frame(Osd.StartAt(visible: true), animate: true).Opacity, 3);
        Assert.Equal(0.0, Osd.StartAt(visible: false));
    }
}
