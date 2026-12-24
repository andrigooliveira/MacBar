using System.Runtime.InteropServices;
using System.Text;

namespace MacBar;

/// <summary>Consultas e acoes sobre janelas de outros apps.</summary>
public static partial class Native
{
    public const int SW_MINIMIZE = 6, SW_RESTORE = 9, SW_MAXIMIZE = 3, WM_CLOSE = 0x10, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
    const int GWL_EX = -20;
    const long EX_TOOLWINDOW = 0x80, EX_APPWINDOW = 0x40000, EX_NOACTIVATE = 0x08000000;
    const int DWMWA_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetWindowTextLengthW(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT v, int size);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, StringBuilder s, ref int n);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr process, ref int n, StringBuilder s);

    public static void Focus(IntPtr h)
    {
        if (IsIconic(h))
        {
            WindowGenie.BeforeRestore(h);
            ShowWindowAsync(h, SW_RESTORE);
            KeepInFront(h);
        }
        else _focusing = h;
        SetForegroundWindow(h);
    }

    static IntPtr _focusing; // o ultimo pedido vale mais que os anteriores

    public static void ForgetFocus(IntPtr h) { if (_focusing == h) _focusing = IntPtr.Zero; }

    /// <summary>A janela volta no ritmo dela, e outra pode tomar a frente nesse meio tempo: confere e pede de novo.</summary>
    static async void KeepInFront(IntPtr h)
    {
        const int step = 40, tries = 15, mouseButton = 1;
        _focusing = h;
        for (var i = 0; i < tries; i++)
        {
            await Task.Delay(step);
            if (_focusing != h || GetAsyncKeyState(mouseButton) < 0) return; // a pessoa ja foi para outro lugar
            if (!IsIconic(h) && GetForegroundWindow() != h) SetForegroundWindow(h);
        }
    }

    /// <summary>A janela de app mais a frente que nao esta minimizada.</summary>
    public static IntPtr TopAppWindow()
    {
        var top = IntPtr.Zero;
        EnumWindows((h, _) => { if (!IsAppWindow(h) || IsIconic(h)) return true; top = h; return false; }, IntPtr.Zero);
        return top;
    }

    public static bool IsOwn(IntPtr h) { GetWindowThreadProcessId(h, out var pid); return pid == Environment.ProcessId; }

    public static string TitleOf(IntPtr h)
    {
        var s = new StringBuilder(256);
        GetWindowTextW(h, s, s.Capacity);
        return s.ToString();
    }

    /// <summary>Retangulo visivel, sem a borda invisivel de redimensionar.</summary>
    public static RECT FrameOf(IntPtr h)
    {
        if (DwmGetWindowAttribute(h, DWMWA_FRAME_BOUNDS, out RECT r, Marshal.SizeOf<RECT>()) != 0) GetWindowRect(h, out r);
        return r;
    }

    /// <summary>Mesma regra da barra do Windows para decidir o que e uma janela de app.</summary>
    public static bool IsAppWindow(IntPtr h)
    {
        if (!MayBeApp(h) || ClassOf(h) == "Windows.UI.Core.CoreWindow") return false; // busca, Iniciar etc.
        if (IsCloaked(h) && !WindowGenie.Hides(h)) return false;
        return GetWindowTextLengthW(h) > 0;
    }

    public static bool IsCloaked(IntPtr h) => DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0;

    /// <summary>Conta rapida, que ja descarta dicas, menus e janelas de apoio.</summary>
    public static bool MayBeApp(IntPtr h)
    {
        const long child = 0x40000000;
        if (!IsWindowVisible(h) || (GetWindowLongPtrW(h, -16).ToInt64() & child) != 0) return false;
        var ex = GetWindowLongPtrW(h, GWL_EX).ToInt64();
        return (ex & EX_APPWINDOW) != 0 || (ex & (EX_TOOLWINDOW | EX_NOACTIVATE)) == 0 && GetWindow(h, 4) == IntPtr.Zero;
    }

    /// <summary>Caminho do executavel de um processo, ou vazio.</summary>
    public static string ExeOf(uint pid)
    {
        var p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return "";
        try
        {
            var exe = new StringBuilder(1024);
            var n = exe.Capacity;
            return QueryFullProcessImageNameW(p, 0, exe, ref n) ? exe.ToString() : "";
        }
        finally { CloseHandle(p); }
    }

    /// <summary>Caminho do executavel e, para apps da Store, o identificador do pacote.</summary>
    public static (string Exe, string Aumid) ProcessOf(IntPtr h)
    {
        GetWindowThreadProcessId(h, out var pid);
        var p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return ("", "");
        try
        {
            var exe = new StringBuilder(1024);
            var n = exe.Capacity;
            if (!QueryFullProcessImageNameW(p, 0, exe, ref n)) return ("", "");
            var id = new StringBuilder(256);
            n = id.Capacity;
            return (exe.ToString(), GetApplicationUserModelId(p, ref n, id) == 0 ? id.ToString() : "");
        }
        finally { CloseHandle(p); }
    }
}
