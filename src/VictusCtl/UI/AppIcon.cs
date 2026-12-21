using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VictusCtl.UI;

/// <summary>Plain app icon drawn at runtime: navy disc with a thin orange ring. No logo.</summary>
// shortcut: generated, not a designed .ico; replace with a real icon file if the user wants one.
public static class AppIcon
{
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    public static Icon Create(int size = 64)
    {
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            float pad = size * 0.06f, ring = size * 0.12f;
            using var navy = new SolidBrush(Color.FromArgb(12, 20, 40));
            g.FillEllipse(navy, pad, pad, size - 2 * pad, size - 2 * pad);
            using var orange = new Pen(Color.FromArgb(255, 106, 0), ring);
            var r = pad + ring;
            g.DrawArc(orange, r, r, size - 2 * r, size - 2 * r, -60, 300);
        }
        var h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        DestroyIcon(h);
        return icon;
    }
}
