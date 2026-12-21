using VictusCtl.UI;
using Xunit;

namespace VictusCtl.Tests;

public class ShortcutIconsTests
{
    [Theory]
    [InlineData("gauge")]
    [InlineData("victus")]
    public void EnsureIcon_WritesARealIcoPerLogo(string kind)
    {
        var dir = Path.Combine(Path.GetTempPath(), "victus-ctl-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = ShortcutIcons.EnsureIcon(dir, kind);
            Assert.EndsWith($"logo-{kind}.ico", path); // distinct path per logo: Explorer caches icons by path
            var head = File.ReadAllBytes(path)[..4];
            Assert.Equal(new byte[] { 0, 0, 1, 0 }, head); // ICO header
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void EnsureIcon_UnknownKindFallsBackToOurs() =>
        Assert.EndsWith("logo-gauge.ico", ShortcutIcons.EnsureIcon(Path.Combine(Path.GetTempPath(), "victus-ctl-test-" + Guid.NewGuid().ToString("N")), "../x"));
}
