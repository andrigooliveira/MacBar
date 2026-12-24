using System.Security.Principal;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace MacBar;

/// <summary>Um programa no iniciar: icone grande e nome embaixo.</summary>
public sealed partial class LaunchTile : Border
{
    public Hit App { get; }

    public LaunchTile(Hit app)
    {
        App = app;
        var s = Settings.Current;
        CornerRadius = new(12);
        Padding = new(4, 9, 4, s.StartNames ? 4 : 9);
        Background = Brushes.Transparent;
        var icon = Kit.Picture(null, s.StartIcon);
        AppIcons.Show(icon, app.Key, app.Name);
        var stack = new StackPanel { Children = { icon } };
        if (s.StartNames)
        {
            var name = Kit.Text(app.Name, s.StartText);
            name.TextWrapping = TextWrapping.Wrap;
            name.TextAlignment = TextAlignment.Center;
            name.VerticalAlignment = VerticalAlignment.Top;
            name.Height = Math.Ceiling(s.StartText * 2.75); // duas linhas
            name.Margin = new(0, 6, 0, 0);
            stack.Children.Add(name);
        }
        Child = stack;
        ToolTip = app.Name;
        ToolTipService.SetInitialShowDelay(this, s.StartNames ? 900 : 250);
        AutomationProperties.SetName(this, app.Name);
        Prepare();
    }

    public void Select(bool on)
    {
        if (on) SetResourceReference(BackgroundProperty, "HoverBrush"); else Background = Brushes.Transparent;
    }
}

/// <summary>
/// Menu iniciar no estilo do MacBar: programas fixados, todos os programas, arquivos recentes, busca, conta e energia.
/// Setas escolhem, Enter abre, digitar busca e Esc volta ou fecha.
/// </summary>
public sealed partial class Launchpad : SearchWindow
{
    const double Side = 18, FooterHeight = 58;

    readonly UniformGrid _pinGrid = new(), _recentGrid = new() { Columns = 2 };
    readonly StackPanel _allList = new();
    readonly List<FrameworkElement> _allItems = [];
    readonly StackPanel _recent = new() { Visibility = Visibility.Collapsed, Margin = new(0, 10, 0, 0) };
    readonly ScrollViewer _home, _all;
    readonly List<Pin> _pins;
    readonly bool _fresh; // primeira vez: ainda nao ha lista gravada
    FrameworkElement? _chosen;
    bool _showAll;

    /// <summary>Sem live, e so uma amostra para os ajustes: nao pega o foco nem o mouse.</summary>
    Launchpad(bool live) : base(Tr("Iniciar"), Tr("Buscar apps, arquivos e ajustes"), 17, 52, double.PositiveInfinity, live)
    {
        var s = Settings.Current;
        var (m, scale) = Native.PrimaryMonitor();
        _pinGrid.Columns = (int)s.StartColumns;
        var inner = Math.Clamp(s.StartColumns * (s.StartIcon + s.StartSpacing), 380, m.Width / scale - 2 * Side - 40);
        Width = inner + 2 * Side + 2 * Halo;

        (_pins, _fresh) = StartPins.Load();
        var pinned = Kit.Line(null, Kit.Section(Tr("Fixados")), Quiet(Kit.Plain(Tr("Todos os aplicativos"), () => ShowAll(true))));
        var every = Kit.Line(null, Kit.Section(Tr("Todos os aplicativos")), Quiet(Kit.Plain(Tr("Voltar aos fixados"), () => ShowAll(false))));
        pinned.Margin = every.Margin = new(0, 0, 0, 6);
        _recent.Children.Add(Kit.Section(Tr("Arquivos recentes")));
        _recent.Children.Add(_recentGrid);
        _home = Page(new StackPanel { Children = { pinned, _pinGrid, _recent } });
        _all = Page(new StackPanel { Children = { every, _allList } });

        var body = new Grid { Children = { _home, _all, Hits.View } };
        var line = Kit.Divider();
        line.Margin = new(0, 0, 0, 10);
        var footer = Footer();
        var root = Kit.Surface(new StackPanel { Children = { Field, line, body, footer } }, new(Halo), role: GlassRole.Start, corner: s.StartCorner, fill: Fill()).Root;
        if (live && s.StartFade != StartFade.None)
        {
            root.Opacity = 0;
            var fade = new DoubleAnimation(1, TimeSpan.FromMilliseconds((int)s.StartFade));
            root.CacheMode = Kit.Still(); // enquanto surge, e uma imagem so
            fade.Completed += (_, _) => root.CacheMode = null;
            root.Loaded += (_, _) => root.BeginAnimation(OpacityProperty, fade);
        }
        root.IsHitTestVisible = live;
        Content = root;

        // Encosta logo acima da dock, ou fica no meio da tela.
        var floor = m.Bottom / scale - (Application.Current.Windows.OfType<Dock>().FirstOrDefault()?.Reserved ?? 0) - 12;
        var ceiling = m.Top / scale + 40;
        var chrome = 52 + 11 + footer.Height + 2; // campo, linha, rodape e contorno
        body.Height = Math.Clamp(floor - ceiling - chrome, 200, s.StartHeight);
        var height = body.Height + chrome;
        Top = (s.StartPlace == StartPlace.Middle ? Math.Max(ceiling, Math.Min((m.Top + m.Bottom) / 2.0 / scale - height / 2, floor - height)) : floor - height) - Halo;
        Left = s.StartPlace switch
        {
            StartPlace.Left => m.Left / scale + 12 - Halo,
            StartPlace.Right => m.Right / scale - 12 + Halo - Width,
            _ => m.Left / scale + (m.Width / scale - Width) / 2
        };

        DrawPins();
        ShowAll(s.StartPage == StartPage.All);
        if (s.StartRecents) DrawRecent();
    }

