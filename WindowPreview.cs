using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MacBar;

/// <summary>
/// As janelas de um app, ao vivo, em cartoes iguais acima da dock. A miniatura fica por cima de tudo o que o WPF desenha,
/// entao titulo e contorno ficam em volta dela. Parar o mouse em um cartao abre a visao grande.
/// </summary>
public sealed class WindowPreview : Window
{
    const double Inset = 6, Gap = 10, Header = 34, MaxThumb = 240, MinThumb = 130, Ratio = 0.5625, ScreenMargin = 12, MaxCrop = 1.2;

    readonly StackPanel _row = new() { Orientation = Orientation.Horizontal };
    readonly List<IntPtr> _mirrors = [];
    readonly IntPtr _hwnd;
    readonly WindowPeek _peek;
    readonly DispatcherTimer _peekTimer = new();
    IntPtr _peekNext;
    List<IntPtr> _shown = [];
    RECT _bounds;
    int _centerX, _bottom;

    /// <summary>O monitor onde ela aparece.</summary>
    public Func<(RECT Bounds, double Scale)> Area { get; init; } = Native.PrimaryMonitor;
    /// <summary>O app mostrado agora, ou null se nao ha previa.</summary>
    public DockItem? Item { get; private set; }
    /// <summary>Uma janela foi escolhida.</summary>
    public event Action? Picked;

    public WindowPreview(Window owner)
    {
        Owner = owner;
        Title = "MacBar Preview";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        FontFamily = new("Segoe UI Variable Text");
        FontSize = 12;
        Background = Brushes.Transparent;
        SetResourceReference(ForegroundProperty, "Fg");
        Content = _row;
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        var source = HwndSource.FromHwnd(_hwnd)!;
        source.CompositionTarget!.BackgroundColor = Colors.Transparent;
        source.AddHook(WndProc);
        Native.MakeShellWindow(_hwnd);
        Native.MakeGlass(_hwnd);
        _peek = new WindowPeek(owner);
        _peekTimer.Tick += (_, _) => { _peekTimer.Stop(); OpenPeek(); };
        MouseLeave += (_, _) => ClosePeek(); // entre um cartao e outro a visao grande continua
    }

