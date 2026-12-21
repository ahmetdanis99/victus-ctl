using VictusCtl.Core;

namespace VictusCtl.Tests;

public class HubBlockerTests
{
    const string Bg = "OmenCommandCenterBackground", Ui = "HP.Omen.OmenCommandCenter";

    [Fact] public void Kills_Background_WhenEnabled() => Assert.True(HubBlocker.ShouldStop(true, new[] { Bg }));
    [Fact] public void Leaves_It_WhenDisabled() => Assert.False(HubBlocker.ShouldStop(false, new[] { Bg }));
    [Fact] public void Leaves_It_WhenNotRunning() => Assert.False(HubBlocker.ShouldStop(true, new[] { "explorer" }));
    // User opened Hub on purpose (e.g. to max the fans): its background part may be needed.
    [Fact] public void Leaves_It_WhileHubWindowIsOpen() => Assert.False(HubBlocker.ShouldStop(true, new[] { Bg, Ui }));
    [Fact] public void BlockHub_IsOnByDefault() => Assert.True(new Config().BlockHub);

    // "OMEN Hub'ı tamamen kapat": the helpers go too, but only HP's own copies (matched by path, not just name).
    [Fact]
    public void HubOff_AlsoStopsHpHelpers()
    {
        var running = new (string, string?)[]
        {
            (Bg, @"C:\Program Files\WindowsApps\AD2F1837.OMENCommandCenter_1\OmenCommandCenterBackground.exe"),
            ("OverlayHelper", @"C:\Program Files\HP\Overlay\OverlayHelper.exe"),
            ("OmenInstallMonitor", @"C:\Program Files\HP\OmenInstallMonitor\OmenInstallMonitor.exe"),
        };
        Assert.Equal(new[] { Bg, "OverlayHelper", "OmenInstallMonitor" }, HubBlocker.ToStop(true, true, running));
        Assert.Equal(new[] { Bg }, HubBlocker.ToStop(true, false, running)); // switch off: only the key blocker
    }

    [Fact]
    public void HubOff_NeverTouchesSameNamedNonHpOrUnknownPaths() =>
        Assert.Empty(HubBlocker.ToStop(false, true, new (string, string?)[]
        {
            ("OverlayHelper", @"C:\Program Files\SomeGame\OverlayHelper.exe"),
            ("OverlayHelper", null), // path unreadable: leave it
        }));

    [Fact]
    public void HubOff_LeavesEverythingWhileHubWindowIsOpen() =>
        Assert.Empty(HubBlocker.ToStop(true, true, new (string, string?)[]
        {
            (Bg, @"C:\Program Files\WindowsApps\AD2F1837.OMENCommandCenter_1\x.exe"), (Ui, null),
            ("OverlayHelper", @"C:\Program Files\HP\Overlay\OverlayHelper.exe"),
        }));

    [Fact] public void HubOff_IsOffByDefault() => Assert.False(new Config().HubOff);
}