    /// <summary>O fundo escolhido, com os textos na cor que da leitura sobre ele. null segue o tema.</summary>
    SolidColorBrush? Fill()
    {
        var s = Settings.Current;
        var own = Ui.ColorOf(s.StartColor);
        if (own is { } c)
        {
            var bright = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255 > 0.6;
            if (bright != Theme.IsLight) Theme.Paint(Resources, bright);
        }
        else if (s.StartOpacity == new Settings().StartOpacity) return null;
        var color = own ?? ((SolidColorBrush)Application.Current.Resources["FlyoutBrush"]).Color;
        color.A = (byte)(s.StartOpacity * 255);
        return new(color);
    }

    static ScrollViewer Page(StackPanel content)
    {
        content.Margin = new(Side, 0, Side, 6);
        return Kit.Scroll(content, double.PositiveInfinity);
    }

    /// <summary>Nao tira o texto do campo de busca.</summary>
    static T Quiet<T>(T control) where T : UIElement
    {
        control.Focusable = false;
        return control;
    }

    // ---- Paginas ----

    void ShowAll(bool all)
    {
        _showAll = all;
        if (all && _allItems.Count == 0) DrawAll();
        Searched();
    }

    protected override void Searched()
    {
        var searching = Query != "";
        Hits.View.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
        _home.Visibility = !searching && !_showAll ? Visibility.Visible : Visibility.Collapsed;
        _all.Visibility = !searching && _showAll ? Visibility.Visible : Visibility.Collapsed;
        Choose(null);
    }

    protected override void AppsLoaded()
    {
        base.AppsLoaded();
        if (_fresh && StartPins.Fill(_pins)) { SavePins(); DrawPins(); }
        if (_showAll) DrawAll();
    }

    void DrawPins()
    {
        Choose(null);
        // Quem ja estava continua o mesmo azulejo, para poder deslizar ate o lugar novo.
        var old = _pinGrid.Children.Cast<LaunchTile>().DistinctBy(t => t.App.Key).ToDictionary(t => t.App.Key);
        Rearrange(() =>
        {
            _pinGrid.Children.Clear();
            foreach (var pin in _pins)
            {
                if (!old.Remove(pin.Key, out var tile))
                {
                    tile = Tile(new(HitKind.App, pin.Key, pin.Name ?? DockItem.NameOf(pin.Key), Tr("Aplicativo")));
                    AllowDrag(tile);
                }
                _pinGrid.Children.Add(tile);
            }
        });
    }

    void DrawAll()
    {
        Choose(null);
        _allList.Children.Clear();
        _allItems.Clear();
        var s = Settings.Current;
        // Fora da ordem por letra, tudo cai em um grupo so, sem titulo.
        foreach (var group in Finder.Apps.GroupBy(a => s.StartList == StartList.Letters ? Finder.Letter(a.Name) : ""))
        {
            if (group.Key != "")
            {
                var title = Kit.Section(group.Key);
                title.Margin = new(6, _allItems.Count > 0 ? 12 : 0, 0, 4);
                _allList.Children.Add(title);
            }
            var grid = new UniformGrid { Columns = s.StartList == StartList.Rows ? Width > 700 ? 3 : 2 : (int)s.StartColumns };
            foreach (var app in group)
            {
                FrameworkElement item = s.StartList == StartList.Rows ? Row(app) : Tile(app);
                _allItems.Add(item);
                grid.Children.Add(item);
            }
            _allList.Children.Add(grid);
        }
    }

