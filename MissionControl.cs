using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Todas as janelas abertas lado a lado, ao vivo, cada uma no seu monitor. Clique ou Enter escolhe; Esc ou o fundo volta.</summary>
public static class MissionControl
{
    static readonly List<MissionScreen> Screens = [];
    static bool _closing;

    public static bool IsOpen => Screens.Count > 0;

    public static void Toggle()
    {
        if (IsOpen) Close(); else Open();
    }

    static void Open()
    {
        var windows = new List<IntPtr>();
        Native.EnumWindows((h, _) => { if (Native.IsAppWindow(h) && !Native.IsOwn(h)) windows.Add(h); return true; }, IntPtr.Zero);
        var monitors = Native.Monitors();
        foreach (var m in monitors) Screens.Add(new(m.Bounds, m.Scale, [.. windows.Where(h => Native.MonitorOf(h, monitors) == m.Name)]));
        foreach (var s in Screens) s.Appear();
        // Quem recebe o teclado e a tela onde esta o mouse.
        Native.GetCursorPos(out var c);
        (Screens.Find(s => s.Holds(c)) ?? Screens[0]).Activate();
    }

    /// <summary>As janelas voam de volta para o lugar; a escolhida ja vem para a frente.</summary>
    public static async void Close(IntPtr chosen = 0)
    {
        if (!IsOpen || _closing) return;
        _closing = true;
        if (chosen != 0) Native.Focus(chosen);
        await Task.WhenAll(Screens.Select(s => s.Leave(chosen)));
        foreach (var s in Screens.ToList()) s.Close();
        Screens.Clear();
        _closing = false;
        Lean.Rest();
    }

    /// <summary>O foco foi para um programa de fora, e nao para a nossa tela do outro monitor.</summary>
    internal static void CheckFocus()
    {
        if (IsOpen && !_closing && !Native.IsOwn(Native.GetForegroundWindow())) Close();
    }

    /// <summary>As setas passam de um monitor para o outro.</summary>
    internal static void Step(MissionScreen from, int by)
    {
        if (Screens.Count < 2) return;
        var next = Screens[(Screens.IndexOf(from) + by + Screens.Count) % Screens.Count];
        next.Activate();
        next.Choose(by > 0 ? 0 : int.MaxValue);
    }
}

/// <summary>
/// Um monitor. As miniaturas do Windows ficam por cima de tudo o que o WPF desenha na mesma janela, entao o fundo e outra
/// janela, atras: nela a miniatura e a da area de trabalho, escurecida.
/// </summary>
public sealed class MissionScreen : Window
{
    sealed class Card
    {
        public IntPtr Window, Mirror;
        public int Width, Height; // da imagem
        public Rect From, To; // em pixels da tela
        public bool Minimized;
        public required Border Frame;
        public required FrameworkElement Label;
    }

    const double Gap = 44, LabelSpace = 40, SideRoom = 60, Ring = 5;
    static readonly TimeSpan Flight = TimeSpan.FromMilliseconds(260);

    readonly RECT _bounds;
    readonly double _scale;
    readonly Canvas _canvas = new() { Background = Brushes.Transparent };
    readonly TextBlock _empty = Kit.Text(Tr("Nenhuma janela aberta"), 17);
    readonly Window _back = new() { Title = "MacBar Mission Back", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Background = Brushes.Black };
    readonly List<IntPtr> _backMirrors = [];
    readonly List<Card> _cards = [];
    readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly Stopwatch _clock = new();
    List<IntPtr> _windows;
    IntPtr _hwnd, _front;
    TaskCompletionSource? _landed;
    double _t;
    bool _forward, _flying;
    int _chosen = -1;

