using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MacBar;

/// <summary>
/// Vidro atras da dock. E uma janela separada porque o desfoque sempre cobre a janela inteira,
/// e a janela da dock e bem maior que a prateleira.
/// </summary>
public sealed class Backdrop : Window
{
    IntPtr _hwnd;

    public IntPtr Handle => _hwnd;

    public Backdrop()
    {
        Title = "MacBar Backdrop";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Left = Top = 0;
        Width = Height = 1;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Native.MakeShellWindow(_hwnd);
        Blur.Attach(this, rounded: true);
    }

    public void Place(int x, int y, int width, int height)
    {
        const uint noZOrder = 0x4, showWindow = 0x40;
        Native.SetWindowPos(_hwnd, IntPtr.Zero, x, y, width, height, Native.SWP_NOACTIVATE | noZOrder | showWindow);
    }

    public void Conceal() => Native.ShowWindow(_hwnd, Native.SW_HIDE);
}
