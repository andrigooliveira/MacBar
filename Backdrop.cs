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
    BackdropGlass? _glass;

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
        try
        {
            _glass = new BackdropGlass(_hwnd);
            Theme.Changed += _glass.Paint;
        }
        catch (Exception) { Blur.Attach(this, rounded: true); } // Windows 10: fica o desfoque comum
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_glass is null) return;
        Theme.Changed -= _glass.Paint;
        _glass.Dispose();
    }

    /// <summary>Quanto o vidro recua para caber na prateleira, na medida dela.</summary>
    public double Inset(double corner, double line) =>
        _glass is not null ? line / 2 // termina embaixo do contorno
        : Math.Max(1, (corner - 8) * 0.293 + 0.5); // o canto do Windows tem 8 px e precisa caber inteiro no da prateleira

    /// <summary>Tudo em pixels da tela.</summary>
    public void Place(int x, int y, int width, int height, double corner)
    {
        _glass?.Shape(width, height, (float)corner);
        const uint noZOrder = 0x4, showWindow = 0x40;
        Native.SetWindowPos(_hwnd, IntPtr.Zero, x, y, width, height, Native.SWP_NOACTIVATE | noZOrder | showWindow);
    }

    public void Conceal() => Native.ShowWindow(_hwnd, Native.SW_HIDE);
}
