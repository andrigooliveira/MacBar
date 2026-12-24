using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MacBar;

/// <summary>Os programas de um lado e a biblioteca de icones do outro. Clicar em um icone ja vale para o programa escolhido.</summary>
public partial class IconsWindow : Window
{
    static readonly string Everything = Tr("Todos os ícones"), Others = Tr("Outros");
    const double TileWidth = 92;
    static IconsWindow? _open;

    readonly Dictionary<string, IconCell> _cells = [];
    List<AppRow> _apps = [];
    string _category = Everything;
    string? _wanted; // programa pedido antes de a lista chegar
    int _columns, _draw;

    AppRow? Current => AppList.SelectedItem as AppRow;

    IconsWindow()
    {
        InitializeComponent();
        Lang.Apply(this);
        CategoryButton.Content = _category + "  ⌄";
        SourceInitialized += (_, _) => Ui.PaintTitleBar(this);
        Theme.Changed += Repaint;
        IconPack.Changed += OnPack;
        IconChoices.Changed += OnChoice;
        Settings.Current.PropertyChanged += OnSetting;
        Closed += (_, _) =>
        {
            Lean.Rest();
            Theme.Changed -= Repaint;
            IconPack.Changed -= OnPack;
            IconChoices.Changed -= OnChoice;
            Settings.Current.PropertyChanged -= OnSetting;
            _open = null;
        };
        ShowApp();
        Loaded += (_, _) => LoadApps();
    }

    void Repaint() => Ui.PaintTitleBar(this);

    public static void Open(string? key = null, string? name = null)
    {
        if (_open is null) { _open = new IconsWindow(); _open.Show(); }
        if (_open.WindowState == WindowState.Minimized) _open.WindowState = WindowState.Normal;
        _open.Activate();
        if (key is not null) _open.Select(key, name ?? DockItem.NameOf(key));
    }

    // ---- Programas ----

