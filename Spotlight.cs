using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace MacBar;

/// <summary>Um resultado da busca. O escolhido fica azul.</summary>
public sealed class HitRow : Border
{
    readonly TextBlock _name, _detail;
    readonly TextBlock? _glyph;

    public Hit Hit { get; }

    public HitRow(Hit hit, string right)
    {
        Hit = hit;
        CornerRadius = new(8);
        Padding = new(10, 6, 12, 6);
        Background = Brushes.Transparent;
        _name = Kit.Text(hit.Name, 14);
        _detail = Kit.Text(hit.Detail, 11.5);
        if (hit.Detail == "") _detail.Visibility = Visibility.Collapsed; // o nome fica no meio da linha
        FrameworkElement icon;
        if (Glyph(hit.Kind) is { } glyph) icon = _glyph = Kit.Glyph(glyph, 20);
        else
        {
            var image = Kit.Picture(null, 30);
            LoadIcon(image, hit);
            icon = image;
        }
        var slot = new Grid { Width = 32, Height = 32, Margin = new(0, 0, 12, 0), Children = { icon } };
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        var side = Kit.Text(right, 11.5, dim: true);
        side.Margin = new(12, 0, 0, 0);
        Child = Kit.Line(slot, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _name, _detail } }, side);
        AutomationProperties.SetName(this, hit.Name);
        Select(false);
    }

    static string? Glyph(HitKind kind) => kind switch { HitKind.Answer => "\uE8EF", HitKind.Timer => "\uE916", HitKind.Setting => "\uE713", HitKind.Web => "\uE774", _ => null };

    static async void LoadIcon(Image image, Hit hit)
    {
        // Programa: usa o pack da dock e fica guardado. Arquivo: o icone vem do disco, sem travar a digitacao.
        if (hit.Kind == HitKind.App) AppIcons.Show(image, hit.Key, hit.Name);
        else image.Source = await Task.Run(() => ShellApi.Icon(hit.Key, 64));
    }

    public void Select(bool on)
    {
        if (on) SetResourceReference(BackgroundProperty, "Accent"); else Background = Brushes.Transparent;
        Paint(_name, on, "Fg");
        Paint(_detail, on, "Dim");
        if (_glyph is not null) Paint(_glyph, on, "Fg");
    }

    static void Paint(TextBlock text, bool on, string normal)
    {
        if (on) text.Foreground = Brushes.White; else text.SetResourceReference(TextBlock.ForegroundProperty, normal);
    }
}

/// <summary>Busca no estilo do Spotlight. Setas escolhem, Enter abre, Ctrl+Enter mostra o arquivo na pasta e Esc fecha.</summary>
public sealed class Spotlight : SearchWindow
{
    const double PanelWidth = 640;

    readonly FrameworkElement _line = Kit.Divider();

    public Spotlight() : base(Tr("Busca"), Tr("Busca"), 22, 56, 470)
    {
        Width = PanelWidth + 2 * Halo;
        _line.Margin = new(0, 0, 0, 8);
        _line.SetBinding(VisibilityProperty, new Binding(nameof(Visibility)) { Source = Hits.View });
        Content = Kit.Surface(new StackPanel { Children = { Field, _line, Hits.View } }, new(Halo), role: GlassRole.Search).Root;

        var (m, scale) = Native.PrimaryMonitor();
        Left = m.Left / scale + (m.Width / scale - Width) / 2;
        Top = m.Top / scale + m.Height / scale * 0.2 - Halo;
    }
}
