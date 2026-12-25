using System.Runtime.InteropServices;

namespace MacBar;

public static partial class Native
{
    static List<(IntPtr Window, RECT Bounds)> _stack = [];
    static long _stackAt;

    /// <summary>As janelas na tela, da mais ao fundo para a mais a frente, sem as nossas. Vale por alguns milissegundos.</summary>
    public static List<(IntPtr Window, RECT Bounds)> WindowStack()
    {
        const int cloakedAttr = 14, keep = 12;
        var now = Environment.TickCount64;
        if (now - _stackAt < keep) return _stack;
        _stackAt = now;
        List<(IntPtr, RECT)> found = [];
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h) || IsOwn(h)) return true;
            if (DwmGetWindowAttribute(h, cloakedAttr, out int cloaked, 4) == 0 && cloaked != 0) return true;
            if (GetWindowRect(h, out var r) && r.Right > r.Left && r.Bottom > r.Top) found.Add((h, r));
            return true;
        }, IntPtr.Zero);
        found.Reverse();
        return _stack = found;
    }

    /// <summary>So a area de trabalho: o papel de parede e os icones.</summary>
    public static List<(IntPtr Window, RECT Bounds)> DesktopStack() => [.. WindowStack().Where(w => ClassOf(w.Window) is "Progman" or "WorkerW")];

    public static bool OnScreen(IntPtr h) => IsWindowVisible(h);

    /// <summary>A janela continua sendo desenhada pelo Windows, mas ninguem a ve nem clica nela.</summary>
    public static void Cloak(IntPtr h)
    {
        var on = 1;
        DwmSetWindowAttribute(h, 13, ref on, sizeof(int));
    }

    public static IntPtr OpenMirror(IntPtr target, IntPtr source) => DwmRegisterThumbnail(target, source, out var thumb) == 0 ? thumb : IntPtr.Zero;

    /// <summary>O retangulo da tela que a imagem de uma janela ocupa, e quantos pixels da imagem ha em cada pixel dele.</summary>
    public static (RECT Area, double X, double Y) MeasureMirror(IntPtr thumb, IntPtr source, RECT window)
    {
        if (DwmQueryThumbnailSourceSize(thumb, out var size) != 0 || size.Width < 1 || size.Height < 1) return (window, 1, 1);
        if (size.Width == window.Width && size.Height == window.Height) return (window, 1, 1);
        var frame = FrameOf(source); // em muitas janelas a imagem vem sem a borda invisivel de redimensionar
        if (size.Width == frame.Width) return (frame, 1, 1);
        // Com dois monitores a area de trabalho diz ter o tamanho de um so, mas a imagem segue a janela.
        if (IsShellSurface(source)) return (window, 1, 1);
        return (window, size.Width / (double)window.Width, size.Height / (double)window.Height); // app sem suporte a escala
    }
}