    async void LoadApps()
    {
        NoApps.Text = Tr("Procurando programas…");
        // Os da dock primeiro: o mesmo programa pode vir tambem pela lista do Windows.
        var docked = Application.Current.Windows.OfType<Dock>().SelectMany(d => d.Items).Select(i => new Hit(HitKind.App, i.Key, i.Name, "")).ToList();
        await Finder.LoadApps();
        var listed = Finder.Apps;
        var rows = await Task.Run(() => docked.Concat(listed.Where(AppRow.IsApp)).DistinctBy(h => Facts.SameFor(h.Key))
            .Select(h => new AppRow(h.Key, h.Name).Look()).OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
        rows.AddRange(_apps.Where(a => !rows.Any(r => Facts.SameFor(r.Key) == Facts.SameFor(a.Key)))); // aberto pelo menu e fora da lista
        _apps = rows;
        Filter();
        if (_wanted is { } key) Select(key, "");
        else if (Current is null) AppList.SelectedIndex = 0;
    }

    void Select(string key, string name)
    {
        var same = Facts.SameFor(key);
        var row = _apps.Find(a => Facts.SameFor(a.Key) == same);
        if (row is null)
        {
            if (name == "") return;
            _wanted = key;
            _apps.Add(row = new AppRow(key, name).Look());
        }
        AppBox.Clear();
        ShowAll.IsChecked = true;
        Filter();
        AppList.SelectedItem = row;
        AppList.ScrollIntoView(row);
        if (_draw == 0) ShowApp();
        IconBox.Focus();
    }

    void OnFilter(object s, RoutedEventArgs e) => Filter();

    void Filter()
    {
        if (!IsInitialized) return;
        var chosen = Current;
        var text = Finder.Plain(AppBox.Text);
        var rows = _apps.Where(a => Finder.Plain(a.Name).Contains(text))
            .Where(a => ShowMissing.IsChecked == true ? a is { Source: IconSource.Auto, Icon: null } : ShowChosen.IsChecked != true || a.Source != IconSource.Auto).ToList();
        AppList.ItemsSource = rows;
        if (chosen is not null && rows.Contains(chosen)) AppList.SelectedItem = chosen;
        NoApps.Text = rows.Count > 0 ? "" : text != "" ? Tr("Nenhum programa com esse nome") : ShowMissing.IsChecked == true ? Tr("Todos os programas têm ícone") : ShowChosen.IsChecked == true ? Tr("Nenhum ícone trocado ainda") : Tr("Procurando programas…");
    }

    void OnApp(object s, SelectionChangedEventArgs e)
    {
        if (Current is null) return; // o filtro escondeu o escolhido: o lado direito continua com ele
        _shown = Current;
        IconBox.Clear();
        ShowApp();
    }

    AppRow? _shown;

    void ShowApp()
    {
        var app = _shown;
        Side.IsEnabled = app is not null;
        Side.Opacity = app is null ? 0.4 : 1;
        AppName.Text = app?.Name ?? Tr("Escolha um programa");
        AppStatus.Text = app?.Status ?? "";
        AutoButton.IsEnabled = app is { Source: not IconSource.Auto };
        OriginalButton.IsEnabled = app is { Source: not IconSource.Original };
        ShowBig();
        Draw();
    }

    async void ShowBig()
    {
        if (_shown is not { } app) { BigIcon.Source = null; return; }
        var icon = await Task.Run(() => DockItem.IconFor(app.Key, app.Name));
        if (_shown == app) BigIcon.Source = icon;
    }

    // ---- Biblioteca ----

    void OnSearch(object s, TextChangedEventArgs e) => Draw();

    void OnResize(object s, SizeChangedEventArgs e) { if (Columns != _columns) Draw(); }

    int Columns => Math.Max(1, (int)((IconList.ActualWidth - 16) / TileWidth));

    IconCell Cell(string name) => _cells.TryGetValue(name, out var cell) ? cell : _cells[name] = new(name);

    async void Draw()
    {
        if (!IsInitialized) return;
        var (draw, app, text, all) = (++_draw, _shown, IconBox.Text.Trim(), IconPack.Names);
        _columns = Columns;
        var lines = new List<object>();
        void Add(string title, IEnumerable<string> names)
        {
            var cells = names.Select(Cell).ToArray();
            if (cells.Length == 0) return;
            lines.Add(new IconHeading(title));
            lines.AddRange(cells.Chunk(_columns).Select(c => new IconLine(c)));
        }
        if (text != "") Add(Tr("Resultados"), Search(all, text));
        else
        {
            if (app is not null && _category == Everything)
            {
                var near = await Task.Run(() => IconMatch.Suggest(app.Key, app.Name, _columns * 2));
                if (draw != _draw) return; // ja mudou de programa
                Add(Tr("Sugestões"), near);
            }
            Add(_category, InCategory(all));
        }
        Mark();
        IconList.ItemsSource = lines;
        if (lines.Count > 0) IconList.ScrollIntoView(lines[0]);
        NoIcons.Text = lines.Count > 0 ? "" : all.Count == 0 ? Tr("A pasta de ícones está vazia. Baixe a biblioteca no botão abaixo.") : Tr("Nenhum ícone com esse nome");
        if (!IconDownload.Running) Count.Text = Tr("{0:N0} ícones", all.Count);
        DownloadButton.Content = all.Count == 0 ? Tr("Baixar biblioteca") : Tr("Baixar ícones novos");
    }

    static IEnumerable<string> Search(IEnumerable<string> all, string text)
    {
        var (plain, compact) = (Finder.Plain(text), IconNames.Compact(text));
        return all.Select(n => (Name: n, At: Finder.Plain(n).IndexOf(plain, StringComparison.Ordinal), Close: compact != "" && IconNames.Compact(n).Contains(compact)))
            .Where(n => n.At >= 0 || n.Close).OrderBy(n => n.At == 0 ? 0 : 1).ThenBy(n => n.Name.Length).Select(n => n.Name);
    }

    IEnumerable<string> InCategory(IReadOnlyCollection<string> all)
    {
        if (_category == Everything) return all;
        if (_category != Others) return IconCategories.All.First(c => c.Name == _category).Icons.Select(IconPack.Exact).OfType<string>();
        var known = IconCategories.All.SelectMany(c => c.Icons).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return all.Where(n => !known.Contains(n));
    }

    void Mark()
    {
        foreach (var cell in _cells.Values) cell.IsCurrent = cell.Name == _shown?.Icon;
    }

    void OnCategory(object s, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        void Add(string name)
        {
            var item = menu.Add("apps", name, () => { _category = name; CategoryButton.Content = name + "  ⌄"; if (IconBox.Text != "") IconBox.Clear(); else Draw(); });
            item.Icon = Kit.Text(name == _category ? "✓" : "");
        }
        Add(Everything);
        menu.AddSeparator();
        foreach (var (name, _) in IconCategories.All) Add(name);
        Add(Others);
        Kit.Drop(CategoryButton, menu);
    }

    void OnSearchKey(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IconBox.Text != "") { IconBox.Clear(); e.Handled = true; }
        if (e.Key != Key.Enter || IconBox.Text.Trim() == "") return;
        e.Handled = true;
        if (Search(IconPack.Names, IconBox.Text.Trim()).FirstOrDefault() is { } first) Use(first);
    }

