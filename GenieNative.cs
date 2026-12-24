using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>O que a animacao genie pede ao Windows.</summary>
public static unsafe partial class Native
{
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProvider { [PreserveSig] int QueryService(ref Guid service, ref Guid id, out IntPtr result); }

    [StructLayout(LayoutKind.Sequential)]
    struct WINDOWPLACEMENT { public int Length, Flags, Show; public POINT Min, Max; public RECT Normal; }

    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
    [DllImport("user32.dll", EntryPoint = "IsWindow")] public static extern bool Exists(IntPtr h);

    [ThreadStatic] static IServiceProvider? _shell; // cada thread com a sua: o objeto pertence a quem o criou
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    /// <summary>Alt ou Windows apertado: pode vir um atalho de minimizar ou fechar.</summary>
    public static bool ShortcutKeyDown => new[] { 0x12, 0x5B, 0x5C }.Any(k => GetAsyncKeyState(k) < 0);

    /// <summary>
    /// Deixa a janela de outro app invisivel sem tirar o foco nem mudar o estado dela; a imagem continua disponivel.
    /// false se o Windows nao deixou.
    /// </summary>
    public static bool Cloak(IntPtr h, bool on)
    {
        IntPtr views = IntPtr.Zero, view = IntPtr.Zero, app = IntPtr.Zero;
        try
        {
            _shell ??= (IServiceProvider)Activator.CreateInstance(Type.GetTypeFromCLSID(new("C2F03A33-21F5-47FA-B4BB-156362A2F239"))!)!;
            Guid collection = new("1841C6D7-4F9D-42C0-AF41-8747538F10E5"), application = new("372E1D3B-38D3-42E4-A15B-8AB2B178F513");
            if (_shell.QueryService(ref collection, ref collection, out views) != 0 || views == IntPtr.Zero) return false;
            const int viewForWindow = 6, setCloak = 12;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)(*(IntPtr**)views)[viewForWindow])(views, h, &view) != 0 || view == IntPtr.Zero) return false;
            // Em uma versao do Windows com outra interface, esta consulta falha e nada e chamado as cegas.
            if (Marshal.QueryInterface(view, in application, out app) != 0) return false;
            return ((delegate* unmanaged[Stdcall]<IntPtr, uint, int, int>)(*(IntPtr**)app)[setCloak])(app, 1, on ? 2 : 0) == 0;
        }
        catch (Exception e) when (e is COMException or InvalidCastException or InvalidComObjectException)
        {
            _shell = null; // o Explorer reiniciou
            return false;
        }
        finally
        {
            foreach (var p in new[] { app, view, views }) if (p != IntPtr.Zero) Marshal.Release(p);
        }
    }

    /// <summary>Monitor em que a maior parte da area esta.</summary>
    public static (RECT Bounds, RECT Work, double Scale) MonitorOf(RECT r)
    {
        var m = MonitorFromRect(ref r, 2);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfoW(m, ref info);
        GetDpiForMonitor(m, 0, out var dpi, out _);
        return (info.rcMonitor, info.rcWork, dpi / 96.0);
    }

    /// <summary>Onde uma janela minimizada estava, se nao chegamos a ve-la aberta.</summary>
    public static RECT RestoredFrameOf(IntPtr h)
    {
        const int toMaximized = 2;
        var p = new WINDOWPLACEMENT { Length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        GetWindowPlacement(h, ref p);
        var (_, work, _) = MonitorOf(p.Normal);
        return (p.Flags & toMaximized) != 0 ? work : p.Normal;
    }

    /// <summary>Janela com moldura de app, e nao aviso, menu ou painel sem borda.</summary>
    public static bool HasFrame(IntPtr h)
    {
        const long thickFrame = 0x40000, minimizeBox = 0x20000;
        return (GetWindowLongPtrW(h, -16).ToInt64() & (thickFrame | minimizeBox)) != 0;
    }

    public static bool FillsMonitor(IntPtr h) => Fills(h, MonitorOf(FrameOf(h)).Bounds);
}
