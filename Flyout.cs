using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MacBar;

/// <summary>Painel que cai da barra e fecha ao clicar fora. Desenha os proprios cantos: os do Windows param em 8.</summary>
public sealed class Flyout : Window
{
    readonly Button _anchor;
    readonly FrameworkElement? _under; // o painel fica centrado sob ele
    readonly Border _frame;
    readonly Stack<UIElement> _trail = new(); // paineis para onde o "voltar" leva
    static readonly Thickness Halo = new(28, 6, 28, 34); // espaco da sombra; em cima so 6, para nao cobrir a barra
    bool _closing;

    public Flyout(Button anchor, FrameworkElement content, string title, FrameworkElement? under = null)
    {
        _anchor = anchor;
        _under = under;
        Title = title;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        SetResourceReference(ForegroundProperty, "Fg");
        FontFamily = new("Segoe UI Variable Text");
        FontSize = 13;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        (Content, _frame) = Kit.Surface(content, Halo, 12);
        SizeChanged += (_, _) => Position();
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) CloseOnce(); };
        Deactivated += (_, _) => CloseOnce();
        Closed += (_, _) => { _anchor.Tag = null; Lean.Rest(); };
        _anchor.Tag = "open";
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true; // o Windows avisa "perdeu o foco" no meio do fechamento
        base.OnClosing(e);
    }

    /// <summary>Vai a um painel de detalhes sem fechar.</summary>
    public void Go(FrameworkElement content)
    {
        _trail.Push(_frame.Child);
        _frame.Child = content;
    }

    public void Back()
    {
        if (_trail.TryPop(out var previous)) _frame.Child = previous;
    }

    /// <summary>O ponto esta no painel ou no vao entre ele e a barra?</summary>
    internal bool Holds(Native.POINT c, double barBottom)
    {
        if (_closing || !_frame.IsLoaded) return false;
        var (a, b) = (_frame.PointToScreen(new Point()), _frame.PointToScreen(new Point(_frame.ActualWidth, _frame.ActualHeight)));
        return c.X >= a.X && c.X < b.X && c.Y >= barBottom && c.Y < b.Y;
    }

    public void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Native.MakeToolWindow(new WindowInteropHelper(this).Handle);
        Position();
    }

    void Position()
    {
        var (m, scale) = Native.PrimaryMonitor();
        var p = _anchor.PointToScreen(new Point(_anchor.ActualWidth, _anchor.ActualHeight));
        var left = _under is { } u
            ? u.PointToScreen(new Point(u.ActualWidth / 2, 0)).X / scale - ActualWidth / 2
            : Math.Min(p.X / scale, m.Right / scale - 8) - ActualWidth + Halo.Right;
        Left = Math.Max(left, m.Left / scale + 8 - Halo.Left);
        Top = p.Y / scale + 6 - Halo.Top;
    }
}
