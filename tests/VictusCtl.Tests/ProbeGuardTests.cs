using VictusCtl.Hardware;
using Xunit;

namespace VictusCtl.Tests;

public class ProbeGuardTests
{
    [Fact] public void ProbeGuard_Null_Refuses() => Assert.Equal("Sıcaklık okunamıyor, test yapılmadı.", ProbeGuard.Refuse(null));
    [Fact] public void ProbeGuard_Zero_Refuses() => Assert.NotNull(ProbeGuard.Refuse(0));
    [Fact] public void ProbeGuard_Hot_Refuses() => Assert.Equal("Sıcaklık 80°C, 80°C altına inmeden test yapılmaz.", ProbeGuard.Refuse(80.0));
    [Fact] public void ProbeGuard_Cool_Allows() => Assert.Null(ProbeGuard.Refuse(65.0));
}