    static IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg != Native.WM_MOUSEACTIVATE) return IntPtr.Zero;
        handled = true;
        return Native.MA_NOACTIVATE;
    }

    /// <summary>Mostra as janelas do app centralizadas em um ponto da tela, em pixels.</summary>
    public void Open(DockItem item, int centerX, int bottom)
    {
        Item = item;
        (_centerX, _bottom) = (centerX, bottom);
        Build(WindowsOf(item));
    }

    /// <summary>Refaz so se alguma janela abriu ou fechou.</summary>
    public void Sync()
    {
        if (Item is null) return;
        var windows = WindowsOf(Item);
        if (!windows.SequenceEqual(_shown)) Build(windows);
    }

    public void Dismiss()
    {
        if (Item is null) return;
        Item = null;
        _shown = [];
        ClosePeek();
        ReleaseMirrors();
        Hide();
        _row.Children.Clear();
    }

    /// <summary>O mouse esta na previa ou no caminho entre ela e a dock?</summary>
    public bool Holds(Native.POINT c, int pathBelow)
    {
        const int slack = 8;
        return Item is not null && c.X >= _bounds.Left - slack && c.X < _bounds.Right + slack
            && c.Y >= _bounds.Top - slack && c.Y < _bounds.Bottom + pathBelow;
    }

    /// <summary>Em ordem fixa, para as miniaturas nao trocarem de lugar quando uma janela ganha o foco.</summary>
    static List<IntPtr> WindowsOf(DockItem item) => [.. item.Windows.Where(Native.IsWindowVisible).OrderBy(h => h.ToInt64())];

    void Build(List<IntPtr> windows)
    {
        if (windows.Count == 0) { Dismiss(); return; }
        ClosePeek();
        ReleaseMirrors();
        _row.Children.Clear();
        _shown = windows;

        var (m, scale) = Area();
        var available = m.Width / scale - 2 * ScreenMargin;
        var fits = Math.Max(1, (int)((available + Gap) / (MinThumb + 2 * Inset + Gap))); // o resto continua no menu do botao direito
        var count = Math.Min(fits, windows.Count);
        var thumb = Math.Floor(Math.Clamp((available + Gap) / count - 2 * Inset - Gap, MinThumb, MaxThumb));
        var slot = new Size(thumb, Math.Round(thumb * Ratio));
        double cardWidth = slot.Width + 2 * Inset, height = Header + slot.Height + Inset;

        double x = 0;
        List<(IntPtr Mirror, Rect Area, RECT Part)> images = [];
        foreach (var h in windows.Take(count))
        {
            var mirror = Native.StartMirror(_hwnd, h, out var w, out var t);
            if (mirror != IntPtr.Zero)
            {
                _mirrors.Add(mirror);
                var (area, part) = Fit(w, t, slot);
                area.Offset(x + Inset, Header);
                images.Add((mirror, area, part));
            }
            var card = Card(h, slot, mirror == IntPtr.Zero);
            if (x > 0) card.Margin = new(Gap, 0, 0, 0);
            _row.Children.Add(card);
            x += cardWidth + Gap;
        }

        int pixelWidth = (int)Math.Ceiling((x - Gap) * scale), pixelHeight = (int)Math.Ceiling(height * scale), margin = (int)(ScreenMargin * scale);
        var left = Math.Max(m.Left + margin, Math.Min(_centerX - pixelWidth / 2, m.Right - margin - pixelWidth));
        _bounds = new RECT { Left = left, Top = _bottom - pixelHeight, Right = left + pixelWidth, Bottom = _bottom };
        Place();
        if (!IsVisible) { Show(); Place(); } // de novo: ao aparecer, o WPF pode ajustar a medida para a escala do monitor

        foreach (var (mirror, area, part) in images)
            Native.PlaceMirror(mirror, new RECT
            {
                Left = (int)Math.Round(area.Left * scale), Top = (int)Math.Round(area.Top * scale),
                Right = (int)Math.Round(area.Right * scale), Bottom = (int)Math.Round(area.Bottom * scale)
            }, part);
    }

    void Place() => Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, Native.SWP_NOACTIVATE);

    /// <summary>
    /// Onde a imagem fica no espaco do cartao e que pedaco dela aparece. Se a proporcao for parecida, preenche tudo cortando a sobra;
    /// se for bem diferente, como uma janela em pe, aparece inteira e centralizada.
    /// </summary>
    static (Rect Area, RECT Part) Fit(int width, int height, Size slot)
    {
        double fit = Math.Min(slot.Width / width, slot.Height / height), cover = Math.Max(slot.Width / width, slot.Height / height);
        if (cover / fit > MaxCrop)
            return (new Rect((slot.Width - width * fit) / 2, (slot.Height - height * fit) / 2, width * fit, height * fit), new RECT { Right = width, Bottom = height });
        int w = Math.Min(width, (int)Math.Round(slot.Width / cover)), h = Math.Min(height, (int)Math.Round(slot.Height / cover));
        var left = (width - w) / 2;
        return (new Rect(slot), new RECT { Left = left, Right = left + w, Bottom = h }); // corta embaixo, nunca o topo
    }

    /// <summary>Um bloco so: titulo e fechar em cima, a imagem logo abaixo. O contorno acende sob o mouse.</summary>
    Border Card(IntPtr window, Size slot, bool empty)
    {
        var name = Native.TitleOf(window);
        var icon = Picture(18);
        icon.Margin = new(0, 0, 7, 0);
        var close = new Button { Content = "\uE8BB", Style = (Style)FindResource("RoundButton"), Width = 24, Height = 24, FontSize = 9 };
        AutomationProperties.SetName(close, Tr("Fechar {0}", name));
        close.Click += (_, _) => Native.PostMessageW(window, Native.WM_CLOSE, 0, 0);
        DockPanel.SetDock(icon, System.Windows.Controls.Dock.Left);
        DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
        var header = new DockPanel
        {
            Height = Header - 1, // o contorno ocupa 1
            Margin = new(Inset + 2, 0, Inset - 2, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Children = { icon, close, new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center } }
        };
        var content = new Grid { Children = { new GlassPane { Role = GlassRole.Preview, Corner = 12, Margin = new(-1) }, header } };
        if (empty)
        {
            var big = Picture(52);
            big.Margin = new(0, Header, 0, Inset);
            content.Children.Add(big);
        }

        var card = new Border
        {
            Width = slot.Width + 2 * Inset,
            Height = Header + slot.Height + Inset,
            CornerRadius = new(12),
            BorderThickness = new(1),
            Child = content
        };
        card.SetResourceReference(Border.BackgroundProperty, "FlyoutBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "PreviewRim");
        AutomationProperties.SetName(card, name);
        card.MouseEnter += (_, _) =>
        {
            card.SetResourceReference(Border.BorderBrushProperty, "Accent");
            AskPeek(window);
        };
        card.MouseLeave += (_, _) =>
        {
            card.SetResourceReference(Border.BorderBrushProperty, "PreviewRim");
            _peekTimer.Stop();
        };
        card.MouseLeftButtonUp += (_, _) =>
        {
            Native.Focus(window);
            Picked?.Invoke();
        };
        return card;
    }

    /// <summary>Abre a visao grande depois da espera; se ja houver uma aberta, troca na hora.</summary>
    void AskPeek(IntPtr window)
    {
        _peekTimer.Stop();
        if (!Settings.Current.WindowPeek) return;
        _peekNext = window;
        if (_peek.Shown != IntPtr.Zero || Settings.Current.PeekDelay <= 0) { OpenPeek(); return; }
        _peekTimer.Interval = TimeSpan.FromMilliseconds(Settings.Current.PeekDelay);
        _peekTimer.Start();
    }

    void OpenPeek()
    {
        if (Item is not null) _peek.Open(_peekNext, _bounds.Top, Area());
    }

    void ClosePeek()
    {
        _peekTimer.Stop();
        _peek.Dismiss();
    }

    Image Picture(double size)
    {
        var image = new Image { Source = Item!.Icon, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    void ReleaseMirrors()
    {
        foreach (var mirror in _mirrors) Native.EndMirror(mirror);
        _mirrors.Clear();
    }

    protected override void OnClosed(EventArgs e)
    {
        _peekTimer.Stop();
        _peek.Close();
        ReleaseMirrors();
        base.OnClosed(e);
    }
}
