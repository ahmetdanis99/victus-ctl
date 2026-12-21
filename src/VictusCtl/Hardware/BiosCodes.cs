namespace VictusCtl.Hardware;

// Every value below is a CANDIDATE, confirm by probe (docs/spike-results.md).
// Sources: Linux drivers/platform/x86/hp/hp-wmi.c and OmenMon (github.com/OmenMon/OmenMon), from memory.
internal static class BiosCodes
{
    public const int Command = 0x20008;          // gaming commands (hp-wmi HPWMI_GAMING / OmenMon)

    public const int FanCount = 0x10;            // candidate, confirm by probe (OmenMon)
    public const int FanSpeedGet = 0x11;         // candidate, confirm by probe (hp-wmi HPWMI_GET_FAN... / OmenMon): bytes {cpu, gpu} in 100 RPM
    public const int ThermalSet = 0x1A;          // candidate, confirm by probe (hp-wmi HPWMI_SET_PERFORMANCE_MODE)
    public const int Temperature = 0x23;         // candidate, confirm by probe (OmenMon GetTemperature, input {1}); data[0] = °C
    public const int MaxFanGet = 0x26;           // candidate, confirm by probe (OmenMon)
    public const int MaxFanSet = 0x27;           // candidate, confirm by probe (OmenMon / hp-wmi)
    public const int DesignData = 0x28;          // candidate, confirm by probe (OmenMon)
    public const int FanLevelGet = 0x2D;         // candidate, confirm by probe (OmenMon)
    public const int FanLevelSet = 0x2E;         // candidate, confirm by probe (OmenMon), input {cpu, gpu}

    // thermal mode bytes, input {0xFF, mode, 0, 0}
    public const byte ThermalDefault = 0x00;     // candidate, confirm by probe (hp-wmi Victus profile default)
    public const byte ThermalPerformance = 0x01; // candidate, confirm by probe (hp-wmi Victus performance)
    public const byte ThermalQuiet = 0x03;       // candidate, confirm by probe (hp-wmi Victus eco/quiet)
    public static readonly byte[] ThermalV1 = { 0x30, 0x31, 0x50 }; // candidate, confirm by probe (V1 boards: default/performance/quiet)

    public const int MaxFanLevelFallback = 45;   // measured 2026-12-21: level 50 requested → 4500/4300 rpm (hardware ceiling)
    public const int MinRunLevel = 15;           // 1500 rpm; lowest verified running level was 19, below 15 is untested

    // OMEN key, hpqBEvnt
    public const int OmenKeyEventId = 29;        // candidate, confirm by probe (hp-wmi HPWMI_OMEN_KEY = 0x1D)
    public const int OmenKeyEventData = 8613;    // candidate, confirm by probe (hp-wmi OMEN key code 0x21A5)
    public const string EventIdProp = "EventId";     // candidate, confirm by probe (property names)
    public const string EventDataProp = "EventData"; // candidate, confirm by probe
}
