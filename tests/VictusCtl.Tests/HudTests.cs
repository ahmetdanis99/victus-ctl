using VictusCtl.Core;
using VictusCtl.Hardware;
using VictusCtl.UI;

namespace VictusCtl.Tests;

public class HudTests
{
    [Fact] public void Segments_Unknowns() =>
        Assert.Equal(new[] { "%5  —", "%0  —", "—" }, Hud.Segments(new(null, null, 5, 0), true, null).Select(s => s.Value));

    [Fact] public void Segments_ImplausibleTemp_AndGpuOff() =>
        Assert.Equal(new[] { "%5  —", "kapalı", "60" }, Hud.Segments(new(0, null, 5, 0), false, 60).Select(s => s.Value));

    [Theory]
    [InlineData(55.0, "#4fd1c5")]
    [InlineData(72.0, "#ffd166")]
    [InlineData(84.0, "#ff8a1f")]
    [InlineData(93.0, "#ff4d4d")]
    public void TempColor_ByHeat(double t, string hex) => Assert.Equal(ColorTranslator.FromHtml(hex), Hud.TempColor(t));

    [Theory]
    [InlineData(144.0, "#4fd1c5")]
    [InlineData(45.0, "#ffd166")]
    [InlineData(20.0, "#ff4d4d")]
    public void FpsColor_ByValue(double f, string hex) => Assert.Equal(ColorTranslator.FromHtml(hex), Hud.FpsColor(f));

    [Fact] public void Segments_ThreeGroups()
    {
        var s = Hud.Segments(new(72.4, 65.0, 45.2, 60.4), true, 143.6);
        Assert.Equal(new[] { "CPU", "GPU", "FPS" }, s.Select(x => x.Label));
        Assert.Equal(new[] { "%45  72°", "%60  65°", "144" }, s.Select(x => x.Value));
    }

    [Fact] public void Config_HudOff_ByDefault() => Assert.False(new Config().HudOn);

    [Fact] public void Config_HudPosition_DefaultsToNull() => Assert.Null(new Config().HudX);

    // A saved spot from a bigger/other monitor must not put the HUD off-screen.
    [Fact] public void Clamp_KeepsInsideWorkArea() =>
        Assert.Equal(new Point(1600, 0), Hud.Clamp(new Point(5000, -40), new Size(320, 30), new Rectangle(0, 0, 1920, 1040)));

    [Fact] public void Clamp_InsideIsUnchanged() =>
        Assert.Equal(new Point(100, 200), Hud.Clamp(new Point(100, 200), new Size(320, 30), new Rectangle(0, 0, 1920, 1040)));

    // In a game (fullscreen window in front, taskbar hidden) the HUD may sit at the very bottom;
    // on the desktop it stays above the taskbar, where the shell can't cover it on every click.
    static readonly Rectangle Screen1080 = new(0, 0, 1920, 1080), Work = new(0, 0, 1920, 1032);

    [Fact] public void Area_FullscreenGame_UsesWholeScreen() =>
        Assert.Equal(Screen1080, Hud.Area(Screen1080, Work, foreground: new Rectangle(0, 0, 1920, 1080)));

    [Fact] public void Area_Desktop_StaysAboveTaskbar() =>
        Assert.Equal(Work, Hud.Area(Screen1080, Work, foreground: new Rectangle(200, 100, 1200, 800)));

    [Fact] public void Area_MaximizedWindow_IsNotFullscreen() =>
        Assert.Equal(Work, Hud.Area(Screen1080, Work, foreground: Work));

    [Fact] public void Area_NoForeground_StaysAboveTaskbar() =>
        Assert.Equal(Work, Hud.Area(Screen1080, Work, foreground: null));

    [Fact] public void Bridge_ParsesHudMove() =>
        Assert.Equal(new PanelCommand("hudMove", On: true), Bridge.Parse("{\"type\":\"hudMove\",\"on\":true}"));

    [Fact] public void Bridge_ParsesHudToggle() =>
        Assert.Equal(new PanelCommand("hud", On: true), Bridge.Parse("{\"type\":\"hud\",\"on\":true}"));

    [Fact] public void Bridge_StateHasHudOn() =>
        Assert.Contains("\"hudOn\":true", Bridge.ToStateJson(new PanelSnapshot(Mode.Default, new(50, 40, 1, 1), true, false, null,
            false, null, (0, 0), Config.DefaultCurve(CurveKind.Normal), null, false, true, HudOn: true)));
}
