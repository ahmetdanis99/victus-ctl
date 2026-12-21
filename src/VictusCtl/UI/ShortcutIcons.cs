using System.Runtime.InteropServices;

namespace VictusCtl.UI;

/// <summary>
/// Desktop and Start-menu shortcuts follow the logo picker: their icon points at a per-logo .ico written to ProgramData
/// (the installer's shortcuts otherwise show the exe's own icon forever).
/// </summary>
public static class ShortcutIcons
{
    public static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "victus-ctl");

    [DllImport("shell32.dll")] static extern void SHChangeNotify(int eventId, uint flags, IntPtr a, IntPtr b);
    const int SHCNE_ASSOCCHANGED = 0x08000000;

    /// <summary>Writes the embedded .ico for this logo into dir and returns its path. One file per logo: Explorer caches icons by path.</summary>
    public static string EnsureIcon(string dir, string kind)
    {
        var victus = kind == "victus";
        var path = Path.Combine(dir, victus ? "logo-victus.ico" : "logo-gauge.ico");
        if (File.Exists(path)) return path;
        Directory.CreateDirectory(dir);
        using var s = typeof(ShortcutIcons).Assembly.GetManifestResourceStream(victus ? "victus.ico" : "app.ico")
            ?? throw new InvalidOperationException("icon resource missing");
        using var f = File.Create(path);
        s.CopyTo(f);
        return path;
    }

    static IEnumerable<string> Candidates() => new[]
        {
            Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.DesktopDirectory,
            Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs,
        }
        .Select(f => Path.Combine(Environment.GetFolderPath(f), "victus-ctl.lnk"))
        .Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>Points every victus-ctl shortcut that launches exePath at the chosen logo. Best effort; call off the UI thread.</summary>
    public static void Apply(string kind, string exePath)
    {
        var icon = EnsureIcon(Dir, kind);
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        var changed = false;
        try
        {
            foreach (var lnk in Candidates().Where(File.Exists))
            {
                dynamic sc = shell.CreateShortcut(lnk);
                string target = sc.TargetPath;
                // Only our own install's shortcuts (a dev build in bin\ must not repoint them).
                if (!string.Equals(Path.GetFullPath(target), Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase)) continue;
                sc.IconLocation = icon + ",0";
                sc.Save();
                changed = true;
            }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
        if (changed) SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero); // make Explorer redraw the icons
    }
}
