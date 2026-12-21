using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VictusCtl.UI;

/// <summary>App/tray icon: the user's Victus V (Assets/victus-v.png, embedded). Personal use only: HP trademark.</summary>
public static class AppIcon
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    public static Icon Create(int size = 128) // large source so taskbar (32–48 px at high DPI) scales down, not up
    {
        using var s = typeof(AppIcon).Assembly.GetManifestResourceStream("victus-v.png");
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
