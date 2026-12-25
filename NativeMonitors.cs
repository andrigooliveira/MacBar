using System.Runtime.InteropServices;

namespace MacBar;

public static partial class Native
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX
    {
        public int Size;
        public RECT Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFOEX info);

    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);

    /// <summary>O monitor de uma janela; uma minimizada conta no monitor para onde ela volta.</summary>
    public static string MonitorOf(IntPtr h, List<(string Name, RECT Bounds, double Scale, bool Primary)> monitors)
    {
        const uint nearest = 2;
        var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>() };
        var name = GetMonitorInfoW(MonitorFromWindow(h, nearest), ref info) ? info.Device : "";
        return monitors.Exists(m => m.Name == name) ? name : monitors.Find(m => m.Primary).Name;
    }

    public static List<(string Name, RECT Bounds, double Scale, bool Primary)> Monitors()
    {
        var all = new List<(string, RECT, double, bool)>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, _, _, _) =>
        {
            var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>() };
            if (!GetMonitorInfoW(m, ref info)) return true;
            GetDpiForMonitor(m, 0, out var dpi, out _);
            all.Add((info.Device, info.Monitor, dpi / 96.0, (info.Flags & 1) != 0));
            return true;
        }, IntPtr.Zero);
        return all;
    }
}
