using System.Windows;
using System.Windows.Interop;

namespace MacBar;

/// <summary>Visao grande de uma janela, ao vivo, no espaco livre acima das miniaturas. Nao traz a janela para a frente.</summary>
public sealed class WindowPeek : Window
{
    const double Space = 16, TopBarSpace = 28;

    readonly IntPtr _hwnd;
    IntPtr _mirror;

    /// <summary>A janela mostrada agora, ou zero.</summary>
    public IntPtr Shown { get; private set; }

    public WindowPeek(Window? owner)
    {
        Owner = owner;
        Title = "MacBar Peek";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SetResourceReference(BackgroundProperty, "Knob");
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(_hwnd)!.AddHook(WndProc);
        Native.MakeShellWindow(_hwnd);
        Native.RoundCorners(_hwnd, true); // recorta tambem a imagem
    }

    static IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg != Native.WM_MOUSEACTIVATE) return IntPtr.Zero;
        handled = true;
        return Native.MA_NOACTIVATE;
    }

    /// <summary>Mostra a janela inteira, sem passar do tamanho real. "bottom" e o limite de baixo, em pixels.</summary>
    public void Open(IntPtr window, int bottom, (RECT Bounds, double Scale) area)
    {
        if (window == Shown) return;
        var mirror = Native.StartMirror(_hwnd, window, out var width, out var height);
        if (mirror == IntPtr.Zero) { Dismiss(); return; }
        var (m, scale) = area;
        var margin = Space * scale;
        double top = m.Top + TopBarSpace * scale + margin, roomX = m.Width - 2 * margin, roomY = bottom - margin - top;
        var fit = Math.Min(1, Math.Min(roomX / width, roomY / height));
        int w = (int)(width * fit), h = (int)(height * fit);
        if (w < 1 || h < 1) { Native.EndMirror(mirror); Dismiss(); return; }
        int x = m.Left + (m.Width - w) / 2, y = (int)(top + (roomY - h) / 2);

        var old = _mirror;
        (_mirror, Shown) = (mirror, window);
        void Place() => Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, w, h, Native.SWP_NOACTIVATE);
        Place();
        Native.PlaceMirror(mirror, new RECT { Right = w, Bottom = h });
        if (old != IntPtr.Zero) Native.EndMirror(old); // depois da nova, para nao piscar
        if (!IsVisible) { Show(); Place(); }
    }

    public void Dismiss()
    {
        if (Shown == IntPtr.Zero) return;
        Hide();
        Release();
    }

    void Release()
    {
        if (_mirror != IntPtr.Zero) Native.EndMirror(_mirror);
        (_mirror, Shown) = (IntPtr.Zero, IntPtr.Zero);
    }

    protected override void OnClosed(EventArgs e)
    {
        Release();
        base.OnClosed(e);
    }
}
