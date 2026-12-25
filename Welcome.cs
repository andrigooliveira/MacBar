using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace MacBar;

/// <summary>A primeira abertura: aparencia, dock e barra em tres escolhas, que valem na hora. Fechar antes do fim nao desfaz nada.</summary>
public sealed class Welcome : Window
{
    const double BodyHeight = 356;
    static Welcome? _open;
    static bool _first;

    readonly Border _page = new() { Height = BodyHeight };
    readonly StackPanel _dots = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    readonly Button _back, _next;
    readonly Func<FrameworkElement>[] _pages;
    int _at;

    /// <summary>Antes de qualquer coisa gravar na pasta: sem dock e sem ajustes, e a primeira vez.</summary>
    public static void Look() => _first = !File.Exists(Path.Combine(PinStore.Folder, "settings.json")) && !File.Exists(Path.Combine(PinStore.Folder, "dock.json"));

    public static void OpenIfFirst() { if (_first) Open(); }

    public static void Open()
    {
        if (_open is null) { _open = new(); _open.Show(); }
        _open.Activate();
    }

    Welcome()
    {
        _pages = [Hello, Look1, DockPage, BarPage, Ready];
        Title = "MacBar";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = new("Segoe UI Variable Text");
        FontSize = 13;
        SetResourceReference(ForegroundProperty, "Fg");
        _back = Kit.Plain(Tr("Voltar"), () => Go(_at - 1));
        _next = Kit.Plain(Tr("Continuar"), () => { if (_at == _pages.Length - 1) Close(); else Go(_at + 1); });
        _next.SetResourceReference(BackgroundProperty, "Accent");
        _next.Foreground = Brushes.White;
        _next.FontWeight = FontWeights.SemiBold;
        foreach (var b in new[] { _back, _next }) (b.MinWidth, b.Margin, b.FontSize) = (104, new(0), 13);
        _back.HorizontalAlignment = HorizontalAlignment.Left;
        _next.HorizontalAlignment = HorizontalAlignment.Right;
        var foot = new Grid { Margin = new(0, 16, 0, 0), Children = { _back, _dots, _next } };
        var body = new StackPanel { Width = 580, Background = Brushes.Transparent, Children = { _page, foot } };
        Content = Kit.Surface(body, new(30), 26).Root;
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove(); };
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) Close(); else if (e.Key == System.Windows.Input.Key.Enter) _next.RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
        Closed += (_, _) => { _open = null; Lean.Rest(); };
        Go(0);
    }

    void Go(int page)
    {
        _at = Math.Clamp(page, 0, _pages.Length - 1);
        _page.Child = _pages[_at]();
        _back.Visibility = _at == 0 ? Visibility.Hidden : Visibility.Visible;
        _next.Content = _at == 0 ? Tr("Começar") : _at == _pages.Length - 1 ? Tr("Pronto") : Tr("Continuar");
        _dots.Children.Clear();
        for (var i = 0; i < _pages.Length; i++)
        {
            var dot = new Ellipse { Width = 7, Height = 7, Margin = new(4, 0, 4, 0), Opacity = i == _at ? 1 : 0.25 };
            dot.SetResourceReference(Shape.FillProperty, "Fg");
            _dots.Children.Add(dot);
        }
        _page.Child.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
    }

    // ---- Paginas ----

    static StackPanel Page(string title, string text)
    {
        var name = Kit.Text(title, 24, bold: true);
        var about = Kit.Text(text, 13.5, dim: true);
        (about.TextWrapping, about.TextAlignment, about.Margin) = (TextWrapping.Wrap, TextAlignment.Center, new(30, 8, 30, 22));
        name.HorizontalAlignment = HorizontalAlignment.Center;
        return new() { Children = { name, about } };
    }

    FrameworkElement Hello()
    {
        var page = Page(Tr("Bem-vindo ao MacBar"), Tr("Uma dock e uma barra no estilo do Mac para o seu Windows. São três escolhas rápidas, e tudo pode mudar depois nos ajustes."));
        var logo = Kit.Picture(ShellApi.Icon(Environment.ProcessPath!, 192), 96);
        logo.Margin = new(0, 24, 0, 18);
        page.Children.Insert(0, logo);
        var language = Kit.Plain(Tr("Idioma") + ": " + Lang.All.First(l => l.Code == Lang.Code).Name, () => { });
        language.Click += (_, _) =>
        {
            var menu = new ContextMenu();
            foreach (var (code, name, _) in Lang.All)
                menu.Add("globe", name, () => ChangeLanguage(code), code == Lang.Code ? "✓" : "").Icon = new Image { Source = Flags.Get(code), Width = 20 };
            Kit.Drop(language, menu);
        };
        var import = Kit.Plain(Tr("Importar ajustes…"), () => Backup.AskImport(this));
        page.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { language, import } });
        return page;
    }

    void ChangeLanguage(string code)
    {
        if (code == Lang.Code) return;
        try { Lang.Use(code); Lang.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(this, e.Message, "MacBar"); return; }
        Updater.Restart("--welcome");
    }

    FrameworkElement Look1()
    {
        var s = Settings.Current;
        var page = Page(Tr("Aparência"), Tr("A automática acompanha o tema do Windows."));
        page.Children.Add(Choices(() => s.Theme, v => s.Theme = v,
            (ThemeChoice.Auto, Tr("Automática"), Split(Screen(true), Screen(false))), (ThemeChoice.Light, Tr("Clara"), Screen(true)), (ThemeChoice.Dark, Tr("Escura"), Screen(false))));
        return page;
    }

    /// <summary>Quem reabre a tela pode ter mudado a dock por conta propria: nenhum fica marcado.</summary>
    string _preset = _first ? "Mac" : "";

    FrameworkElement DockPage()
    {
        var page = Page("Dock", Tr("Clique com o botão direito nela para fixar programas e pastas. O resto está nos ajustes."));
        page.Children.Add(Choices(() => _preset, v => { _preset = v; Settings.Current.UsePreset(v); },
            ("Mac", "Mac", Shelf(12, 5, 12, 0.9)), ("Compacta", Tr("Compacta"), Shelf(9, 3, 9, 0.9)), ("Minimalista", Tr("Minimalista"), Shelf(12, 8, 12, 0)), ("Windows", "Windows 11", Shelf(10, 5, 5, 0.9))));
        var s = Settings.Current;
        page.Children.Add(Row(Tr("Mostrar também a lixeira"), s.ShowTrash, on => s.ShowTrash = on));
        page.Children.Add(Row(Tr("Mostrar a dock mesmo com uma janela encostada"), s.DockHiding == DockHiding.Never, on => s.DockHiding = on ? DockHiding.Never : DockHiding.Smart));
        return page;
    }

    FrameworkElement BarPage()
    {
        var s = Settings.Current;
        var page = Page(Tr("Barra"), Tr("A música fica na ilha do meio. Relógio, som e rede abrem painéis à direita."));
        page.Children.Add(Choices(() => s.HideBar, v => s.HideBar = v, (false, Tr("Sempre à vista"), TopStrip(true)), (true, Tr("Só com o mouse no topo"), TopStrip(false))));
        page.Children.Add(Row(Tr("Usar no lugar do menu Iniciar do Windows"), s.OwnStart, on => s.OwnStart = on, Tr("Menu iniciar do MacBar")));
        page.Children.Add(Row(Tr("Ícones da bandeja"), s.ShowTray, on => s.ShowTray = on));
        return page;
    }

    static FrameworkElement Ready()
    {
        var s = Settings.Current;
        var page = Page(Tr("Tudo pronto"), Tr("Estes atalhos ajudam no começo. Dá para trocar os dois primeiros nos ajustes."));
        void Tip(string icon, string text, string keys)
        {
            var picture = new Image { Source = Icons.Get(icon), Width = 22, Height = 22, Margin = new(4, 0, 12, 0) };
            var card = Kit.Card(Kit.Line(picture, Kit.Text(text), Kit.Text(keys, 12.5, dim: true, bold: true)));
            card.Padding = new(12, 11, 14, 11);
            card.Margin = new(0, 0, 0, 8);
            page.Children.Add(card);
        }
        Tip("search", Tr("Buscar apps, arquivos e ajustes"), Hotkey.Parse(s.SearchHotkey).ToString());
        Tip("mission", Tr("Todas as janelas lado a lado"), Hotkey.Parse(s.MissionHotkey).ToString());
        Tip("window", Tr("Trazer de volta a barra do Windows"), "Ctrl+Alt+B");
        return page;
    }

    // ---- Pecas ----

    static FrameworkElement Row(string text, bool on, Action<bool> changed, string? title = null)
    {
        FrameworkElement label = title is null ? Kit.Text(text) : new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Kit.Text(title), Kit.Text(text, 11.5, dim: true) } };
        var card = Kit.Card(Kit.Line(null, label, Kit.Switch(title ?? text, on, changed)));
        card.Padding = new(14, 7, 10, 7);
        card.Margin = new(0, 8, 0, 0);
        return card;
    }

    static FrameworkElement Choices<T>(Func<T> get, Action<T> set, params (T Value, string Name, FrameworkElement Drawing)[] options)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new(-5, 0, -5, 6) };
        var rings = new List<(T Value, Border Ring)>();
        void Paint()
        {
            foreach (var (value, ring) in rings)
                if (EqualityComparer<T>.Default.Equals(value, get())) ring.SetResourceReference(Border.BorderBrushProperty, "Accent"); else ring.BorderBrush = Brushes.Transparent;
        }
        foreach (var (value, name, drawing) in options)
        {
            var label = Kit.Text(name, 12.5, bold: true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new(0, 9, 0, 3);
            var button = Kit.CardButton(new StackPanel { Children = { drawing, label } }, name, () => { set(value); Paint(); });
            var ring = new Border { CornerRadius = new(15), BorderThickness = new(2), Padding = new(1), Margin = new(3), Child = button };
            rings.Add((value, ring));
            grid.Children.Add(ring);
        }
        Paint();
        return grid;
    }

    static SolidColorBrush Paint(string color) => (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
    static readonly string[] Tiles = ["#0A84FF", "#30D158", "#FF9F0A", "#BF5AF2", "#FF453A"];

    /// <summary>Uma telinha com a cor de fundo do tema dela.</summary>
    static Grid Wall(string top, string bottom) => new()
    {
        Height = 92, ClipToBounds = true,
        Background = new LinearGradientBrush(Paint(top).Color, Paint(bottom).Color, 60)
    };

    static Rectangle Block(double width, double height, string color, double corner, HorizontalAlignment x, VerticalAlignment y, Thickness margin) =>
        new() { Width = width, Height = height, Fill = Paint(color), RadiusX = corner, RadiusY = corner, HorizontalAlignment = x, VerticalAlignment = y, Margin = margin };

    static FrameworkElement Screen(bool light)
    {
        var g = light ? Wall("#A9D3FF", "#E7C9F5") : Wall("#16294D", "#3A1D4F");
        g.Children.Add(new Rectangle { Height = 7, Fill = Paint(light ? "#F4F4F6" : "#1C1C1F"), VerticalAlignment = VerticalAlignment.Top });
        g.Children.Add(Block(78, 44, light ? "#FFFFFF" : "#2A2A2E", 5, HorizontalAlignment.Center, VerticalAlignment.Center, new(0, -4, 0, 0)));
        g.Children.Add(Block(40, 4, light ? "#C9C9CF" : "#5A5A61", 2, HorizontalAlignment.Center, VerticalAlignment.Center, new(0, -22, 0, 0)));
        g.Children.Add(Block(74, 13, light ? "#F4F4F6" : "#1C1C1F", 5, HorizontalAlignment.Center, VerticalAlignment.Bottom, new(0, 0, 0, 5)));
        return Rounded(g);
    }

    /// <summary>Metade de cada.</summary>
    static FrameworkElement Split(FrameworkElement left, FrameworkElement right)
    {
        var half = new Border { Child = right }; // o desenho ja usa o proprio Clip nos cantos
        var g = new Grid { Children = { left, half } };
        g.SizeChanged += (_, _) => half.Clip = new RectangleGeometry(new(g.ActualWidth / 2, 0, g.ActualWidth / 2, g.ActualHeight));
        return g;
    }

    static FrameworkElement Shelf(double icon, double gap, double corner, double opacity)
    {
        var g = Wall("#2B4C86", "#6B3E86");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(5, 4, 5, 4) };
        foreach (var color in Tiles) row.Children.Add(Block(icon, icon, color, 3, HorizontalAlignment.Left, VerticalAlignment.Center, new(gap / 2, 0, gap / 2, 0)));
        g.Children.Add(new Border { Child = row, CornerRadius = new(corner / 1.7), Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x22)) { Opacity = opacity }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 8) });
        return Rounded(g);
    }

    static FrameworkElement TopStrip(bool shown)
    {
        var g = Wall("#2B4C86", "#6B3E86");
        if (shown)
        {
            g.Children.Add(new Rectangle { Height = 13, Fill = Paint("#1C1C1F"), VerticalAlignment = VerticalAlignment.Top });
            g.Children.Add(Block(62, 9, "#000000", 4.5, HorizontalAlignment.Center, VerticalAlignment.Top, new(0, 2, 0, 0)));
            g.Children.Add(Block(26, 4, "#D8D8DD", 2, HorizontalAlignment.Left, VerticalAlignment.Top, new(8, 4.5, 0, 0)));
            g.Children.Add(Block(38, 4, "#D8D8DD", 2, HorizontalAlignment.Right, VerticalAlignment.Top, new(0, 4.5, 8, 0)));
        }
        g.Children.Add(Block(120, 50, "#F2F2F5", 5, HorizontalAlignment.Center, VerticalAlignment.Center, new(0, shown ? 14 : 0, 0, 0)));
        return Rounded(g);
    }

    static FrameworkElement Rounded(Grid g)
    {
        g.SizeChanged += (_, _) => g.Clip = new RectangleGeometry(new(g.RenderSize), 8, 8);
        return g;
    }
}
