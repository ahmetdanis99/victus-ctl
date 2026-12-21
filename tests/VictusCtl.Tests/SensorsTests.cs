using VictusCtl.Hardware;

namespace VictusCtl.Tests;

public class SensorsTests
{
    // \_TZ.THRM matched Argus' CPU package temp within 1.1 °C on this laptop (2026-12-21).
    [Fact] public void ThermalZone_TenthsKelvin_ToCelsius() => Assert.Equal(88.05, Sensors.ThermalZoneCelsius(3612)!.Value, 2);
    [Fact] public void ThermalZone_Zero_IsUnreadable() => Assert.Null(Sensors.ThermalZoneCelsius(0));
}
