using System.Runtime.InteropServices;
using System.Text;

namespace MacBar;

[StructLayout(LayoutKind.Sequential)]
public struct RECT
{
    public int Left, Top, Right, Bottom;
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

[StructLayout(LayoutKind.Sequential)]
public struct APPBARDATA
{
    public int cbSize;
    public IntPtr hWnd;
    public uint uCallbackMessage;
    public uint uEdge;
    public RECT rc;
    public IntPtr lParam;
    public static APPBARDATA For(IntPtr hwnd) => new() { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = hwnd };
}

[StructLayout(LayoutKind.Sequential)]
public struct MONITORINFO
{
    public int cbSize;
    public RECT rcMonitor, rcWork;
    public uint dwFlags;
}

public static partial class Native
{
    public const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABM_GETSTATE = 4, ABM_SETSTATE = 10;
    public const uint ABE_TOP = 1;
    public const int ABN_POSCHANGED = 1;
    public const int ABS_AUTOHIDE = 1;
    public const int SW_HIDE = 0, SW_SHOWNA = 8;
    public const uint EVENT_OBJECT_SHOW = 0x8002;
    public const int WM_DISPLAYCHANGE = 0x7E, WM_HOTKEY = 0x312, WM_DPICHANGED = 0x2E0;
    public const uint SWP_NOACTIVATE = 0x10;
    public static readonly IntPtr HWND_TOPMOST = new(-1), HWND_BOTTOM = new(1);

    public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr l);
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);

    [DllImport("shell32.dll", EntryPoint = "SHAppBarMessage")] static extern UIntPtr SendAppBar(uint msg, ref APPBARDATA data);

    /// <summary>Fala direto com o Explorer: pela nossa bandeja, os pedidos de espaco deste processo se perdem.</summary>
    public static UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data)
    {
        using (TrayHost.StepAside()) return SendAppBar(msg, ref data);
    }

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string cls, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string cls, string? name);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtrW(IntPtr h, int i);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtrW(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(long pt, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessageW(string s);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc cb, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);

    public static string ClassOf(IntPtr h)
    {
        var s = new StringBuilder(128);
        GetClassNameW(h, s, s.Capacity);
        return s.ToString();
    }

    /// <summary>Fora do Alt+Tab e sem roubar o foco do app em uso.</summary>
    public static void MakeShellWindow(IntPtr h)
    {
        const int GWL_EXSTYLE = -20;
        const long TOOLWINDOW = 0x80, NOACTIVATE = 0x08000000;
        SetWindowLongPtrW(h, GWL_EXSTYLE, new IntPtr(GetWindowLongPtrW(h, GWL_EXSTYLE).ToInt64() | TOOLWINDOW | NOACTIVATE));
    }

    /// <summary>Fora do Alt+Tab, mas pode receber foco.</summary>
    public static void MakeToolWindow(IntPtr h) => SetWindowLongPtrW(h, -20, new IntPtr(GetWindowLongPtrW(h, -20).ToInt64() | 0x80));

    /// <summary>O monitor principal sempre contem o ponto (0,0).</summary>
    public static (RECT Bounds, double Scale) PrimaryMonitor()
    {
        var m = MonitorFromPoint(0, 1);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfoW(m, ref info);
        GetDpiForMonitor(m, 0, out var dpi, out _);
        return (info.rcMonitor, dpi / 96.0);
    }
}
