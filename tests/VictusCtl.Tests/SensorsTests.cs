using VictusCtl.Hardware;

namespace VictusCtl.Tests;

public class SensorsTests
{
    // \_TZ.THRM matched Argus' CPU package temp within 1.1 °C on this laptop (2026-12-21).
    [Fact] public void ThermalZone_TenthsKelvin_ToCelsius() => Assert.Equal(88.05, Sensors.ThermalZoneCelsius(3612)!.Value, 2);
    [Fact] public void ThermalZone_Zero_IsUnreadable() => Assert.Null(Sensors.ThermalZoneCelsius(0));

    // Real output on this laptop: "38.84, 0". Under the Turkish culture '.' is a thousands separator (read as 3884).
    [Fact] public void NvidiaSmi_DecimalPoint_TurkishCulture()
    {
        var old = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = new("tr-TR");
        try { Assert.Equal((38.84, 0.0), Sensors.ParseNvidiaSmi("38.84, 0\r\n")); }
        finally { System.Globalization.CultureInfo.CurrentCulture = old; }
    }

    [Fact] public void NvidiaSmi_Garbage_IsNull() => Assert.Null(Sensors.ParseNvidiaSmi("No devices were found"));
}
