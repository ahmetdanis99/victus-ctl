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
}
