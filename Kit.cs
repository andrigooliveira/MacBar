using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Pecas dos paineis que caem da barra.</summary>
public static class Kit
{
    public const double PanelWidth = 288;

    /// <summary>Desenha uma vez e reaproveita: refazer a sombra a cada quadro e o que mais pesa em um painel.</summary>
    public static BitmapCache Still()
    {
        var cache = new BitmapCache(Native.PrimaryMonitor().Scale) { SnapsToDevicePixels = true };
        cache.Freeze();
        return cache;
    }

    /// <summary>O fundo de todo painel: cor, borda, cantos e sombra. A borda volta a parte porque e nela que o conteudo mora.</summary>
    public static (Grid Root, Border Frame) Surface(UIElement content, Thickness halo, double padding = 0, GlassRole role = GlassRole.Panel, double corner = 18, Brush? fill = null)
    {
        CornerRadius corners = new(corner);
        // A sombra fica em uma camada separada: um efeito sobre o texto o deixaria borrado.
        var back = new Border { CornerRadius = corners, Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.5 } };
        if (fill is null) back.SetResourceReference(Border.BackgroundProperty, "FlyoutBrush"); else back.Background = fill;
        var frame = new Border { CornerRadius = corners, BorderThickness = new(1), Padding = new(padding), Child = content };
        frame.SetResourceReference(Border.BorderBrushProperty, role switch { GlassRole.Search => "SearchRim", GlassRole.Start => "StartRim", _ => "PanelRim" });
        return (new Grid { Margin = halo, Children = { new Border { Child = back, CacheMode = Still() }, new GlassPane { Role = role, Corner = corners.TopLeft }, frame } }, frame);
    }

    public static TextBlock Text(string text, double size = 13, bool dim = false, bool bold = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        if (bold) t.FontWeight = FontWeights.SemiBold;
        if (dim) t.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        return t;
    }

    public static TextBlock Glyph(string glyph, double size = 16) => new()
    {
        Text = glyph, FontFamily = new("Segoe Fluent Icons"), FontSize = size, Width = size + 4,
        TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };

    public static Button Round(string glyph, string name, Action click, double size = 32)
    {
        var b = new Button { Content = glyph, Width = size, Height = size, FontSize = size * 0.45, ToolTip = name };
        b.SetResourceReference(FrameworkElement.StyleProperty, "RoundButton");
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    public static Button Plain(string text, Action click)
    {
        var b = new Button { Content = text, Margin = new(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        b.SetResourceReference(FrameworkElement.StyleProperty, "CapsuleButton");
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Linha inteira clicavel.</summary>
    public static Button Row(UIElement content, string name, Action click)
    {
        var b = new Button { Content = content };
        b.SetResourceReference(FrameworkElement.StyleProperty, "ListRow");
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Linha de menu so com texto, como "Ajustes de Som…".</summary>
    public static Button Item(string text, Action click) => Row(Text(text), text, click);

    /// <summary>Icone em um circulo: azul quando esta ligado.</summary>
    public static Button Circle(string glyph, bool on, string name, Action click, double size = 26)
    {
        var b = new Button { Width = size, Height = size, Content = Glyph(glyph, size * 0.5), VerticalAlignment = VerticalAlignment.Center };
        b.SetResourceReference(FrameworkElement.StyleProperty, "CircleButton");
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        Light(b, on);
        return b;
    }

    public static void Light(Button circle, bool on)
    {
        circle.SetResourceReference(Control.BackgroundProperty, on ? "Accent" : "CircleBrush");
        if (on) circle.Foreground = Brushes.White; else circle.SetResourceReference(Control.ForegroundProperty, "Fg");
    }

    /// <summary>Linha de lista: circulo, nome, uma segunda linha opcional e algo na ponta.</summary>
    public static Button Entry(string glyph, bool on, string name, string status, Action click, params UIElement[] right)
    {
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 6, 0), Children = { Text(name) } };
        if (status != "")
        {
            var s = Text(status, 11.5, dim: true);
            s.TextWrapping = TextWrapping.Wrap;
            texts.Children.Add(s);
        }
        return Row(Line(Circle(glyph, on, name, click, 22), texts, right), name, click);
    }

    public static Border Card(UIElement content)
    {
        var b = new Border { CornerRadius = new(12), BorderThickness = new(1), Padding = new(9, 6, 9, 6), Child = content };
        b.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        b.SetResourceReference(Border.BorderBrushProperty, "CardBorder");
        return b;
    }

    /// <summary>Cartao inteiro clicavel.</summary>
    public static Button CardButton(UIElement content, string name, Action click)
    {
        var b = new Button { Content = content };
        b.SetResourceReference(FrameworkElement.StyleProperty, "CardButton");
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }

    public static CheckBox Switch(string name, bool on, Action<bool> changed)
    {
        var c = new CheckBox { IsChecked = on, Margin = new(8, 0, 4, 0) };
        c.SetResourceReference(FrameworkElement.StyleProperty, "Switch");
        AutomationProperties.SetName(c, name);
        c.Click += (_, _) => changed(c.IsChecked == true); // so o usuario; mudar pelo codigo nao avisa
        return c;
    }

    /// <summary>left e right ficam nas pontas, na ordem dada; fill ocupa o meio.</summary>
    public static DockPanel Line(UIElement? left, UIElement fill, params UIElement[] right)
    {
        var d = new DockPanel();
        if (left is not null) { DockPanel.SetDock(left, System.Windows.Controls.Dock.Left); d.Children.Add(left); }
        foreach (var r in Enumerable.Reverse(right)) { DockPanel.SetDock(r, System.Windows.Controls.Dock.Right); d.Children.Add(r); }
        d.Children.Add(fill);
        return d;
    }

    /// <summary>Titulo do painel, com a seta de voltar quando ele foi aberto por outro.</summary>
    public static DockPanel Header(string title, bool back, params UIElement[] right)
    {
        Button? arrow = null;
        if (back)
        {
            arrow = Round("\uE76B", Tr("Voltar"), () => (Window.GetWindow(arrow!) as Flyout)?.Back(), 26);
            arrow.Margin = new(-4, 0, 4, 0);
        }
        var name = Text(title);
        name.FontWeight = FontWeights.Bold;
        var line = Line(arrow, name, right);
        line.MinHeight = 26;
        line.Margin = new(6, 0, 2, 4);
        return line;
    }

    public static TextBlock Section(string text)
    {
        var t = Text(text, 12, dim: true, bold: true);
        t.Margin = new(6, 0, 0, 5);
        return t;
    }

    public static Rectangle Divider()
    {
        var r = new Rectangle { Height = 1, Margin = new(6, 10, 6, 10) };
        r.SetResourceReference(Shape.FillProperty, "LineBrush");
        return r;
    }

    public static Image Picture(ImageSource? source, double size)
    {
        var i = new Image { Source = source, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
        return i;
    }

    public static ScrollViewer Scroll(UIElement content, double maxHeight) => new()
    {
        Content = content, MaxHeight = maxHeight, Focusable = false,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    /// <summary>Repete enquanto o painel estiver na tela.</summary>
    public static void Every(FrameworkElement panel, double seconds, Action tick)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) => tick();
        panel.Loaded += (_, _) => { tick(); timer.Start(); }; // ao voltar de outro painel, atualiza na hora
        panel.Unloaded += (_, _) => timer.Stop();
    }

    /// <summary>Abre um painel de detalhes no lugar deste; a seta dele volta para ca.</summary>
    public static void Go(FrameworkElement from, FrameworkElement to) => (Window.GetWindow(from) as Flyout)?.Go(to);

    public static void Drop(Button from, ContextMenu menu)
    {
        menu.PlaceBelow(from);
        menu.IsOpen = true;
    }

    /// <summary>Fecha o painel e abre outra coisa.</summary>
    public static void Leave(FrameworkElement from, Action then)
    {
        (Window.GetWindow(from) as Flyout)?.CloseOnce();
        from.Dispatcher.BeginInvoke(DispatcherPriority.Background, then);
    }

    public static void Open(FrameworkElement from, string target) => Leave(from, () => Ui.Run(target));
}
