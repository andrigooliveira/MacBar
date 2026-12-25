using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MacBar;

public partial class Dock : Window
{
    static double ItemWidth => 50 + Settings.Current.Spacing;
    static double Gap => Settings.Current.EdgeGap;

    readonly ObservableCollection<DockItem> _pinned = [], _running = [], _lead = [], _tail = [];
    readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(80) };
    readonly DispatcherTimer _autoHide = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(60) };
    readonly Native.WinEventProc _onEvent; // referencia viva: o Windows chama este delegate
    readonly List<IntPtr> _hooks = [];
    List<IntPtr> _windows = [];
    IntPtr _hwnd;
    DockItem? _pressed, _shut;
    Point _pressedAt;
    bool _dragging, _menuOpen, _tucked, _summoned; // _summoned: aberta por um toque na borda da tela
    long _tuckSince;

    readonly string? _monitor; // null: a principal
    (RECT Bounds, double Scale) _area;
    long _fullscreenAt;
    bool _fullscreen;

    public bool IsMain => _monitor is null;
    /// <summary>O monitor em que esta dock mora.</summary>
    (RECT Bounds, double Scale) Area => IsMain ? Native.PrimaryMonitor() : _area;

    void FindArea()
    {
        if (IsMain) return;
        var found = Native.Monitors().Find(m => m.Name == _monitor);
        if (found.Name is not null) _area = (found.Bounds, found.Scale);
    }

    /// <summary>Procurar tela cheia passa por todas as janelas: nos outros monitores tambem vale por um instante.</summary>
    bool Fullscreen()
    {
        if (IsMain) return Native.FullscreenOnPrimary();
        var now = Environment.TickCount64;
        if (now - _fullscreenAt < 200) return _fullscreen;
        _fullscreenAt = now;
        return _fullscreen = Native.FullscreenOn(_area.Bounds);
    }

    public Dock(string? monitor = null)
    {
        _monitor = monitor;
        FindArea();
        InitializeComponent();
        ApplySettings();
        Settings.Changed += ApplySettings;
        Theme.Changed += PaintShelf;
        IconPack.Watch();
        IconPack.Changed += ReloadIcons;
        IconChoices.Changed += ReloadIcons;
        _backdrop.Show();
        Owner = _backdrop; // garante a dock sempre na frente do vidro
        Shelf.SizeChanged += (_, _) => SyncBackdrop();
        LoadPins(PinStore.Load());
        SyncFolders();
        Folders.Changed += SyncFolders;
        PinnedRow.ItemsSource = _pinned;
        RunningRow.ItemsSource = _running;
        StartRow.ItemsSource = _lead;
        TrashRow.ItemsSource = _tail;
        Shelf.MouseDown += OnMiddleDown;
        _onEvent = (_, ev, h, obj, child, _, _) => { if (obj == 0 && child == 0 && Matters(ev, h)) _refresh.Start(); };
        _refresh.Tick += (_, _) => { _refresh.Stop(); Refresh(); };
        _autoHide.Tick += (_, _) => WatchEdge();
        _previewTimer.Tick += (_, _) => WatchPreview();
        _badges.Tick += (_, _) => CountBadges();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Native.MakeShellWindow(_hwnd);
        HwndSource.FromHwnd(_hwnd)!.AddHook(WndProc);
        if (IsMain)
        {
            StartGenie();
            WindowGenie.Start(FindTarget);
        }
        else Glass.Visibility = Visibility.Collapsed; // o vidro so conhece o monitor principal
        Place();
        Reserve();
        Hook(0x0003, 0x0003); // foreground
        Hook(0x0016, 0x0017); // minimizar e restaurar
        Hook(Destroyed, Hidden); // destruir, mostrar, esconder
        Hook(0x8017, 0x8018); // trocar de area de trabalho virtual
        Refresh();
        _autoHide.Start();
        SyncBadges();
        Animate();
    }

    const uint Destroyed = 0x8001, Hidden = 0x8003;

    /// <summary>O Windows avisa de cada dica e menu que aparece em qualquer app: so interessam as janelas da dock.</summary>
    bool Matters(uint ev, IntPtr h) => ev switch
    {
        Destroyed or Hidden => _windows.Contains(h),
        Native.EVENT_OBJECT_SHOW => Native.MayBeApp(h),
        _ => true
    };

    void Hook(uint min, uint max) => _hooks.Add(Native.SetWinEventHook(min, max, IntPtr.Zero, _onEvent, 0, 0, 0));

    void Place()
    {
        FindArea();
        var (m, scale) = Area;
        var h = (int)((((Shelf.Height + 50 * Settings.Current.Magnification + 60) * _size) + Gap) * scale);
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, m.Left, m.Bottom - h, m.Width, h, Native.SWP_NOACTIVATE);
    }

    IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg is Native.WM_DISPLAYCHANGE or Native.WM_DPICHANGED) Dispatcher.BeginInvoke(() => { if (IsMain && msg == Native.WM_DISPLAYCHANGE) Docks.Sync(); Place(); Reserve(); Animate(); });
        if (msg == _taskbarCreated && w != TrayHost.OwnAnnouncement) { _reserved = false; Reserve(); }
        if (msg == Native.WM_MOUSEACTIVATE) { handled = true; return Native.MA_NOACTIVATE; }
        var result = IntPtr.Zero;
        if (OnGenieMessage(msg, w, ref result)) handled = true;
        return result;
    }

    // ---- Janelas abertas ----

    void Refresh()
    {
        if (_dragging) return;
        _windows = [];
        Native.EnumWindows((h, _) => { if (Native.IsAppWindow(h)) _windows.Add(h); return true; }, IntPtr.Zero);

        var groups = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
        foreach (var h in _windows)
        {
            var key = KeyOf(h);
            if (key == "") continue;
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = [];
            list.Add(h);
        }

        foreach (var gone in _keys.Keys.Except(_windows).ToList()) _keys.Remove(gone);

        var before = _running.ToList();
        foreach (var item in _pinned)
            item.Windows = groups.Remove(item.Key, out var w) ? w : [];
        for (var i = _running.Count - 1; i >= 0; i--)
            if (groups.Remove(_running[i].Key, out var w)) _running[i].Windows = w;
            else _running.RemoveAt(i);
        if (!Settings.Current.ShowRunning) { groups.Clear(); _running.Clear(); }
        foreach (var (key, w) in groups) _running.Add(new DockItem(key) { Windows = w });
        UpdateDivider();
        if (!before.SequenceEqual(_running)) Animate(); // sem icone novo, nada se mexe
        SyncPreview();
    }

    readonly Dictionary<IntPtr, (string Key, long At)> _keys = [];

    /// <summary>Descobrir o programa de uma janela abre o processo dele: vale por alguns segundos, porque um app pode se identificar depois de abrir.</summary>
    string KeyOf(IntPtr h)
    {
        const int fresh = 5000;
        var now = Environment.TickCount64;
        if (_keys.TryGetValue(h, out var known) && now - known.At < fresh) return known.Key;
        var key = DockItem.KeyOf(h);
        _keys[h] = (key, now);
        return key;
    }

    /// <summary>Os programas que aparecem na dock agora.</summary>
    public IEnumerable<DockItem> Items => Cells().OfType<DockItem>();

    void ReloadIcons()
    {
        foreach (var item in Cells()) item?.ReloadIcon();
    }

    void UpdateDivider()
    {
        static Visibility If(bool on) => on && Settings.Current.ShowDivider ? Visibility.Visible : Visibility.Collapsed;
        var fixedCount = _lead.Count + _pinned.Count;
        Divider.Visibility = If(fixedCount > 0 && _running.Count > 0);
        TrashDivider.Visibility = If(_tail.Count > 0 && fixedCount + _running.Count > 0);
    }

    static async void LaunchWithBounce(DockItem item)
    {
        item.Launch();
        if (!Settings.Current.Bounce) return;
        item.IsLaunching = true;
        await Task.Delay(8000); // desiste se nenhuma janela aparecer
        item.IsLaunching = false;
    }

    void Activate(DockItem item)
    {
        if (item.IsFolder) { OpenStack(item); return; }
        if (item.IsSpecial) { item.Launch(); return; }
        if (!item.IsRunning) { LaunchWithBounce(item); return; }
        // Sem outra janela para assumir, o Windows continua dando a minimizada como a que esta em uso.
        var front = Native.GetForegroundWindow();
        if (item.Windows.Contains(front) && !Native.IsIconic(front))
        {
            if (Settings.Current.ClickActive == ClickAction.Minimize)
                foreach (var h in item.Windows) WindowGenie.MinimizeWindow(h);
            else if (Settings.Current.ClickActive == ClickAction.Cycle)
                Native.Focus(item.Windows[^1]); // a usada ha mais tempo
        }
        else
            Native.Focus(item.Windows.FirstOrDefault(h => !Native.IsIconic(h), item.Windows[0]));
    }

    // ---- Clique e arrastar ----

    static DockItem? ItemAt(RoutedEventArgs e) => (e.OriginalSource as FrameworkElement)?.DataContext as DockItem;

    void OnDown(object s, MouseButtonEventArgs e)
    {
        if (ItemAt(e) is not { } item) return;
        _pressed = item;
        _pressedAt = e.GetPosition(this);
        MutePreview();
        _shut = _stack?.Item; // clicar de novo na pasta aberta so fecha
        CloseStack();
        Shelf.CaptureMouse(); // na prateleira: o icone e recriado quando muda de lugar
    }

    void OnMove(object s, MouseEventArgs e)
    {
        _hover = true;
        _mouseX = e.GetPosition(this).X;
        _mouseY = e.GetPosition(this).Y;
        Animate();
        if (_pressed is null) HoverItem(ItemAt(e));
        if (_pressed is null || _pressed.IsSpecial || Settings.Current.LockDock) return;
        if (!_dragging && Math.Abs(e.GetPosition(this).X - _pressedAt.X) < 8) return;
        if (!_dragging) BeginDrag(_pressed);

        var x = e.GetPosition(PinnedRow).X;
        var from = _pinned.IndexOf(_pressed);
        if (from >= 0)
        {
            var to = Math.Clamp((int)Math.Floor(x / ItemWidth), 0, _pinned.Count - 1);
            if (to != from) Reorder(() => _pinned.Move(from, to));
        }
        else if (x < PinnedRow.ActualWidth) // arrastou um app aberto para os fixados: fixa
        {
            var item = _pressed;
            var to = Math.Clamp((int)Math.Floor(x / ItemWidth), 0, _pinned.Count);
            Reorder(() =>
            {
                _running.Remove(item);
                _pinned.Insert(to, item);
                UpdateDivider();
            });
            Panel.SetZIndex(PinnedRow, 1);
            Panel.SetZIndex(RunningRow, 0);
        }
    }

    void OnMiddleDown(object s, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && Settings.Current.MiddleClickOpens && ItemAt(e) is { IsSpecial: false } item) item.Launch();
    }

    void OnLeave(object s, MouseEventArgs e)
    {
        _hover = false;
        HoverItem(null);
        Animate();
    }

    void OnUp(object s, MouseButtonEventArgs e)
    {
        var clicked = _dragging ? null : _pressed;
        Shelf.ReleaseMouseCapture();
        if (clicked is not null && ReferenceEquals(ItemAt(e) ?? ItemUnder(e), clicked) && clicked != _shut) Activate(clicked);
        _shut = null;
    }

    DockItem? ItemUnder(MouseEventArgs e) =>
        (Shelf.InputHitTest(e.GetPosition(Shelf)) as FrameworkElement)?.DataContext as DockItem;

    void OnLostCapture(object s, MouseEventArgs e)
    {
        var moved = _dragging;
        _pressed = null;
        _dragging = false;
        Animate(); // o icone desliza ate o lugar
        if (moved) { SavePins(); _refresh.Start(); }
    }

    public bool IsPinned(string key) => _pinned.Any(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Fixa um programa escolhido fora da dock.</summary>
    public void Pin(string key, string name)
    {
        if (IsPinned(key)) return;
        var item = _running.FirstOrDefault(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (item is not null) _running.Remove(item);
        _pinned.Add(item ?? new(key, name));
        SavePins();
        Refresh();
    }

    /// <summary>Altura que ela ocupa na base da tela.</summary>
    public double Reserved => Shelf.Height * _size + Gap;

    void SavePins()
    {
        var pins = _pinned.Select(i => new Pin(i.Key, i.Name)).ToList();
        PinStore.Save(pins);
        Docks.SharePins(this, pins);
    }

    /// <summary>Troca os fixados, reaproveitando os icones que ja estao aqui.</summary>
    public void LoadPins(List<Pin> pins)
    {
        var here = _pinned.Concat(_running).ToList();
        _pinned.Clear();
        foreach (var pin in pins)
        {
            var item = here.Find(i => i.Key.Equals(pin.Key, StringComparison.OrdinalIgnoreCase));
            if (item is not null) _running.Remove(item);
            _pinned.Add(item ?? new(pin.Key, pin.Name));
        }
        if (_hwnd != IntPtr.Zero) Refresh();
        Animate();
    }

    // ---- Menu do botao direito ----

    void OnRightClick(object s, MouseButtonEventArgs e)
    {
        var menu = new ContextMenu();
        if (ItemAt(e) is not { } item) // pontas e divisorias
        {
            menu.Add("tasks", Tr("Gerenciador de Tarefas"), () => Ui.Run(Lean.Tool("taskmgr.exe")));
            menu.Add("gear", Tr("Configurações do Windows"), () => Ui.Run("ms-settings:"));
            menu.Add("terminal", Tr("Terminal"), () => Ui.Run("wt.exe"));
            menu.Add("run", Tr("Executar…"), () => Ui.WinKey('R'), "Win+R");
            menu.AddSeparator();
            menu.Add("mission", "Mission Control", MissionControl.Toggle, Settings.Current.MissionHotkey is var key && !Hotkey.Parse(key).IsNone ? Hotkey.Parse(key).ToString() : "");
            menu.Add("desktop", Tr("Mostrar Área de Trabalho"), () => Ui.WinKey('D'), "Win+D");
            menu.Add(Settings.Current.LockDock ? "unlock" : "lock", Settings.Current.LockDock ? Tr("Destravar Ordem dos Ícones") : Tr("Travar Ordem dos Ícones"), () => Settings.Current.LockDock = !Settings.Current.LockDock);
            menu.Add("folder", Tr("Adicionar Pasta…"), Folders.Choose);
            menu.AddSeparator();
            menu.Add("brush", Tr("Ajustes do Dock…"), SettingsWindow.OpenDock);
            ShowMenu(menu, e);
            return;
        }
        void Add(string icon, string text, Action action) => menu.Add(icon, text, action);
        if (item.IsSpecial)
        {
            Add("open", item.IsFolder ? Tr("Abrir no Explorador") : Tr("Abrir"), item.Launch);
            if (item.IsFolder) AddFolderMenu(menu, item);
            if (_trash is { } trash && item == trash.Item) menu.Add("trash", Tr("Esvaziar Lixeira…"), trash.Empty).IsEnabled = trash.HasItems;
            if (item.Key == DockItem.StartKey && Settings.Current.OwnStart) Add("start", Tr("Abrir o Iniciar do Windows"), Ui.StartMenu);
            AddIconMenu(menu, item);
            menu.AddSeparator();
            Add("unpin", Tr("Remover do Dock"), () => { if (item.IsFolder) Folders.Remove(item.Key); else if (item.Key == DockItem.StartKey) Settings.Current.ShowStart = false; else Settings.Current.ShowTrash = false; });
            ShowMenu(menu, e);
            return;
        }

        foreach (var h in item.Windows) Add("window", Native.TitleOf(h), () => Native.Focus(h));
        if (item.IsRunning) menu.AddSeparator();
        Add(item.IsRunning ? "newwindow" : "open", item.IsRunning ? Tr("Nova janela") : Tr("Abrir"), item.IsRunning ? item.Launch : () => LaunchWithBounce(item));
        if (_pinned.Contains(item)) Add("unpin", Tr("Remover do Dock"), () => { _pinned.Remove(item); SavePins(); Refresh(); });
        else Add("pin", Tr("Manter no Dock"), () => { _running.Remove(item); _pinned.Add(item); SavePins(); Refresh(); });
        AddIconMenu(menu, item);
        if (item.IsRunning)
            Add("close", Tr("Encerrar"), () => { foreach (var h in item.Windows) Native.PostMessageW(h, Native.WM_CLOSE, 0, 0); });
        ShowMenu(menu, e);
    }

    void ShowMenu(ContextMenu menu, MouseButtonEventArgs e)
    {
        menu.Closed += (_, _) =>
        {
            _menuOpen = false;
            _hover = Shelf.IsMouseOver;
            Animate();
        };
        menu.PlacementTarget = Shelf;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
        menu.HorizontalOffset = e.GetPosition(Shelf).X * _size - 100 - Ui.MenuHalo.Left;
        menu.VerticalOffset = Ui.MenuHalo.Bottom - 10;
        _menuOpen = true;
        MutePreview();
        Animate();
        menu.Open(this);
    }

    // ---- Esconder quando uma janela encosta ----

    const int EdgeDepth = 4;
    long _checkedAt;
    bool _touched;

    /// <summary>Olha o mouse o tempo todo, que e barato, para nao perder um toque rapido na borda; as janelas, so de vez em quando.</summary>
    void WatchEdge()
    {
        var now = Environment.TickCount64;
        _touched |= _tucked && AtEdge(); // fica guardado ate a proxima checagem
        if (now - _checkedAt < (_touched ? 50 : 120)) return;
        _checkedAt = now;
        UpdateAutoHide();
    }

    bool AtEdge()
    {
        Native.GetCursorPos(out var c);
        if (c.X == _edgeAt.X && c.Y == _edgeAt.Y && !_atEdge) return false; // mouse parado longe da borda
        _edgeAt = c;
        return _atEdge = Touches(c);
    }

    Native.POINT _edgeAt;
    bool _atEdge;

    bool Touches(Native.POINT c)
    {
        var m = Area.Bounds;
        return c.X >= m.Left && c.X < m.Right && c.Y >= m.Bottom - EdgeDepth && c.Y < m.Bottom;
    }

    void UpdateAutoHide()
    {
        var (m, scale) = Area;
        var left = m.Left + (int)(ShelfLeft * scale);
        var zone = new RECT { Left = left, Right = left + (int)(Shelf.ActualWidth * _size * scale), Top = m.Bottom - (int)((Shelf.Height * _size + Gap) * scale), Bottom = m.Bottom };

        // Com zoom, os icones passam do topo da prateleira e ela anda para os lados.
        var hot = zone;
        if (_zoom > 0)
        {
            var shift = (int)(Slide.X * scale);
            hot.Left += shift;
            hot.Right += shift;
            hot.Top -= (int)((Overflow + 2) * scale);
        }
        var fullscreen = Fullscreen();
        var covered = Settings.Current.DockHiding switch
        {
            DockHiding.Always => true,
            DockHiding.Never => false,
            _ => _windows.Any(h => Native.IsWindowVisible(h) && !Native.IsIconic(h) && Intersects(Native.FrameOf(h), zone))
        };
        Native.GetCursorPos(out var c);
        var inZone = c.X >= hot.Left && c.X < hot.Right && c.Y >= hot.Top && c.Y < hot.Bottom;
        // Escondida, aparece com um toque em qualquer ponto da borda de baixo, como no Mac, e fica enquanto o mouse estiver
        // na altura dela. Nunca por cima de tela cheia.
        if (_tucked) _summoned = _touched || AtEdge();
        else if (c.Y < hot.Top || c.Y >= m.Bottom || c.X < m.Left || c.X >= m.Right) _summoned = false;
        var wanted = _tucked ? _summoned : inZone || _summoned;
        _touched = false;
        var withStart = IsMain && Settings.Current.ShowWithStart && (Launchpad.IsOpen || StartMenu.IsOpen);
        var tuck = covered && !wanted && !withStart && !_menuOpen && !PreviewOpen && _stack is null && _pressed is null;
        var now = Environment.TickCount64;
        tuck &= now >= _revealUntil; // uma janela esta voando para ca
        if (!tuck) _tuckSince = 0;
        else if (_tuckSince == 0) _tuckSince = now;
        tuck &= _tucked || now - _tuckSince >= Settings.Current.HideDelay;
        SetTucked(fullscreen && Settings.Current.HideInFullscreen && !withStart || tuck);
    }

    static bool Intersects(RECT a, RECT b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    void SetTucked(bool tucked)
    {
        if (tucked == _tucked) return;
        _tucked = tucked;
        _autoHide.Interval = TimeSpan.FromMilliseconds(tucked ? 15 : 60); // a vista, nao ha toque na borda para perder
        if (!tucked) Raise();
        SlideToRest();
    }

    /// <summary>Volta para a frente de tudo: outro app pode ter passado por cima enquanto ela estava escondida.</summary>
    void Raise()
    {
        const uint noSize = 0x1, noMove = 0x2;
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, noSize | noMove | Native.SWP_NOACTIVATE);
    }

    void SlideToRest()
    {
        Slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(_tucked ? TuckedY : 0, TimeSpan.FromMilliseconds(Settings.Current.SlideTime))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        Animate();
    }

    protected override void OnClosed(EventArgs e)
    {
        _autoHide.Stop();
        _previewTimer.Stop();
        _badges.Stop();
        CloseStack();
        Folders.Changed -= SyncFolders;
        if (IsMain)
        {
            StopGenie();
            WindowGenie.Stop();
        }
        else Dispatcher.BeginInvoke(_backdrop.Close); // depois desta, que e filha dela
        Settings.Changed -= ApplySettings;
        Theme.Changed -= PaintShelf;
        IconPack.Changed -= ReloadIcons;
        IconChoices.Changed -= ReloadIcons;
        _trash?.Stop();
        Release();
        _refresh.Stop();
        StopAnimating();
        foreach (var h in _hooks) Native.UnhookWinEvent(h);
        base.OnClosed(e);
    }
}
