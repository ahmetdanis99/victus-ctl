using VictusCtl.Hardware;

namespace VictusCtl.Tests;

public class VictusHardwareTests
{
    // Real reads 2026-12-21: fan-level get 24-24 while fan-speed bytes 2..3 = 0x0E09 = 3593 rpm → level is rpm/100.
    [Fact] public void Rpm_FromLevelGet() =>
        Assert.Equal((3600, 3500), VictusHardware.RpmFromLevels(new byte[] { 0x24, 0x23, 0, 0 }));

    [Fact] public void Rpm_ShortData_IsZero() =>
        Assert.Equal((0, 0), VictusHardware.RpmFromLevels(new byte[] { 0x24 }));
}