    HitRow Row(Hit app)
    {
        var row = new HitRow(app with { Detail = "" }, "");
        Pickable(row, () => Launch(app));
        row.MouseRightButtonUp += (_, _) => ShowMenu(app);
        return row;
    }

    async void DrawRecent()
    {
        var files = await Finder.RecentFiles((int)Settings.Current.StartRecentCount);
        if (Leaving || files.Count == 0) return;
        foreach (var file in files)
        {
            var row = new HitRow(file, "");
            Pickable(row, () => Launch(file));
            _recentGrid.Children.Add(row);
        }
        _recent.Visibility = Visibility.Visible;
    }

    LaunchTile Tile(Hit app)
    {
        var tile = new LaunchTile(app);
        Pickable(tile, () => Launch(app));
        tile.MouseRightButtonUp += (_, _) => ShowMenu(app);
        return tile;
    }

    void Launch(Hit hit)
    {
        CloseOnce();
        if (hit.Kind == HitKind.App) new DockItem(hit.Key, hit.Name).Launch();
        else Ui.Run(hit.Key);
    }

    // ---- Escolha pelo mouse e pelas setas ----

    void Pickable(FrameworkElement item, Action open)
    {
        item.Tag = open;
        item.MouseMove += (_, _) => { if (_chosen != item && !_dragging) Choose(item); };
        item.MouseLeave += (_, _) => { if (_chosen == item) Choose(null); };
        item.MouseLeftButtonUp += (_, _) => { if (!_dragging) open(); };
    }

    void Choose(FrameworkElement? item)
    {
        Mark(_chosen, false);
        Mark(_chosen = item, true);

        static void Mark(FrameworkElement? item, bool on)
        {
            if (item is LaunchTile tile) tile.Select(on);
            else (item as HitRow)?.Select(on);
        }
    }

    protected override bool Press(Key key)
    {
        if (Query != "") return base.Press(key);
        switch (key)
        {
            case Key.Escape when _showAll && Box.Text == "": ShowAll(false); return true;
            case Key.Enter: (_chosen?.Tag as Action)?.Invoke(); return true;
            case Key.Left or Key.Right or Key.Up or Key.Down: Step(key); return true;
            case Key.Tab: ShowAll(!_showAll); return true;
            default: return key == Key.Escape && base.Press(key);
        }
    }

    /// <summary>Vai para o item mais perto na direcao da seta.</summary>
    void Step(Key key)
    {
        var page = _showAll ? _all : _home;
        var items = (_showAll ? _allItems : _pinGrid.Children.Cast<FrameworkElement>().Concat(_recentGrid.Children.Cast<FrameworkElement>())).ToList();
        if (items.Count == 0) return;
        Rect Area(FrameworkElement e) => e.TransformToAncestor((Visual)page.Content).TransformBounds(new(e.RenderSize));
        var next = items[0];
        if (_chosen is { } from && items.IndexOf(from) is var at and >= 0)
        {
            // Para os lados segue a ordem, passando de uma linha para a outra; para cima e para baixo, a posicao.
            if (key == Key.Left) next = items[Math.Max(at - 1, 0)];
            else if (key == Key.Right) next = items[Math.Min(at + 1, items.Count - 1)];
            else
            {
                var a = Area(from);
                var way = key == Key.Down ? 1 : -1;
                next = items.Select(i => (Item: i, Area: Area(i))).Where(i => (i.Area.Top - a.Top) * way > 1)
                    .OrderBy(i => Math.Round((i.Area.Top - a.Top) * way)).ThenBy(i => Math.Abs(i.Area.Left + i.Area.Width / 2 - a.Left - a.Width / 2))
                    .Select(i => i.Item).FirstOrDefault(from);
            }
        }
        Choose(next);
        if (items.IndexOf(next) < _pinGrid.Columns) page.ScrollToTop(); else next.BringIntoView();
    }

    // ---- Rodape ----

