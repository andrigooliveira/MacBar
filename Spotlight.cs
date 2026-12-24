using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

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

    static string? Glyph(HitKind kind) => kind switch { HitKind.Answer => "\uE8EF", HitKind.Setting => "\uE713", HitKind.Web => "\uE774", _ => null };

    static async void LoadIcon(Image image, Hit hit)
    {
        // Programa: usa o pack da dock. Arquivo: o icone vem do disco, sem travar a digitacao.
        if (hit.Kind == HitKind.App) image.Source = new DockItem(hit.Key, hit.Name).Icon;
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
public sealed class Spotlight : Window
{
    const double PanelWidth = 640, Halo = 30;

    readonly TextBox _box = new() { FontSize = 22, BorderThickness = new(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center, Padding = new(0) };
    readonly TextBlock _hint = Kit.Text("Busca", 22, dim: true);
    readonly StackPanel _list = new() { Margin = new(8, 0, 8, 8) };
    readonly ScrollViewer _scroll;
    readonly FrameworkElement _line;
    readonly DispatcherTimer _wait = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly List<HitRow> _rows = [];
    List<Hit> _files = [];
    int _selected, _search;
    bool _closing;

    public Spotlight()
    {
        Title = "Busca";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Width = PanelWidth + 2 * Halo;
        SizeToContent = SizeToContent.Height;
        FontFamily = new("Segoe UI Variable Text");
        FontSize = 13;
        SetResourceReference(ForegroundProperty, "Fg");

        _box.SetResourceReference(Control.ForegroundProperty, "Fg");
        _box.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Fg");
        AutomationProperties.SetName(_box, "Busca");
        _hint.IsHitTestVisible = false;
        _hint.Margin = new(3, 0, 0, 0);
        var glass = Kit.Glyph("\uE721", 21);
        glass.Margin = new(0, 0, 12, 0);
        glass.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        var field = Kit.Line(glass, new Grid { Children = { _hint, _box } });
        field.Height = 56;
        field.Margin = new(18, 0, 18, 0);
        _line = Kit.Divider();
        _line.Margin = new(0, 0, 0, 8);
        _scroll = Kit.Scroll(_list, 470);

        Content = Kit.Surface(new StackPanel { Children = { field, _line, _scroll } }, new(Halo), role: GlassRole.Search).Root;

        var (m, scale) = Native.PrimaryMonitor();
        Left = m.Left / scale + (m.Width / scale - Width) / 2;
        Top = m.Top / scale + m.Height / scale * 0.2 - Halo;

        _box.TextChanged += (_, _) => Search();
        _wait.Tick += (_, _) => { _wait.Stop(); SearchFiles(); };
        PreviewKeyDown += OnKey;
        Deactivated += (_, _) => CloseOnce();
        Loaded += async (_, _) =>
        {
            Activate();
            _box.Focus();
            Search();
            await Finder.LoadApps(); // a lista da vez anterior ja serve enquanto isto roda
            if (!_closing && _box.Text != "") Draw();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Native.MakeToolWindow(new WindowInteropHelper(this).Handle);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true; // o Windows avisa "perdeu o foco" no meio do fechamento
        _wait.Stop();
        base.OnClosing(e);
    }

    public void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }

    string Query => _box.Text.Trim();

    void Search()
    {
        _search++;
        _hint.Visibility = _box.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        _selected = 0;
        if (Query == "") _files = [];
        Draw(); // os arquivos da busca anterior ficam ate chegarem os novos, para a lista nao pular
        _wait.Stop();
        if (Query != "") _wait.Start();
    }

    async void SearchFiles()
    {
        var (search, text) = (_search, Query);
        var files = await Task.Run(() => Finder.Files(text));
        if (_closing || search != _search) return; // ja digitou outra coisa
        _files = files;
        Draw();
    }

    void Draw()
    {
        var chosen = _selected > 0 && _selected < _rows.Count ? _rows[_selected].Hit : null;
        _list.Children.Clear();
        _rows.Clear();
        if (Query == "")
        {
            if (Finder.Recents.Count > 0)
            {
                var title = Kit.Line(null, Kit.Section("Recentes"), Kit.Plain("Limpar", () => { Finder.ForgetRecents(); Draw(); _box.Focus(); }));
                title.Margin = new(4, 0, 4, 4);
                _list.Children.Add(title);
                foreach (var r in Finder.Recents) AddRow(r.Hit, NotificationsPanel.Ago(r.When));
            }
        }
        else
        {
            var quick = Finder.Quick(Query);
            Group("Resultado", quick.Where(h => h.Kind == HitKind.Answer));
            Group("Aplicativos", quick.Where(h => h.Kind == HitKind.App));
            Group("Ajustes", quick.Where(h => h.Kind == HitKind.Setting));
            Group("Arquivos", _files);
            Group("Web", [Finder.Web(Query)]);
        }
        var any = _rows.Count > 0;
        _line.Visibility = _scroll.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        var again = chosen is null ? -1 : _rows.FindIndex(r => r.Hit == chosen);
        Select(Math.Max(again, 0), scroll: false);
    }

    void Group(string title, IEnumerable<Hit> hits)
    {
        var first = true;
        foreach (var hit in hits)
        {
            if (first)
            {
                var section = Kit.Section(title);
                section.Margin = new(10, _rows.Count > 0 ? 8 : 0, 0, 3);
                _list.Children.Add(section);
                first = false;
            }
            AddRow(hit, "");
        }
    }

    void AddRow(Hit hit, string right)
    {
        var row = new HitRow(hit, right);
        var index = _rows.Count;
        row.MouseMove += (_, _) => { if (_selected != index) Select(index, scroll: false); }; // so ao mexer: a lista pode surgir embaixo do mouse
        row.MouseLeftButtonUp += (_, _) => Open(hit, false);
        _rows.Add(row);
        _list.Children.Add(row);
    }

    void Select(int index, bool scroll)
    {
        if (_rows.Count == 0) { _selected = 0; return; }
        if (_selected < _rows.Count) _rows[_selected].Select(false);
        _selected = Math.Clamp(index, 0, _rows.Count - 1);
        _rows[_selected].Select(true);
        if (!scroll) return;
        if (_selected == 0) _scroll.ScrollToTop(); else _rows[_selected].BringIntoView();
    }

    void OnKey(object s, KeyEventArgs e)
    {
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Down: Select(_selected + 1, scroll: true); break;
            case Key.Up: Select(_selected - 1, scroll: true); break;
            case Key.Escape: if (_box.Text == "") CloseOnce(); else _box.Clear(); break;
            case Key.Enter: if (_selected < _rows.Count) Open(_rows[_selected].Hit, Keyboard.Modifiers == ModifierKeys.Control); break;
            default: e.Handled = false; break;
        }
    }

    void Open(Hit hit, bool folder)
    {
        CloseOnce();
        if (folder && hit.Kind == HitKind.File) Ui.Run("explorer.exe", $"/select,\"{hit.Key}\"");
        else Finder.Open(hit);
    }
}
