using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>Uma janela do Windows sem nada do WPF, que por si ja pesaria. Vive na thread da animacao.</summary>
public abstract class GenieSurface : IDisposable
{
    delegate IntPtr WindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS { public uint Style; public WindowProc Proc; public int ClassExtra, WindowExtra; public IntPtr Instance, Icon, Cursor, Background; public string? Menu; public string Name; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WNDCLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowExW(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);

    const string ClassName = "MacBar.Genie";
    static readonly WindowProc Proc = DefWindowProcW; // referencia viva: o Windows chama este delegate

    static GenieSurface()
    {
        var c = new WNDCLASS { Proc = Proc, Name = ClassName };
        RegisterClassW(ref c);
    }

    public IntPtr Handle { get; private set; }

    protected GenieSurface(uint style)
    {
        const uint clickThrough = 0x20, toolWindow = 0x80, noActivate = 0x08000000, popup = 0x80000000;
        Handle = CreateWindowExW(clickThrough | toolWindow | noActivate | style, ClassName, "MacBar Genie", popup, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (Handle == IntPtr.Zero) throw new Win32Exception();
        Native.MakeGlass(Handle);
        Native.SkipTransitions(Handle);
    }

    /// <summary>"behind" e a janela atras da qual ficar; zero para ficar na frente de tudo.</summary>
    protected void Place(RECT area, IntPtr behind)
    {
        const uint show = 0x40;
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, area.Left, area.Top, area.Width, area.Height, Native.SWP_NOACTIVATE | show);
        if (behind != IntPtr.Zero) Native.SetWindowPos(Handle, behind, area.Left, area.Top, area.Width, area.Height, Native.SWP_NOACTIVATE);
    }

    public virtual void Dispose()
    {
        if (Handle != IntPtr.Zero) DestroyWindow(Handle);
        Handle = IntPtr.Zero;
    }
}

/// <summary>Mostra na hora a ultima imagem que o Windows tem de uma janela, mesmo minimizada.</summary>
public sealed class GenieMirror() : GenieSurface(0)
{
    IntPtr _mirror;

    public bool Show(IntPtr window, RECT area, IntPtr behind)
    {
        _mirror = Native.StartMirror(Handle, window, out _, out _);
        if (_mirror == IntPtr.Zero) return false;
        Native.PlaceMirror(_mirror, new RECT { Right = area.Width, Bottom = area.Height });
        Place(area, behind);
        return true;
    }

    public override void Dispose()
    {
        if (_mirror != IntPtr.Zero) Native.EndMirror(_mirror);
        _mirror = IntPtr.Zero;
        base.Dispose();
    }
}

/// <summary>Janela transparente onde a imagem de outra janela aparece parada ou escorre para a dock.</summary>
public sealed class GenieWindow : GenieSurface
{
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int Size, Width, Height; public short Planes, Bits; public int Compression, Bytes, X, Y, Used, Important, Colors; }
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern unsafe IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO info, uint usage, out byte* bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref Native.POINT at, ref SIZE size, IntPtr dc, ref Native.POINT from, uint key, ref BLEND blend, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();

    readonly GenieImage _image;
    readonly GeniePainter _painter;
    readonly RECT _area, _frame;
    readonly Native.POINT _to;
    readonly double _neck;
    readonly IntPtr _dc, _bitmap, _before;
    readonly unsafe byte* _canvas;
    bool _closed;

    /// <summary>Fica com a imagem e a solta no fim. Medidas em pixels da tela.</summary>
    public unsafe GenieWindow(GenieImage image, RECT frame, Native.POINT to, double neck) : base(0x80000)
    {
        (_image, _painter, _frame, _to, _neck) = (image, new GeniePainter(image), frame, to, neck);
        _area = new RECT
        {
            Left = Math.Min(frame.Left, to.X - (int)neck), Top = frame.Top,
            Right = Math.Max(frame.Right, to.X + (int)neck), Bottom = Math.Max(frame.Bottom, to.Y)
        };
        _dc = CreateCompatibleDC(IntPtr.Zero);
        var info = new BITMAPINFO { Size = 40, Width = _area.Width, Height = -_area.Height, Planes = 1, Bits = 32 };
        _bitmap = CreateDIBSection(_dc, ref info, 0, out _canvas, IntPtr.Zero, 0);
        if (_bitmap == IntPtr.Zero) { Dispose(); throw new OutOfMemoryException(); }
        _before = SelectObject(_dc, _bitmap);
    }

    unsafe void Paint(double t)
    {
        const uint alpha = 2;
        _painter.Draw(t, _canvas, _area, _frame, _to, _neck);
        var at = new Native.POINT { X = _area.Left, Y = _area.Top };
        var size = new SIZE { Width = _area.Width, Height = _area.Height };
        var origin = default(Native.POINT);
        var blend = new BLEND { Alpha = 255, Format = 1 };
        UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref size, _dc, ref origin, 0, ref blend, alpha);
    }

    /// <summary>Deixa a imagem parada logo abaixo da janela de verdade: quando ela sumir, nada muda na tela.</summary>
    public void Prime(IntPtr window)
    {
        const uint show = 0x40;
        Paint(0);
        Native.SetWindowPos(Handle, window, _area.Left, _area.Top, _area.Width, _area.Height, Native.SWP_NOACTIVATE | show);
    }

    /// <summary>Escorre a imagem ate o icone, ou sai dele com "reverse". "started" vem quando ela ja encobre o que havia embaixo.</summary>
    public async Task Pour(bool reverse, IntPtr behind, double ms, Action started, CancellationToken cancel)
    {
        const int covered = 3;
        Paint(reverse ? 1 : 0);
        Place(_area, behind);
        var clock = Stopwatch.StartNew();
        for (var frames = 1; ; frames++)
        {
            await Task.Run(DwmFlush, CancellationToken.None); // o ritmo e o do monitor
            if (_closed) return;
            var t = Math.Min(1, clock.Elapsed.TotalMilliseconds / ms);
            Paint(reverse ? 1 - t : t);
            if (frames == covered) started();
            if (t >= 1 || cancel.IsCancellationRequested) return;
        }
    }

    public GenieImage Image => _image;
    public void Hide() => Native.ShowWindow(Handle, Native.SW_HIDE);

    public override void Dispose()
    {
        if (_closed) return;
        _closed = true;
        base.Dispose();
        if (_before != IntPtr.Zero) SelectObject(_dc, _before);
        if (_bitmap != IntPtr.Zero) DeleteObject(_bitmap);
        if (_dc != IntPtr.Zero) DeleteDC(_dc);
        _painter.Dispose();
        _image.Dispose();
    }
}