    FrameworkElement Footer()
    {
        var s = Settings.Current;
        var photo = new Ellipse { Width = 30, Height = 30, Fill = Photo() ?? (Brush)Application.Current.Resources["CircleBrush"] };
        var name = Kit.Text(Account.DisplayName, 13);
        name.Margin = new(10, 0, 4, 0);
        var account = Quiet(Kit.Row(Kit.Line(photo, name), Tr("Sua conta"), () => Leave(() => Ui.Run("ms-settings:yourinfo"))));
        account.HorizontalAlignment = HorizontalAlignment.Left;
        var buttons = new List<UIElement>();
        Button Side(bool wanted, string glyph, string label, Action click)
        {
            var b = Quiet(Kit.Round(glyph, label, click, 34));
            b.Margin = new(4, 0, 0, 0);
            if (wanted) buttons.Add(b);
            return b;
        }
        Side(s.StartHome, "\uE8B7", Tr("Pasta pessoal"), () => Leave(() => Ui.Run(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))));
        Side(s.StartDocuments, "\uE8A5", Tr("Documentos"), () => Leave(() => Ui.Run(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))));
        Side(s.StartDownloads, "\uE896", Tr("Downloads"), () => Leave(() => Ui.Run(Lean.Tool("explorer.exe"), "shell:Downloads")));
        Side(s.StartGear, "\uE713", Tr("Configurações do Windows"), () => Leave(() => Ui.Run("ms-settings:")));
        Button? power = null;
        power = Side(s.StartPower, "\uE7E8", Tr("Energia"), () => PowerMenu(power!));
        if (!s.StartAccount && buttons.Count == 0) return new Border { Height = 10 };
        if (!s.StartAccount) account.Visibility = Visibility.Hidden;
        var line = Kit.Line(null, account, [.. buttons]);
        line.Height = FooterHeight;
        line.Margin = new(12, 0, 14, 0);
        return line;
    }

    void PowerMenu(Button from)
    {
        var m = new ContextMenu();
        m.Add("lock", Tr("Bloquear Tela"), () => Leave(() => SystemStatus.LockWorkStation()), "Win+L");
        m.Add("moon", Tr("Repouso"), () => Leave(SystemStatus.Sleep));
        m.AddSeparator();
        m.Add("restart", Tr("Reiniciar…"), () => Leave(() => TopBar.Confirm(Tr("Reiniciar o computador agora?"), "/r /t 0")));
        m.Add("power", Tr("Desligar…"), () => Leave(() => TopBar.Confirm(Tr("Desligar o computador agora?"), "/s /t 0")));
        m.AddSeparator();
        m.Add("signout", Tr("Finalizar Sessão…"), () => Leave(() => TopBar.Confirm(Tr("Finalizar a sessão agora?"), "/l")));
        m.PlacementTarget = from;
        m.Placement = PlacementMode.Top;
        m.HorizontalOffset = -Ui.MenuHalo.Left;
        m.VerticalOffset = Ui.MenuHalo.Bottom - 6;
        m.IsOpen = true;
    }

    /// <summary>A foto da conta que o proprio Windows guarda.</summary>
    static ImageBrush? Photo()
    {
        var sid = WindowsIdentity.GetCurrent().User?.Value;
        var file = Registry.GetValue($@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\{sid}", "Image96", null) as string;
        if (!System.IO.File.Exists(file)) return null;
        try { return new(new BitmapImage(new Uri(file))) { Stretch = Stretch.UniformToFill }; }
        catch (Exception e) when (e is NotSupportedException or System.IO.IOException or UnauthorizedAccessException or System.IO.FileFormatException) { return null; }
    }

    // ---- Abrir e fechar ----

    static Launchpad? _open, _sample;
    static long _closedAt;

    public static bool IsOpen => _open is not null;

    /// <summary>Assume ou devolve a tecla Windows, conforme os ajustes.</summary>
    public static void Watch()
    {
        var dispatcher = Application.Current.Dispatcher;
        void Apply()
        {
            if (Settings.Current.OwnStart) StartKey.Start(() => dispatcher.BeginInvoke(Toggle));
            else { StartKey.Stop(); _open?.CloseOnce(); }
        }
        Settings.Changed += Apply;
        Apply();
    }

    /// <summary>Pelo botao: apertar o mouse ja fechou a janela, e soltar nao deve abrir outra.</summary>
    public static void Click()
    {
        if (!Settings.Current.OwnStart) Ui.StartMenu();
        else if (Environment.TickCount64 - _closedAt > 400) Toggle();
    }

    /// <summary>Amostra ao lado da janela de ajustes, refeita a cada mudanca. beside null a fecha.</summary>
    public static void Sample(Window? beside)
    {
        var old = _sample;
        _sample = null;
        if (beside is not null)
        {
            _sample = new(live: false);
            var left = beside.Left - _sample.Width + Halo - 12;
            var (m, scale) = Native.PrimaryMonitor();
            _sample.Left = left + Halo >= m.Left / scale ? left : beside.Left + beside.ActualWidth - Halo + 12;
            _sample.Top = Math.Max(m.Top / scale + 30, beside.Top) - Halo;
            _sample.Show();
        }
        // A antiga so sai com a nova ja desenhada, para nao piscar.
        if (old is not null) old.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, old.CloseOnce);
    }

    public static void Toggle()
    {
        if (_open is { } open) { open.CloseOnce(); return; }
        _open = new(live: true);
        _open.Closed += (_, _) => { _open = null; _closedAt = Environment.TickCount64; };
        _open.Show();
    }
}
