using VictusCtl.Core;
using VictusCtl.Hardware;
using VictusCtl.UI;

namespace VictusCtl.Tests;

public class HudTests
{
    [Fact] public void Format_AllValues() =>
        Assert.Equal("CPU %45 72° · GPU %60 65° · FPS 144", Hud.Format(new(72.4, 65.0, 45.2, 60.4), true, 143.6));

    [Fact] public void Format_Unknowns() =>
        Assert.Equal("CPU %5 — · GPU %0 — · FPS —", Hud.Format(new(null, null, 5, 0), true, null));

    [Fact] public void Format_ImplausibleTemp_IsUnknown() =>
        Assert.Equal("CPU %5 — · GPU kapalı · FPS 60", Hud.Format(new(0, null, 5, 0), false, 60));

    [Fact] public void Config_HudOff_ByDefault() => Assert.False(new Config().HudOn);

    [Fact] public void Config_HudPosition_DefaultsToNull() => Assert.Null(new Config().HudX);

    // A saved spot from a bigger/other monitor must not put the HUD off-screen.
    [Fact] public void Clamp_KeepsInsideWorkArea() =>
        Assert.Equal(new Point(1600, 0), Hud.Clamp(new Point(5000, -40), new Size(320, 30), new Rectangle(0, 0, 1920, 1040)));

    [Fact] public void Clamp_InsideIsUnchanged() =>
        Assert.Equal(new Point(100, 200), Hud.Clamp(new Point(100, 200), new Size(320, 30), new Rectangle(0, 0, 1920, 1040)));

    [Fact] public void Bridge_ParsesHudMove() =>
        Assert.Equal(new PanelCommand("hudMove", On: true), Bridge.Parse("{\"type\":\"hudMove\",\"on\":true}"));

    [Fact] public void Bridge_ParsesHudToggle() =>
        Assert.Equal(new PanelCommand("hud", On: true), Bridge.Parse("{\"type\":\"hud\",\"on\":true}"));

    [Fact] public void Bridge_StateHasHudOn() =>
        Assert.Contains("\"hudOn\":true", Bridge.ToStateJson(new PanelSnapshot(Mode.Default, new(50, 40, 1, 1), true, false, null,
            false, null, (0, 0), Config.DefaultCurve(CurveKind.Normal), null, false, true, HudOn: true)));
}
