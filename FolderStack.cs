using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MacBar;

/// <summary>O conteudo de uma pasta da dock, em leque ou em grade. Fecha ao clicar fora, abrir algo ou apertar Esc.</summary>
public sealed partial class FolderStack : Window
{
    sealed record Entry(string Path, string Name, bool IsFolder);

    const int FanMost = 9, GridMost = 200, Columns = 5;
    const double Step = 58, FanIcon = 46, LabelMost = 230, FanLeft = 290, FanRight = 170, Tile = 100;
    static readonly Thickness Halo = new(28, 20, 28, 34);

    readonly DockFolder _folder;
    readonly (RECT Bounds, double Scale) _area;
    readonly double _centerX, _floor; // o icone da dock e o limite de baixo, em unidades do WPF
    readonly Stack<string> _trail = new();
    string _path;
    bool _closing;
    int _turn; // cada pasta aberta; as imagens da anterior sao deixadas de lado

    public DockItem Item { get; }

    public FolderStack(DockItem item, (RECT, double) area, double centerX, double floor)
    {
        Item = item;
        _folder = Folders.Find(item.Key);
        _path = item.Key;
        (_area, _centerX, _floor) = (area, centerX, floor);
        Title = item.Name;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SizeToContent = SizeToContent.WidthAndHeight;
        FontFamily = new("Segoe UI Variable Text");
        FontSize = 13;
        SetResourceReference(ForegroundProperty, "Fg");
        SourceInitialized += (_, _) => Native.MakeToolWindow(new WindowInteropHelper(this).Handle);
        PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) CloseOnce(); };
        Deactivated += (_, _) => CloseOnce();
        Closed += (_, _) => { _turn++; Lean.Rest(); };
    }

    double Room => _floor - _area.Bounds.Top / _area.Scale - 40; // sem cobrir a barra

    /// <summary>Le a pasta antes de aparecer, para a janela ja nascer do tamanho certo.</summary>
    public async Task Open()
    {
        await Draw();
        if (_closing) return;
        Show();
        Activate();
    }

    async Task Draw()
    {
        var turn = ++_turn;
        var path = _path;
        var found = await Task.Run(() => Read(path, _folder.Sort));
        if (turn != _turn || _closing) return;
        var most = Math.Min(FanMost, (int)(Room / Step) - 1);
        // Dentro de uma subpasta a visao continua a mesma de quem a abriu, que so pode ter sido a grade.
        var fan = found is { Count: > 0 } && _trail.Count == 0 && (_folder.View == StackView.Fan || _folder.View == StackView.Auto && found.Count <= most);
        List<(Entry Entry, Image Image)> images = [];
        if (fan) DrawFan(found!, most, images); else DrawGrid(found, images);
        LoadImages(images, turn);
    }

    /// <summary>null quando a pasta nao existe mais ou nao pode ser lida.</summary>
    static List<Entry>? Read(string path, StackSort sort)
    {
        try
        {
            var all = new DirectoryInfo(path).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System }).ToList();
            // A data de criacao e a de chegada na pasta: um arquivo baixado guarda a de modificacao original.
            all = sort == StackSort.Name ? [.. all.OrderBy(f => f is FileInfo).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)] : [.. all.OrderByDescending(f => f.CreationTimeUtc)];
            return [.. all.Select(f => new Entry(f.FullName, NameOf(f), f is DirectoryInfo))];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { return null; }
    }

    static string NameOf(FileSystemInfo f) => f.Extension.ToLowerInvariant() is ".lnk" or ".url" ? Path.GetFileNameWithoutExtension(f.Name) : f.Name;

    /// <summary>Uma de cada vez, fora da thread da tela: fazer miniatura de foto e video demora.</summary>
    async void LoadImages(List<(Entry Entry, Image Image)> images, int turn)
    {
        var size = (int)(FanIcon * _area.Scale * 1.25);
        foreach (var (entry, image) in images)
        {
            var source = await Task.Run(() => PictureOf(entry, size));
            if (turn != _turn) return;
            image.Source = source;
        }
    }

    void Launch(string path)
    {
        CloseOnce();
        FileManager.Open(path);
    }

    // ---- Leque ----

    void DrawFan(List<Entry> found, int most, List<(Entry, Image)> images)
    {
        var shown = found.Take(most).ToList();
        if (_folder.Sort == StackSort.Name) shown.Reverse(); // o leque sobe a partir da dock, e a ordem alfabetica se le de cima para baixo
        var left = _area.Bounds.Left / _area.Scale + 8;
        var flip = _centerX - FanLeft < left; // perto da borda esquerda os nomes vao para o outro lado
        var canvas = new Canvas { Width = FanLeft + FanRight, Height = (shown.Count + 1) * Step + 44 }; // a folga de cima e para o nome inclinado
        if (flip) canvas.Width = FanRight + FanLeft + 60;
        var origin = flip ? 50 : FanLeft;
        for (var i = 0; i <= shown.Count; i++)
        {
            var last = i == shown.Count;
            var image = Kit.Picture(null, FanIcon);
            FrameworkElement icon = image;
            if (last)
            {
                var circle = new Border { Width = 38, Height = 38, CornerRadius = new(19), BorderThickness = new(1), Margin = new(4), Child = Kit.Glyph("\uE8A7", 15) };
                circle.SetResourceReference(Border.BackgroundProperty, "FlyoutBrush");
                circle.SetResourceReference(Border.BorderBrushProperty, "PanelRim");
                icon = circle;
            }
            else images.Add((shown[i], image));
            var text = last ? found.Count > shown.Count ? Tr("Mais {0} no Explorador", found.Count - shown.Count) : Tr("Abrir pasta") : shown[i].Name;
            var path = last ? _path : shown[i].Path;
            var item = FanItem(icon, text, flip, () => Launch(path));
            item.MaxWidth = canvas.Width;
            if (!last) AddMenu(item, shown[i], image);
            var shift = 1.15 * i * i;
            if (flip) Canvas.SetLeft(item, origin + shift - FanIcon / 2); else Canvas.SetRight(item, canvas.Width - origin - shift - FanIcon / 2);
            Canvas.SetBottom(item, 12 + i * Step);
            Rise(item, shift, i, flip);
            canvas.Children.Add(item);
        }
        Content = canvas;
        Left = Math.Min(_centerX - origin, _area.Bounds.Right / _area.Scale - (flip ? FanRight : canvas.Width) + 40);
        Top = _floor - canvas.Height;
    }

    static readonly ControlTemplate Bare = new(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };

    static Button FanItem(FrameworkElement icon, string text, bool flip, Action click)
    {
        var name = Kit.Text(text);
        name.MaxWidth = LabelMost;
        var label = new Border { CornerRadius = new(9), BorderThickness = new(1), Padding = new(10, 4, 10, 5), Child = name, VerticalAlignment = VerticalAlignment.Center, Margin = flip ? new(10, 0, 0, 0) : new(0, 0, 10, 0) };
        void Paint(bool on)
        {
            label.SetResourceReference(Border.BackgroundProperty, on ? "Accent" : "FlyoutBrush");
            label.SetResourceReference(Border.BorderBrushProperty, "PanelRim");
            if (on) name.Foreground = Brushes.White; else name.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        }
        Paint(false);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent };
        row.Children.Add(flip ? icon : label);
        row.Children.Add(flip ? label : icon);
        var b = new Button { Content = row, Template = Bare, Focusable = false, ToolTip = text };
        b.SetResourceReference(ForegroundProperty, "Fg");
        ToolTipService.SetInitialShowDelay(b, 900);
        AutomationProperties.SetName(b, text);
        b.MouseEnter += (_, _) => Paint(true);
        b.MouseLeave += (_, _) => Paint(false);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Sai do icone da dock e sobe ate o lugar, abrindo a curva.</summary>
    static void Rise(FrameworkElement item, double shift, int i, bool flip)
    {
        var move = new TranslateTransform();
        item.RenderTransformOrigin = new(flip ? 0 : 1, 0.5);
        item.RenderTransform = new TransformGroup { Children = { new RotateTransform(i * 0.9), move } };
        var time = TimeSpan.FromMilliseconds(190 + 18 * i);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(i * Step + 20, 0, time) { EasingFunction = ease });
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-shift, 0, time) { EasingFunction = ease });
        item.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
    }

    // ---- Grade ----

    void DrawGrid(List<Entry>? found, List<(Entry, Image)> images)
    {
        var explore = Kit.Plain(Tr("Abrir pasta"), () => Launch(_path));
        var title = Kit.Text(_trail.Count == 0 ? Item.Name : Path.GetFileName(_path), 14, bold: true);
        Button? back = null;
        if (_trail.Count > 0)
        {
            back = Kit.Round("\uE76B", Tr("Voltar"), async () => { _path = _trail.Pop(); await Draw(); }, 26);
            back.Margin = new(-4, 0, 4, 0);
        }
        var header = Kit.Line(back, title, explore);
        header.Margin = new(6, 0, 2, 8);
        var body = new StackPanel { Width = Columns * Tile, Children = { header } };
        if (found is not { Count: > 0 })
        {
            var empty = Kit.Text(found is null ? Tr("Não deu para ler esta pasta") : Tr("Pasta vazia"), dim: true);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new(0, 24, 0, 28);
            body.Children.Add(empty);
        }
        else
        {
            var grid = new UniformGrid { Columns = Columns, VerticalAlignment = VerticalAlignment.Top };
            foreach (var entry in found.Take(GridMost))
            {
                var image = Kit.Picture(null, FanIcon);
                images.Add((entry, image));
                var name = Kit.Text(entry.Name, 11.5);
                (name.TextWrapping, name.TextAlignment, name.VerticalAlignment, name.Height, name.Margin) = (TextWrapping.Wrap, TextAlignment.Center, VerticalAlignment.Top, 32, new(0, 6, 0, 0));
                var tile = Kit.Row(new StackPanel { Children = { image, name } }, entry.Name, async () =>
                {
                    if (!entry.IsFolder) { Launch(entry.Path); return; }
                    _trail.Push(_path);
                    _path = entry.Path;
                    await Draw();
                });
                tile.ToolTip = entry.Name;
                AddMenu(tile, entry, image);
                ToolTipService.SetInitialShowDelay(tile, 900);
                grid.Children.Add(tile);
            }
            body.Children.Add(Kit.Scroll(grid, Math.Min(460, Room - 110)));
            if (found.Count > GridMost)
            {
                var more = Kit.Text(Tr("Mais {0} no Explorador", found.Count - GridMost), 11.5, dim: true);
                more.HorizontalAlignment = HorizontalAlignment.Center;
                more.Margin = new(0, 8, 0, 0);
                body.Children.Add(more);
            }
        }
        var surface = Kit.Surface(body, Halo, 12).Root;
        Content = surface;
        surface.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
        double width = surface.DesiredSize.Width, height = surface.DesiredSize.Height, m = 8;
        Left = Math.Clamp(_centerX - width / 2, _area.Bounds.Left / _area.Scale + m - Halo.Left, Math.Max(_area.Bounds.Left / _area.Scale, _area.Bounds.Right / _area.Scale - m + Halo.Right - width));
        Top = _floor + Halo.Bottom - height - 4;
        if (!IsVisible) surface.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true; // o Windows avisa "perdeu o foco" no meio do fechamento
        base.OnClosing(e);
    }

    public void CloseOnce()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }
}
