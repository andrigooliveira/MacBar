using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Os resultados de uma busca, em grupos, com um escolhido.</summary>
public sealed class HitList
{
    readonly StackPanel _list = new() { Margin = new(8, 0, 8, 8) };
    readonly DispatcherTimer _wait = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly List<HitRow> _rows = [];
    List<Hit> _files = [];
    int _selected, _search;
    string _query = "";

    public ScrollViewer View { get; }
    public event Action<Hit, bool>? Chosen; // o bool pede a pasta do arquivo
    public event Action<Hit>? MenuAsked;

    public HitList(double maxHeight)
    {
        View = Kit.Scroll(_list, maxHeight);
        _wait.Tick += (_, _) => { _wait.Stop(); SearchFiles(); };
    }

    public void Search(string query)
    {
        _search++;
        _query = query;
        _selected = 0;
        if (query == "") _files = [];
        Draw(); // os arquivos da busca anterior ficam ate chegarem os novos, para a lista nao pular
        _wait.Stop();
        if (query != "") _wait.Start();
    }

    /// <summary>Esquece o que ainda estiver procurando.</summary>
    public void Stop()
    {
        _search++;
        _wait.Stop();
    }

    async void SearchFiles()
    {
        var (search, text) = (_search, _query);
        var files = await Task.Run(() => Finder.Files(text));
        if (search != _search) return; // ja digitou outra coisa
        _files = files;
        Draw();
    }

    public void Draw()
    {
        var chosen = _selected > 0 && _selected < _rows.Count ? _rows[_selected].Hit : null;
        _list.Children.Clear();
        _rows.Clear();
        if (_query == "")
        {
            if (Finder.Recents.Count > 0)
            {
                var clear = Kit.Plain(Tr("Limpar"), () => { Finder.ForgetRecents(); Draw(); });
                clear.Focusable = false; // o texto continua no campo
                var title = Kit.Line(null, Kit.Section(Tr("Recentes")), clear);
                title.Margin = new(4, 0, 4, 4);
                _list.Children.Add(title);
                foreach (var r in Finder.Recents) AddRow(r.Hit, NotificationsPanel.Ago(r.When));
            }
        }
        else
        {
            var quick = Finder.Quick(_query);
            Group(Tr("Resultado"), quick.Where(h => h.Kind == HitKind.Answer));
            Group(Tr("Timer"), quick.Where(h => h.Kind == HitKind.Timer));
            Group(Tr("Aplicativos"), quick.Where(h => h.Kind == HitKind.App));
            Group(Tr("Ajustes"), quick.Where(h => h.Kind == HitKind.Setting));
            Group(Tr("Arquivos"), _files);
            Group(Tr("Web"), [Finder.Web(_query)]);
        }
        View.Visibility = _rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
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
        row.MouseLeftButtonUp += (_, _) => Chosen?.Invoke(hit, false);
        row.MouseRightButtonUp += (_, _) => { Select(index, scroll: false); MenuAsked?.Invoke(hit); };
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
        if (_selected == 0) View.ScrollToTop(); else _rows[_selected].BringIntoView();
    }

    /// <summary>Setas escolhem e Enter abre. false se a tecla nao for daqui.</summary>
    public bool Press(Key key)
    {
        switch (key)
        {
            case Key.Down: Select(_selected + 1, scroll: true); return true;
            case Key.Up: Select(_selected - 1, scroll: true); return true;
            case Key.Enter:
                if (_selected < _rows.Count) Chosen?.Invoke(_rows[_selected].Hit, Keyboard.Modifiers == ModifierKeys.Control);
                return true;
            case Key.Apps:
                if (_selected < _rows.Count) MenuAsked?.Invoke(_rows[_selected].Hit);
                return true;
            default: return false;
        }
    }
}

/// <summary>Janela com um campo de busca no topo, que some ao perder o foco: a busca e o iniciar.</summary>
public abstract partial class SearchWindow : Window
{
    protected const double Halo = 30;

    protected readonly TextBox Box = new() { BorderThickness = new(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center, Padding = new(0) };
    readonly TextBlock _hint;

    protected bool Leaving { get; private set; }
    protected DockPanel Field { get; }
    protected HitList Hits { get; }
    protected string Query => Box.Text.Trim();

    protected SearchWindow(string title, string hint, double fontSize, double fieldHeight, double hitsHeight, bool live = true)
    {
        Title = title;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Closed += (_, _) => Lean.Rest();
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.Height;
        FontFamily = new("Segoe UI Variable Text");
        FontSize = 13;
        SetResourceReference(ForegroundProperty, "Fg");

        Box.FontSize = fontSize;
        Box.SetResourceReference(ForegroundProperty, "Fg");
        Box.SetResourceReference(TextBoxBase.CaretBrushProperty, "Fg");
        AutomationProperties.SetName(Box, title);
        _hint = Kit.Text(hint, fontSize, dim: true);
        _hint.IsHitTestVisible = false;
        _hint.Margin = new(3, 0, 0, 0);
        var glass = Kit.Glyph("\uE721", fontSize - 1);
        glass.Margin = new(0, 0, 12, 0);
        glass.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        Field = Kit.Line(glass, new Grid { Children = { _hint, Box } });
        Field.Height = fieldHeight;
        Field.Margin = new(18, 0, 18, 0);

        Hits = new(hitsHeight);
        Hits.Chosen += (hit, folder) =>
        {
            CloseOnce();
            if (folder && hit.Kind == HitKind.File) ShowInFolder(hit.Key);
            else Finder.Open(hit);
        };
        Hits.MenuAsked += ShowMenu;
        Box.TextChanged += (_, _) => Search();
        PreviewKeyDown += (_, e) => e.Handled = Press(e.Key);
        ShowActivated = live;
        if (live) Deactivated += (_, _) => CloseOnce();
        Loaded += async (_, _) =>
        {
            if (live) { Activate(); Box.Focus(); }
            Search();
            await Finder.LoadApps(); // a lista da vez anterior ja serve enquanto isto roda
            if (!Leaving) AppsLoaded();
        };
    }

    void Search()
    {
        _hint.Visibility = Box.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        Hits.Search(Query);
        Searched();
    }

    /// <summary>O texto mudou e a lista ja foi refeita.</summary>
    protected virtual void Searched() { }

    protected virtual void AppsLoaded() { if (Query != "") Hits.Draw(); }

    /// <summary>true se a tecla ja foi usada.</summary>
    protected virtual bool Press(Key key)
    {
        if (key != Key.Escape) return Hits.Press(key);
        if (Box.Text == "") CloseOnce(); else Box.Clear();
        return true;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Native.MakeToolWindow(new WindowInteropHelper(this).Handle);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        Leaving = true; // o Windows avisa "perdeu o foco" no meio do fechamento
        Hits.Stop();
        base.OnClosing(e);
    }

    public void CloseOnce()
    {
        if (Leaving) return;
        Leaving = true;
        Close();
    }
}