    // ---- Trocar ----

    void OnPick(object s, RoutedEventArgs e) => Use(((IconCell)((FrameworkElement)s).DataContext).Name);
    void Use(string icon) => Change(app => IconChoices.UsePack(app.Key, app.Name, icon));
    void OnAuto(object s, RoutedEventArgs e) => Change(app => IconChoices.UseAuto(app.Key));
    void OnOriginal(object s, RoutedEventArgs e) => Change(app => IconChoices.UseOriginal(app.Key, app.Name));

    void OnImage(object s, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Tr("Ícone de {0}", _shown?.Name),
            Filter = Tr("Imagens") + " (*.svg;*.png;*.ico;*.jpg;*.webp;*.bmp)|*.svg;*.png;*.ico;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dialog.ShowDialog(this) == true) Change(app => IconChoices.UseImage(app.Key, dialog.FileName));
    }

    static string? Dropped(DragEventArgs e) => (e.Data.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault();

    void OnDragOver(object s, DragEventArgs e)
    {
        e.Effects = Dropped(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    void OnDrop(object s, DragEventArgs e) { if (Dropped(e) is { } file) Change(app => IconChoices.UseImage(app.Key, file)); }

    void Change(Action<AppRow> change)
    {
        if (_shown is not { } app) return;
        try { change(app); }
        catch (Exception e) when (OwnIcons.IsExpected(e))
        {
            MessageBox.Show(this, Tr("Não deu para usar este ícone.") + "\n" + e.Message, "MacBar", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Pode vir tambem do menu da dock.</summary>
    void OnChoice()
    {
        if (_shown is not { } app) return;
        app.Refresh();
        AppStatus.Text = app.Status;
        AutoButton.IsEnabled = app.Source != IconSource.Auto;
        OriginalButton.IsEnabled = app.Source != IconSource.Original;
        ShowBig();
        Mark(); // sem refazer a lista: ela pularia para o topo
    }

    void OnSetting(object? s, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(Settings.IconPack)) OnPack(); }

    async void OnPack()
    {
        _cells.Clear();
        var apps = _apps;
        await Task.Run(() => { foreach (var a in apps) a.Look(); });
        foreach (var a in apps) a.Refresh();
        Filter();
        ShowApp();
    }

    void OnFolder(object s, RoutedEventArgs e) => Ui.Run(Lean.Tool("explorer.exe"), $"\"{IconPack.Folder}\"");

    async void OnDownload(object s, RoutedEventArgs e)
    {
        DownloadButton.IsEnabled = false;
        string done;
        try
        {
            var added = await IconDownload.Run(p => Count.Text = Tr("Baixando… {0:P0}", p));
            done = added switch { 0 => Tr("Você já tem todos os ícones"), 1 => Tr("1 ícone novo"), _ => Tr("{0:N0} ícones novos", added) };
        }
        catch (Exception x) when (IconDownload.IsExpected(x)) { done = Tr("Não deu para baixar. Confira a internet e tente de novo"); }
        Count.Text = done;
        DownloadButton.IsEnabled = true;
    }
}
