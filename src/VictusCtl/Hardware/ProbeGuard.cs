namespace VictusCtl.Hardware;

public static class ProbeGuard
{
    // null = OK to run a write step; otherwise the Turkish refusal reason.
    public static string? Refuse(double? cpuTempC)
    {
        if (cpuTempC is not double t || t <= 0 || t >= 120) return "Sıcaklık okunamıyor, test yapılmadı.";
        if (t >= 80) return $"Sıcaklık {t:0}°C, 80°C altına inmeden test yapılmaz.";
        return null;
    }
}
