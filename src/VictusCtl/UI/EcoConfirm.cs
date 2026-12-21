namespace VictusCtl.UI;

public static class EcoConfirm
{
    public static bool Ask(IReadOnlyList<string> processes, bool externalDisplay) =>
        MessageBox.Show(BuildMessage(processes, externalDisplay), "victus-ctl", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning) == DialogResult.Yes;

    internal static string BuildMessage(IReadOnlyList<string> processes, bool externalDisplay) =>
        "NVIDIA kapatılacak. "
        + (processes.Count > 0 ? $"Kullanan programlar: {string.Join(", ", processes)}. " : "")
        + (externalDisplay ? "Harici monitör kararabilir. " : "")
        + "Devam edilsin mi?";
}