    public MissionScreen(RECT bounds, double scale, List<IntPtr> windows)
    {
        (_bounds, _scale, _windows) = (bounds, scale, windows);
        Title = "Mission Control";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        FontFamily = new("Segoe UI Variable Text");
        FontSize = 13;
        Foreground = Brushes.White; // sempre sobre o fundo escurecido
        Background = Brushes.Transparent;
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.Opacity = 0.8;
        Content = new Grid { Children = { _canvas, _empty } };
        _canvas.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource == _canvas) MissionControl.Close(); };
        Deactivated += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, MissionControl.CheckFocus);
        _watch.Tick += (_, _) => Refresh();
        Closed += (_, _) => Release();
    }

    public bool Holds(Native.POINT c) => c.X >= _bounds.Left && c.X < _bounds.Right && c.Y >= _bounds.Top && c.Y < _bounds.Bottom;

    public void Appear()
    {
        var back = Prepare(_back);
        ShowDesktop(back);
        _back.Show();
        Cover(back);
        Owner = _back;
        _hwnd = Prepare(this);
        var source = HwndSource.FromHwnd(_hwnd)!;
        source.CompositionTarget!.BackgroundColor = Colors.Transparent;
        Native.MakeGlass(_hwnd);
        Build();
        Fly(forward: true);
        Show();
        Cover(_hwnd);
        _watch.Start();
    }

    IntPtr Prepare(Window window)
    {
        var h = new WindowInteropHelper(window).EnsureHandle();
        Native.MakeToolWindow(h);
        Native.SkipTransitions(h);
        Native.RoundCorners(h, false);
        Cover(h);
        return h;
    }

    void Cover(IntPtr h) => Native.SetWindowPos(h, Native.HWND_TOPMOST, _bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, Native.SWP_NOACTIVATE);

    void ShowDesktop(IntPtr target)
    {
        const byte dim = 150;
        foreach (var (h, bounds) in Native.DesktopStack())
        {
            var mirror = Native.OpenMirror(target, h);
            if (mirror == IntPtr.Zero) continue;
            _backMirrors.Add(mirror);
            var (r, x, y) = Native.MeasureMirror(mirror, h, bounds);
            int left = Math.Max(r.Left, _bounds.Left), top = Math.Max(r.Top, _bounds.Top), right = Math.Min(r.Right, _bounds.Right), bottom = Math.Min(r.Bottom, _bounds.Bottom);
            if (right <= left || bottom <= top) continue;
            Native.PlaceMirror(mirror, new RECT { Left = left - _bounds.Left, Top = top - _bounds.Top, Right = right - _bounds.Left, Bottom = bottom - _bounds.Top },
                new RECT { Left = (int)((left - r.Left) * x), Top = (int)((top - r.Top) * y), Right = (int)((right - r.Left) * x), Bottom = (int)((bottom - r.Top) * y) }, dim);
        }
    }

    // ---- Cartoes ----

    void Build()
    {
        Release(cardsOnly: true);
        foreach (var h in _windows)
        {
            var mirror = Native.StartMirror(_hwnd, h, out var width, out var height);
            var minimized = Native.IsIconic(h);
            var at = Native.FrameOf(h);
            if (mirror == IntPtr.Zero) (width, height) = minimized ? (800, 500) : (Math.Max(1, at.Width), Math.Max(1, at.Height));
            var from = minimized ? default : new Rect(at.Left, at.Top, Math.Max(1, at.Width), Math.Max(1, at.Height));
            var (frame, label) = Draw(h, mirror == IntPtr.Zero);
            _cards.Add(new() { Window = h, Mirror = mirror, Width = width, Height = height, From = from, Minimized = minimized, Frame = frame, Label = label });
        }
        var side = SideRoom * _scale;
        var room = new Rect(_bounds.Left + side, _bounds.Top + side, Math.Max(1, _bounds.Width - 2 * side), Math.Max(1, _bounds.Height - 2 * side));
        var middle = new Point(room.X + room.Width / 2, room.Y + room.Height / 2);
        var places = MissionLayout.Arrange([.. _cards.Select(c => c.Minimized ? new Rect(middle.X, middle.Y, c.Width, c.Height) : new Rect(c.From.X, c.From.Y, c.Width, c.Height))], room, Gap * _scale, LabelSpace * _scale, _scale);
        for (var i = 0; i < _cards.Count; i++)
        {
            var c = _cards[i];
            c.To = places[i];
            if (c.Minimized) c.From = Rect.Inflate(c.To, -c.To.Width * 0.08, -c.To.Height * 0.08);
            var area = Local(c.To);
            (c.Frame.Width, c.Frame.Height) = (area.Width + 2 * Ring, area.Height + 2 * Ring);
            Canvas.SetLeft(c.Frame, area.X - Ring);
            Canvas.SetTop(c.Frame, area.Y - Ring);
            c.Label.Width = Math.Max(area.Width, 150);
            Canvas.SetLeft(c.Label, area.X + (area.Width - c.Label.Width) / 2);
            Canvas.SetTop(c.Label, area.Bottom + 9);
            _canvas.Children.Add(c.Frame);
            _canvas.Children.Add(c.Label);
        }
        _empty.Visibility = _cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Choose(-1);
    }

    /// <summary>De pixels da tela para as medidas do WPF nesta janela.</summary>
    Rect Local(Rect r) => new((r.X - _bounds.Left) / _scale, (r.Y - _bounds.Top) / _scale, r.Width / _scale, r.Height / _scale);

    (Border, FrameworkElement) Draw(IntPtr window, bool empty)
    {
        var name = Native.TitleOf(window);
        var icon = Kit.Picture(null, 20);
        var big = empty ? Kit.Picture(null, 72) : null;
        LoadIcon(window, icon, big);
        var frame = new Border { CornerRadius = new(8), BorderThickness = new(3), BorderBrush = Brushes.Transparent, Background = empty ? new SolidColorBrush(Color.FromArgb(0x50, 0xFF, 0xFF, 0xFF)) : Brushes.Transparent, Child = big, Cursor = Cursors.Hand };
        AutomationProperties.SetName(frame, name);
        var title = Kit.Text(name, 13, bold: true);
        title.Margin = new(7, 0, 0, 0);
        title.MaxWidth = 300;
        var close = new Button { Content = "\uE8BB", Width = 22, Height = 22, FontSize = 8.5, Style = (Style)FindResource("RoundButton"), Foreground = Brushes.White, Margin = new(6, 0, 0, 0), Opacity = 0 };
        AutomationProperties.SetName(close, Tr("Fechar {0}", name));
        close.Click += (_, _) => Native.PostMessageW(window, Native.WM_CLOSE, 0, 0);
        // O botao do outro lado tem um espaco igual, para o nome continuar no meio.
        var line = new DockPanel { Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, Height = 24 };
        var gap = new Border { Width = 28 };
        DockPanel.SetDock(gap, System.Windows.Controls.Dock.Left);
        DockPanel.SetDock(icon, System.Windows.Controls.Dock.Left);
        DockPanel.SetDock(close, System.Windows.Controls.Dock.Right);
        foreach (var part in new UIElement[] { gap, icon, close, title }) line.Children.Add(part);
        var label = new Grid { Children = { line } };
        foreach (var part in new FrameworkElement[] { frame, label })
        {
            part.MouseEnter += (_, _) => { Choose(_cards.FindIndex(c => c.Window == window)); close.Opacity = 1; };
            part.MouseLeave += (_, _) => close.Opacity = 0;
            part.MouseLeftButtonUp += (_, _) => MissionControl.Close(window);
            part.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) Native.PostMessageW(window, Native.WM_CLOSE, 0, 0); };
        }
        return (frame, label);
    }

    static async void LoadIcon(IntPtr window, params Image?[] images)
    {
        var key = DockItem.KeyOf(window);
        if (key == "") return;
        var source = await AppIcons.Get(key, await Task.Run(() => DockItem.NameOf(key)));
        foreach (var image in images) if (image is not null) image.Source = source;
    }

    /// <summary>Uma janela abriu ou fechou com a tela aberta.</summary>
    void Refresh()
    {
        if (_flying) return;
        var now = _windows.Where(h => Native.IsAppWindow(h)).ToList();
        if (now.Count == _windows.Count) return;
        _windows = now;
        Build();
        Place(1);
    }

    // ---- Escolha pelo teclado ----

    internal void Choose(int index)
    {
        _chosen = _cards.Count == 0 ? -1 : Math.Min(index, _cards.Count - 1);
        for (var i = 0; i < _cards.Count; i++)
        {
            if (i == _chosen) _cards[i].Frame.SetResourceReference(Border.BorderBrushProperty, "Accent");
            else _cards[i].Frame.BorderBrush = Brushes.Transparent;
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape: MissionControl.Close(); break;
            case Key.Enter or Key.Space: if (_chosen >= 0) MissionControl.Close(_cards[_chosen].Window); break;
            case Key.Left: Move(-1, 0); break;
            case Key.Right: Move(1, 0); break;
            case Key.Up: Move(0, -1); break;
            case Key.Down: Move(0, 1); break;
            case Key.Tab: Choose(_cards.Count == 0 ? -1 : (_chosen + (Keyboard.Modifiers == ModifierKeys.Shift ? _cards.Count - 1 + (_chosen < 0 ? 1 : 0) : 1)) % _cards.Count); break;
            default: e.Handled = false; break;
        }
    }

    /// <summary>A janela mais proxima naquela direcao; sem nenhuma, passa para o outro monitor.</summary>
    void Move(int x, int y)
    {
        if (_cards.Count == 0) { MissionControl.Step(this, x + y); return; }
        if (_chosen < 0) { Choose(0); return; }
        static Point Center(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);
        var here = Center(_cards[_chosen].To);
        var next = Enumerable.Range(0, _cards.Count).Where(i => i != _chosen).Select(i => (Index: i, Way: Center(_cards[i].To) - here))
            .Select(n => (n.Index, Ahead: n.Way.X * x + n.Way.Y * y, Aside: Math.Abs(n.Way.X * y) + Math.Abs(n.Way.Y * x)))
            .Where(n => n.Ahead > 1 && n.Aside < n.Ahead * 2.5).OrderBy(n => n.Ahead + 2 * n.Aside).Select(n => n.Index).DefaultIfEmpty(-1).First();
        if (next >= 0) Choose(next); else if (x != 0) MissionControl.Step(this, x);
    }

    // ---- Movimento ----

    /// <summary>O Windows move as miniaturas: aqui so se diz onde cada uma esta em cada quadro.</summary>
    Task Fly(bool forward)
    {
        _forward = forward;
        _landed?.TrySetResult();
        _landed = new();
        _canvas.Opacity = 0;
        Place(forward ? 0 : 1);
        _clock.Restart();
        if (!_flying) CompositionTarget.Rendering += OnFrame;
        _flying = true;
        return _landed.Task;
    }

    void OnFrame(object? sender, EventArgs e)
    {
        var x = Math.Min(1, _clock.Elapsed / Flight);
        var eased = 1 - Math.Pow(1 - x, 3);
        Place(_forward ? eased : 1 - eased);
        if (x < 1) return;
        StopFlight();
        if (_forward) _canvas.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(110)));
        _landed?.TrySetResult();
    }

    void StopFlight()
    {
        CompositionTarget.Rendering -= OnFrame;
        _flying = false;
    }

    /// <summary>0: onde a janela esta de verdade; 1: no lugar dela aqui.</summary>
    void Place(double t)
    {
        _t = t;
        foreach (var c in _cards)
        {
            if (c.Mirror == IntPtr.Zero) continue;
            double Mix(double a, double b) => a + (b - a) * _t;
            var x = Mix(c.From.X, c.To.X) - _bounds.Left;
            var y = Mix(c.From.Y, c.To.Y) - _bounds.Top;
            var area = new RECT { Left = (int)Math.Round(x), Top = (int)Math.Round(y), Right = (int)Math.Round(x + Mix(c.From.Width, c.To.Width)), Bottom = (int)Math.Round(y + Mix(c.From.Height, c.To.Height)) };
            Native.PlaceMirror(c.Mirror, area, opacity: (byte)(c.Minimized && c.Window != _front ? 255 * _t : 255));
        }
    }

    public Task Leave(IntPtr chosen)
    {
        _watch.Stop();
        _front = chosen;
        _canvas.BeginAnimation(OpacityProperty, null);
        // A escolhida pousa por cima das outras: a miniatura aberta por ultimo e a da frente.
        if (_cards.Find(c => c.Window == chosen && !c.Minimized) is { Mirror: not 0 } card)
        {
            var again = Native.StartMirror(_hwnd, card.Window, out _, out _);
            if (again != IntPtr.Zero) { Native.EndMirror(card.Mirror); card.Mirror = again; }
        }
        return Fly(forward: false);
    }

    void Release(bool cardsOnly = false)
    {
        foreach (var c in _cards) if (c.Mirror != IntPtr.Zero) Native.EndMirror(c.Mirror);
        _cards.Clear();
        _canvas.Children.Clear();
        if (cardsOnly) return;
        _watch.Stop();
        if (_flying) StopFlight();
        _landed?.TrySetResult();
        foreach (var m in _backMirrors) Native.EndMirror(m);
        _backMirrors.Clear();
        Dispatcher.BeginInvoke(_back.Close); // depois desta, que e filha dela
    }
}
