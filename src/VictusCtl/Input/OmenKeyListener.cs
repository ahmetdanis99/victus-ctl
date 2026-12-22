using System.Management;
using System.Runtime.InteropServices;
using VictusCtl.Core;
using VictusCtl.Hardware;

namespace VictusCtl.Input;

public class OmenKeyListener : IDisposable
{
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    private ManagementEventWatcher? _w;
    public event Action<Modifiers>? Pressed; // raised on a background thread

    public void Start()
    {
        _w = new ManagementEventWatcher(new ManagementScope(@"root\wmi"), new WqlEventQuery("SELECT * FROM hpqBEvnt"));
        _w.EventArrived += (_, e) =>
        {
            var o = e.NewEvent;
            if (Convert.ToInt32(o[BiosCodes.EventIdProp]) != BiosCodes.OmenKeyEventId ||
                Convert.ToInt32(o[BiosCodes.EventDataProp]) != BiosCodes.OmenKeyEventData) return;
            Pressed?.Invoke(CurrentModifiers());
        };
        _w.Start();
    }

    public static Modifiers CurrentModifiers() =>
        ((GetAsyncKeyState(0x10) & 0x8000) != 0 ? Modifiers.Shift : 0) |
        ((GetAsyncKeyState(0x11) & 0x8000) != 0 ? Modifiers.Ctrl : 0) |
        ((GetAsyncKeyState(0x12) & 0x8000) != 0 ? Modifiers.Alt : 0) |
        ((GetAsyncKeyState(0x6F) & 0x8000) != 0 ? Modifiers.NumDivide : 0); // VK_DIVIDE: numpad only

    public void Dispose() { _w?.Stop(); _w?.Dispose(); }
}
