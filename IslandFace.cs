using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MacBar;

/// <summary>Um conteudo da ilha, do mesmo tamanho dos outros: icone a esquerda, texto e algo a direita. Tudo sobre preto.</summary>
public sealed class IslandFace : Grid
{
    static readonly Brush Soft = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255));

    readonly TextBlock _glyph = Kit.Glyph("", 13), _text = Kit.Text("", 12, bold: true), _side = Kit.Text("", 11.5);
    readonly Image _picture = Kit.Picture(null, 18);
    readonly Border _rail, _fill;
    readonly Grid _icon;
    readonly DockPanel _line;

    public IslandFace()
    {
        Opacity = 0;
        IsHitTestVisible = false;
        _glyph.HorizontalAlignment = HorizontalAlignment.Center;
        _glyph.Foreground = _text.Foreground = Brushes.White;
        _side.Foreground = Soft;
        _side.Margin = new(8, 0, 0, 0);
        _fill = new() { Background = Brushes.White, CornerRadius = new(2), HorizontalAlignment = HorizontalAlignment.Left };
        _rail = new() { Height = 4, CornerRadius = new(2), Background = new SolidColorBrush(Color.FromArgb(0x4D, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center, Child = _fill, Visibility = Visibility.Collapsed };
        _rail.SizeChanged += (_, _) => FillRail();
        _icon = new() { Width = 18, Margin = new(0, 0, 7, 0), Children = { _picture, _glyph } };
        _line = Kit.Line(_icon, new Grid { Children = { _text, _rail } }, _side);
        _line.Margin = new(9, 0, 13, 0);
        Children.Add(_line);
    }

    double _level;

    public void Show(string glyph, ImageSource? picture, string text, string side = "", double? level = null, Brush? tint = null)
    {
        _glyph.Text = glyph;
        _glyph.Foreground = tint ?? Brushes.White;
        _glyph.Visibility = picture is null ? Visibility.Visible : Visibility.Collapsed;
        _picture.Source = picture;
        _text.Text = text;
        _side.Text = side;
        _side.Visibility = side == "" ? Visibility.Collapsed : Visibility.Visible;
        _rail.Visibility = level is null ? Visibility.Collapsed : Visibility.Visible;
        _level = level ?? 0;
        FillRail();
    }

    void FillRail() => _fill.Width = Math.Max(0, _rail.ActualWidth * _level);

    /// <summary>Na barra mais baixa o icone encolhe junto.</summary>
    public void Fit(double height) => _picture.Height = height;

    public FrameworkElement Side => _side;

    /// <summary>O lado mostra um simbolo colorido em vez de texto.</summary>
    public void SideAsGlyph(bool on, Brush tint)
    {
        _side.FontFamily = new(on ? "Segoe Fluent Icons" : "Segoe UI Variable Text");
        _side.Foreground = on ? tint : Soft;
    }

    public void Fade(bool on)
    {
        IsHitTestVisible = on;
        BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(140)));
    }
}
