using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VictusCtl.UI;

/// <summary>
/// App/tray icon. "gauge": our own mark (Assets/icon.svg rendered to Assets/app-icon.png), the default.
/// "victus": HP's V (Assets/victus-v.png), personal use only: HP trademark.
/// </summary>
public static class AppIcon
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    public static readonly string[] Kinds = { "gauge", "victus" };

    public static Icon Create(string kind = "gauge", int size = 128) // large source so taskbar (32–48 px at high DPI) scales down, not up
    {
        using var s = typeof(AppIcon).Assembly.GetManifestResourceStream(kind == "victus" ? "victus-v.png" : "app-icon.png");
        if (s == null) return (Icon)SystemIcons.Application.Clone();
        using var src = new Bitmap(s);
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Color.Transparent);
            g.DrawImage(src, 0, 0, size, size);
        }
        var h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        return icon;
    }
}
