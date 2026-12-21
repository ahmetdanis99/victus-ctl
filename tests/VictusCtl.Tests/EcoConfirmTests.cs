using VictusCtl.UI;
using Xunit;

namespace VictusCtl.Tests;

public class EcoConfirmTests
{
    [Fact]
    public void ProcessesAndHdmi() =>
        Assert.Equal("NVIDIA kapatılacak. Kullanan programlar: a.exe, b.exe. Harici monitör kararabilir. Devam edilsin mi?",
            EcoConfirm.BuildMessage(new[] { "a.exe", "b.exe" }, true));

    [Fact]
    public void ProcessesOnly() =>
        Assert.Equal("NVIDIA kapatılacak. Kullanan programlar: a.exe. Devam edilsin mi?",
            EcoConfirm.BuildMessage(new[] { "a.exe" }, false));

    [Fact]
    public void EmptyWithHdmi() =>
        Assert.Equal("NVIDIA kapatılacak. Harici monitör kararabilir. Devam edilsin mi?",
            EcoConfirm.BuildMessage(Array.Empty<string>(), true));
}
