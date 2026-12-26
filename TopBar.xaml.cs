using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MacBar;

public partial class TopBar : Window
{
    const int HotkeyId = 1, SearchHotkeyId = 2, MissionHotkeyId = 3;
    static readonly string ExplorerKey = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    readonly TaskbarController _taskbar;
    readonly NowPlaying _media = new();
    readonly int _callback = Native.RegisterWindowMessageW("MacBar.AppBar");
    readonly int _taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly DispatcherTimer _trayTimer = new() { Interval = TimeSpan.FromSeconds(6) };
    readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromSeconds(20) }; // a primeira vez espera o Windows assentar
    readonly DispatcherTimer _fullscreenTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly Native.WinEventProc _onForeground; // referencia viva: o Windows chama este delegate
    readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    IntPtr _hwnd, _hook, _active;
    RECT _slot;
    RECT? _strip; // faixa de menus do app junto com a barra
    string _activeKey = ExplorerKey;
    Track? _track;
    Flyout? _flyout;
    Spotlight? _spotlight;
    string? _searchHotkey, _missionHotkey;
    bool _readingMedia, _concealed, _reserved;
    IntPtr _app; // app com faixa de menus em uso
    bool _refused; // ele nao aceitou subir
    int _relayouts;
    long _reservedAt, _waitingSince, _coveredSince;
    int _seconds;
    int BarLeft => _strip is { } s ? s.Right + (int)(12 * Native.PrimaryMonitor().Scale) : _slot.Left;

    public TopBar(TaskbarController taskbar)
    {
        InitializeComponent();
        Lang.Apply(this);
        _taskbar = taskbar;
        _onForeground = (_, _, h, _, _, _, _) => { UpdateActive(h); UpdateMode(); };
        _tick.Tick += (_, _) => { UpdateStatus(); TrayHost.Prune(); };
        _trayTimer.Tick += (_, _) => EndTrayPeek();
        _updateTimer.Tick += (_, _) => CheckUpdate();
        _fullscreenTimer.Tick += (_, _) => UpdateMode();
        _edgeTimer.Tick += (_, _) => WatchTop();
        InitIsland();
        InitHover();
        InitMore();
        InitTray();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        Native.MakeShellWindow(_hwnd);
        Blur.Attach(this, rounded: false);
        Theme.Changed += PaintBar;
        HwndSource.FromHwnd(_hwnd)!.AddHook(WndProc);
        const uint alt = 1, ctrl = 2, noRepeat = 0x4000;
        Native.RegisterHotKey(_hwnd, HotkeyId, alt | ctrl | noRepeat, 'B');
        _ = Finder.LoadApps(); // para a primeira busca ja abrir pronta
        if (Hides) Place(); else Register();
        _hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, _onForeground, 0, 0, 0);
        Settings.Changed += ApplySettings;
        AudioVolume.Changed += UpdateVolume;
        ApplySettings();
        _fullscreenTimer.Start();
        SetActive(IntPtr.Zero, ExplorerKey);
        UpdateActive(Native.GetForegroundWindow());
        UpdateStatus();
        _tick.Start();
        Updater.Found += () => UpdateButton.Visibility = Visibility.Visible;
        _updateTimer.Start();
    }

    async void CheckUpdate()
    {
        _updateTimer.Interval = TimeSpan.FromHours(24);
        _ = Task.Run(Updater.CleanUp);
        if (!Settings.Current.CheckUpdates) return;
        try { await Updater.Check(); }
        catch (Exception e) when (Updater.IsExpected(e)) { _updateTimer.Interval = TimeSpan.FromHours(1); } // sem internet: tenta mais cedo
    }

    void OnUpdate(object s, RoutedEventArgs e)
    {
        if (Updater.Available is { } release) Toggle(UpdateButton, () => new UpdatePanel(release), Tr("Atualização"));
    }

    // ---- Faixa reservada no topo ----

    /// <summary>Janelas maximizadas comecam abaixo da barra.</summary>
    void Register()
    {
        var d = APPBARDATA.For(_hwnd);
        d.uCallbackMessage = (uint)_callback;
        Native.SHAppBarMessage(Native.ABM_NEW, ref d);
        _reserved = true;
        _reservedAt = Environment.TickCount64;
        Place();
    }

    void Place()
    {
        var (m, scale) = Native.PrimaryMonitor();
        var height = (int)Math.Round(Settings.Current.BarHeight * scale);
        var d = APPBARDATA.For(_hwnd);
        d.uEdge = Native.ABE_TOP;
        d.rc = new RECT { Left = m.Left, Top = m.Top, Right = m.Right, Bottom = m.Top + height };
        if (_reserved)
        {
            Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref d);
            d.rc.Bottom = d.rc.Top + height;
            Native.SHAppBarMessage(Native.ABM_SETPOS, ref d);
        }
        _slot = d.rc;
        MoveBar();
    }

    IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == _taskbarCreated && w != TrayHost.OwnAnnouncement) // o Explorer reiniciou e esqueceu tudo
        {
            if (_taskbar.Hidden) _taskbar.Hide();
            if (_reserved) Register();
        }
        else if (msg == _callback && (int)w == Native.ABN_POSCHANGED) Place();
        else if (msg is Native.WM_DISPLAYCHANGE or Native.WM_DPICHANGED) Dispatcher.BeginInvoke(Place);
        else if (msg == Native.WM_HOTKEY && (int)w == HotkeyId) ToggleTaskbar();
        else if (msg == Native.WM_HOTKEY && (int)w == SearchHotkeyId) ToggleSearch();
        else if (msg == Native.WM_HOTKEY && (int)w == MissionHotkeyId) MissionControl.Toggle();
        else if (msg == Native.WM_MOUSEACTIVATE) { handled = true; return Native.MA_NOACTIVATE; }
        return IntPtr.Zero;
    }

    /// <summary>Decide entre barra normal, barra junta com os menus do app e barra escondida.</summary>
    void UpdateMode()
    {
        if (UpdateStrip()) return; // as janelas ainda estao se ajustando: decide na proxima passada
        // Logo apos reservar o espaco, uma janela maximizada ainda ocupa a tela toda por um instante.
        var merged = !_reserved && !Hides;
        var settling = merged || Environment.TickCount64 - _reservedAt < 1000;
        var conceal = Settings.Current.HideInFullscreen && !settling && Native.FullscreenOnPrimary();
        if (conceal == _concealed) return;
        _concealed = conceal;
        if (conceal) _flyout?.CloseOnce();
        if (conceal && Hides) { _wanted = false; _reveal = 0; if (_sliding) StopSliding(); }
        if (conceal) Native.ShowWindow(_hwnd, Native.SW_HIDE); else Place();
    }

    /// <summary>Junta ou separa a barra da faixa de menus do app em uso. true se o espaco reservado mudou.</summary>
    bool UpdateStrip()
    {
        var now = Environment.TickCount64;
        var app = Settings.Current.MergeAppMenus ? MenuStrip.Front() : IntPtr.Zero;
        if (app != _app)
        {
            _app = app;
            _refused = false;
            _relayouts = 0;
            _waitingSince = _coveredSince = 0;
        }
        var merge = app != IntPtr.Zero && !_refused;
        var strip = merge && !_reserved ? MenuStrip.AtTop(app) : null;

        // Maximizado e com o espaco solto, mas nao subiu: volta ao normal enquanto ele estiver em uso.
        if (!merge || _reserved || strip.HasValue || !Native.IsZoomed(app)) _waitingSince = 0;
        else if (_waitingSince == 0) _waitingSince = now;
        else if (now - _waitingSince > 3000) { _refused = true; merge = false; }

        if (!strip.HasValue || !MenuStrip.Covered(app)) _coveredSince = 0;
        else if (_coveredSince == 0) _coveredSince = now;
        else if (now - _coveredSince > 500 && _relayouts < 2 && MenuStrip.Relayout(app)) { _relayouts++; _coveredSince = 0; }

        if (!Nullable.Equals(strip, _strip))
        {
            var repaint = strip.HasValue != _strip.HasValue;
            _strip = strip;
            if (repaint) PaintBar();
            MoveBar();
        }
        var reserve = !merge && !Hides; // recolhida, ela passa por cima das janelas
        if (reserve == _reserved) return false;
        if (reserve) Register(); else { Release(); Place(); }
        return true;
    }

    void Release()
    {
        _reserved = false;
        var d = APPBARDATA.For(_hwnd);
        Native.SHAppBarMessage(Native.ABM_REMOVE, ref d);
    }

    void MoveBar()
    {
        const uint showWindow = 0x40;
        var r = _slot;
        if (_strip is { } s)
        {
            var scale = Native.PrimaryMonitor().Scale;
            r.Left = BarLeft;
            r.Right -= (int)(140 * scale); // minimizar, restaurar e fechar do app
            r.Bottom = s.Bottom;
        }
        Row.Height = (r.Height / Native.PrimaryMonitor().Scale - BorderThickness.Bottom) / _size;
        ShapeIsland();
        RunBars();
        if (!Shown) { Native.ShowWindow(_hwnd, Native.SW_HIDE); return; }
        var ease = 1 - Math.Pow(1 - _reveal, 3);
        var height = Math.Max(1, (int)Math.Round(r.Height * ease));
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, r.Left, r.Top, r.Width, height, Native.SWP_NOACTIVATE | showWindow);
    }

    void ApplySettings()
    {
        var s = Settings.Current;
        ApplyLook();
        TrayButton.Visibility = If(s.ShowTray);
        ApplyTray();
        SearchButton.Visibility = If(s.ShowSearch);
        if (_searchHotkey != s.SearchHotkey)
        {
            _searchHotkey = s.SearchHotkey;
            Native.UnregisterHotKey(_hwnd, SearchHotkeyId);
            Hotkey.Parse(_searchHotkey).Register(_hwnd, SearchHotkeyId);
        }
        if (_missionHotkey != s.MissionHotkey)
        {
            _missionHotkey = s.MissionHotkey;
            Native.UnregisterHotKey(_hwnd, MissionHotkeyId);
            Hotkey.Parse(_missionHotkey).Register(_hwnd, MissionHotkeyId);
        }
        ApplyHiding();
        BluetoothButton.Visibility = If(s.ShowBluetooth);
        ControlButton.Visibility = If(s.ShowControlCenter);
        FitTitle();
        ShowTrack();
        WatchBluetooth(s.IslandNotices);
        BatteryButton.Visibility = If(s.BarBattery && SystemStatus.Battery() is not null);
        UpdateVolume();
        UpdateClock();
    }

    static string ClockFormat
    {
        get
        {
            var s = Settings.Current;
            var date = s.BarDate switch { BarDate.Full => Tr("ddd d 'de' MMM") + "  ", BarDate.Short => Tr("dd/MM") + "  ", _ => "" };
            return date + (s.Clock12 ? "h:mm" : "HH:mm") + (s.ShowSeconds ? ":ss" : "") + (s.Clock12 ? DateTime.Now.Hour < 12 ? "' AM'" : "' PM'" : ""); // nem toda lingua tem AM e PM
        }
    }

    void UpdateClock() =>
        Clock.Text = DateTime.Now.ToString(ClockFormat, Lang.Culture);

    // ---- App ativo ----

    void UpdateActive(IntPtr h)
    {
        if (h == IntPtr.Zero || Native.IsOwn(h)) return;
        if (Native.ClassOf(h) is "Progman" or "WorkerW") SetActive(IntPtr.Zero, ExplorerKey); // area de trabalho
        else if (Native.IsAppWindow(h) && DockItem.KeyOf(h) is { Length: > 0 } key) SetActive(h, key);
    }

    void SetActive(IntPtr h, string key)
    {
        _active = h;
        _activeKey = key;
        if (!_names.TryGetValue(key, out var name)) _names[key] = name = DockItem.NameOf(key);
        AppName.Text = FileManager.NameOf(h, key, name);
    }

    List<IntPtr> ActiveWindows()
    {
        var list = new List<IntPtr>();
        Native.EnumWindows((h, _) =>
        {
            if (Native.IsAppWindow(h) && DockItem.KeyOf(h).Equals(_activeKey, StringComparison.OrdinalIgnoreCase)
                && FileManager.NameOf(h, _activeKey, "") == FileManager.NameOf(_active, _activeKey, "")) list.Add(h); // o menu do MacFiles nao mexe nas do Explorer
            return true;
        }, IntPtr.Zero);
        return list;
    }

    // ---- Indicadores ----

    void UpdateStatus()
    {
        UpdateClock();
        AudioVolume.Watch();
        UpdateVolume();
        if (_seconds++ % 3 != 0) return; // rede, bateria e midia mudam devagar

        var net = SystemStatus.Network();
        NetworkIcon.Text = net.Kind == NetworkKind.Ethernet ? "\uE839" : net.Bars switch { 1 => "\uE872", 2 => "\uE873", 3 => "\uE874", _ => "\uE701" };
        NetworkIcon.Opacity = net.Kind == NetworkKind.None ? 0.35 : 1;

        var battery = SystemStatus.Battery();
        NoticeBattery(battery);
        BatteryButton.Visibility = If(battery is not null && Settings.Current.BarBattery);
        if (battery is { } b)
        {
            BatteryText.Text = $"{b.Percent}%";
            BatteryFill.Width = 19 * b.Percent / 100.0;
            BatteryFill.Background = b is { Percent: <= 20, Charging: false } ? Brushes.OrangeRed : (Brush)Row.FindResource("Fg");
            BatteryBolt.Visibility = b.Charging ? Visibility.Visible : Visibility.Collapsed;
        }
        UpdateMedia();
        UpdateMic();
    }

    void UpdateVolume()
    {
        var v = AudioVolume.Get();
        VolumeButton.Visibility = If(v is not null && Settings.Current.BarVolume);
        if (v is not { } x) return;
        VolumeIcon.Text = VolumeSlider.Icon(x.Level, x.Muted);
        NoticeVolume(x);
    }

    async void UpdateMedia()
    {
        if (_readingMedia) return;
        _readingMedia = true;
        try { _track = await _media.Get(); }
        finally { _readingMedia = false; }
        ShowTrack();
    }

    void OnMediaPrevious(object s, RoutedEventArgs e) => SendMedia(_media.Previous);
    void OnMediaNext(object s, RoutedEventArgs e) => SendMedia(_media.Next);

    void OnMediaPlay(object s, RoutedEventArgs e)
    {
        MediaIcon.Text = _track?.Playing == true ? "\uE768" : "\uE769"; // responde na hora; a leitura seguinte confirma
        SendMedia(_media.PlayPause);
    }

    async void SendMedia(Func<Task> action)
    {
        await action();
        await Task.Delay(400); // o player leva um instante para publicar a mudanca
        UpdateMedia();
    }

    // ---- Menus da esquerda ----

    void DropMenu(Button from, ContextMenu menu)
    {
        menu.PlaceBelow(from);
        from.Tag = "open";
        menu.Closed += (_, _) => from.Tag = null;
        menu.Open(this);
    }

    void OnSystemMenu(object s, RoutedEventArgs e)
    {
        var m = new ContextMenu();
        m.Add("info", Tr("Sobre Este PC"), () => Ui.Run("ms-settings:about"));
        m.AddSeparator();
        m.Add("gear", Tr("Configurações do Sistema…"), () => Ui.Run("ms-settings:"));
        m.Add("brush", Tr("Ajustes do MacBar…"), SettingsWindow.Open);
        m.Add("keyboard", Tr("Atalhos…"), SettingsWindow.OpenKeys);
        m.Add("store", Tr("Loja de Aplicativos…"), () => Ui.Run("ms-windows-store:"));
        m.AddSeparator();
        m.Add("tasks", Tr("Forçar Encerrar…"), () => Ui.Run(Lean.Tool("taskmgr.exe")));
        m.AddSeparator();
        m.Add("moon", Tr("Repouso"), SystemStatus.Sleep);
        m.Add("restart", Tr("Reiniciar…"), () => Confirm(Tr("Reiniciar o computador agora?"), "/r /t 0"));
        m.Add("power", Tr("Desligar…"), () => Confirm(Tr("Desligar o computador agora?"), "/s /t 0"));
        m.AddSeparator();
        m.Add("lock", Tr("Bloquear Tela"), () => SystemStatus.LockWorkStation(), "Win+L");
        m.Add("signout", Tr("Finalizar Sessão…"), () => Confirm(Tr("Finalizar a sessão agora?"), "/l"));
        m.AddSeparator();
        m.Add("dock", _taskbar.Hidden ? Tr("Mostrar Barra do Windows") : Tr("Esconder Barra do Windows"), ToggleTaskbar, "Ctrl+Alt+B");
        m.Add("close", Tr("Sair do MacBar"), () => Application.Current.Shutdown());
        DropMenu(SystemButton, m);
    }

    internal static void Confirm(string question, string shutdownArgs)
    {
        var text = question + "\n" + Tr("O que não estiver salvo pode ser perdido.");
        if (MessageBox.Show(text, "MacBar", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            Ui.Run(Lean.Tool("shutdown.exe"), shutdownArgs);
    }

    void OnApp(object s, RoutedEventArgs e)
    {
        var windows = ActiveWindows();
        var m = new ContextMenu();
        m.Add("newwindow", Tr("Nova Janela"), new DockItem(_activeKey).Launch);
        m.AddSeparator();
        m.Add("hide", Tr("Ocultar {0}", AppName.Text), () => windows.ForEach(WindowGenie.MinimizeWindow)).IsEnabled = windows.Count > 0;
        m.AddSeparator();
        m.Add("close", Tr("Encerrar {0}", AppName.Text), () => windows.ForEach(Close)).IsEnabled = windows.Count > 0;
        DropMenu(AppButton, m);
    }

    void OnWindow(object s, RoutedEventArgs e)
    {
        var h = _active;
        var m = new ContextMenu();
        m.Add("minimize", Tr("Minimizar"), () => WindowGenie.MinimizeWindow(h)).IsEnabled = h != IntPtr.Zero;
        m.Add("zoom", Tr("Zoom"), () => Native.ShowWindowAsync(h, Native.IsZoomed(h) ? Native.SW_RESTORE : Native.SW_MAXIMIZE)).IsEnabled = h != IntPtr.Zero;
        m.Add("close", Tr("Fechar"), () => Close(h)).IsEnabled = h != IntPtr.Zero;
        var windows = ActiveWindows();
        if (windows.Count > 0) m.AddSeparator();
        foreach (var w in windows) m.Add("window", Native.TitleOf(w), () => Native.Focus(w));
        DropMenu(WindowButton, m);
    }

    static void Close(IntPtr h) => Native.PostMessageW(h, Native.WM_CLOSE, 0, 0);

    // ---- Icones da direita ----

    void OnClock(object s, RoutedEventArgs e) => Toggle(ClockButton, () => new NotificationsPanel(), Tr("Notificações"));
    void OnControlCenter(object s, RoutedEventArgs e) => Toggle(ControlButton, () => new ControlPanel(_media), Tr("Central de ações"));
    void OnNetwork(object s, RoutedEventArgs e) => Toggle(NetworkButton, () => new WifiPanel(), "Wi-Fi");
    void OnBluetooth(object s, RoutedEventArgs e) => Toggle(BluetoothButton, () => new BluetoothPanel(), Tr("Bluetooth"));
    void OnVolume(object s, RoutedEventArgs e) => Toggle(VolumeButton, () => new SoundPanel(), Tr("Som"));
    void OnSearch(object s, RoutedEventArgs e) => ToggleSearch();

    void ToggleSearch()
    {
        _flyout?.CloseOnce();
        if (_spotlight is { } open) { open.CloseOnce(); return; }
        var window = _spotlight = new Spotlight();
        SearchButton.Tag = "open";
        window.Closed += (_, _) => { _spotlight = null; SearchButton.Tag = null; };
        window.Show();
    }

    void OnBattery(object s, RoutedEventArgs e)
    {
        var m = new ContextMenu();
        if (SystemStatus.Battery() is { } b) m.Add("battery", b.Charging ? Tr("{0}%, na tomada", b.Percent) : Tr("{0}%, na bateria", b.Percent), () => { }).IsEnabled = false;
        m.AddSeparator();
        m.Add("gear", Tr("Ajustes de Bateria…"), () => Ui.Run("ms-settings:powersleep"));
        DropMenu(BatteryButton, m);
    }

    void OnVolumeWheel(object s, MouseWheelEventArgs e)
    {
        if (AudioVolume.Get() is { } v) AudioVolume.Set(v.Level + Math.Sign(e.Delta) * 0.02);
    }

    /// <summary>Abre o painel, ou fecha se ele ja estiver aberto.</summary>
    void Toggle(Button from, Func<FrameworkElement> content, string title, FrameworkElement? under = null)
    {
        var wasOpen = (string?)from.Tag == "open";
        _flyout?.CloseOnce();
        _flyout = null;
        if (wasOpen) return;
        var f = _flyout = new Flyout(from, content(), title, under);
        f.Show();
        f.Activate();
    }

    Button RoundButton(string glyph, string name)
    {
        var b = new Button { Content = glyph, Style = (Style)FindResource("RoundButton") };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        return b;
    }

    FrameworkElement MediaPanel()
    {
        var cover = new Border { Width = 56, Height = 56, CornerRadius = new(8), Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), Margin = new(0, 0, 12, 0) };
        var source = new Image { Width = 22, Height = 22, Source = SourceIcon.Source, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 6, -5) };
        RenderOptions.SetBitmapScalingMode(source, BitmapScalingMode.HighQuality);
        var title = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var artist = Kit.Text("", 11.5, dim: true);
        var text = new StackPanel { Width = 210, VerticalAlignment = VerticalAlignment.Center, Children = { title, artist } };
        Button prev = RoundButton("\uE892", Tr("Anterior")), play = RoundButton("\uE768", Tr("Tocar ou pausar")), next = RoundButton("\uE893", Tr("Próxima"));

        var progress = new MediaProgress(_media);
        async void Fill(bool withCover)
        {
            progress.Sync();
            if (await _media.Get() is { } t)
            {
                withCover |= title.Text != t.Title;
                title.Text = t.Title;
                source.Source = SourceIcon.Source;
                artist.Text = t.Artist;
                play.Content = t.Playing ? "\uE769" : "\uE768";
            }
            if (withCover && await _media.Cover() is { } img) cover.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
        }
        async void Send(Func<Task> action, bool newTrack)
        {
            await action();
            await Task.Delay(400); // o player leva um instante para publicar a mudanca
            Fill(newTrack);
            UpdateMedia();
        }
        prev.Click += (_, _) => Send(_media.Previous, true);
        play.Click += (_, _) => Send(_media.PlayPause, false);
        next.Click += (_, _) => Send(_media.Next, true);
        Fill(true);
        void Follow() => Dispatcher.BeginInvoke(() => Fill(false)); // a musica tambem muda pela ilha ou pelo proprio player

        // A capa e o nome abrem o programa.
        var head = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = Tr("Abrir o programa"), Children = { new Grid { Children = { cover, source } }, text } };
        head.MouseLeftButtonUp += (_, _) => Kit.Leave(head, OpenPlayer);
        var panel = new StackPanel
        {
            Children =
            {
                head,
                progress,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 8, 0, 0), Children = { prev, play, next } }
            }
        };
        panel.Loaded += (_, _) => _media.Changed += Follow;
        panel.Unloaded += (_, _) => _media.Changed -= Follow;
        return panel;
    }

    // ---- Barra do Windows ----

    void ToggleTaskbar()
    {
        _trayTimer.Stop();
        TrayButton.Tag = null;
        if (_taskbar.Hidden) _taskbar.Restore(); else _taskbar.Hide();
    }

    /// <summary>Mostra a barra original por um instante, para usar os icones da bandeja.</summary>
    void PeekTaskbar()
    {
        if (!_taskbar.Hidden) return;
        _taskbar.Restore();
        TrayButton.Tag = "open";
        Ui.WinKey('B'); // foca a bandeja e faz a barra deslizar para dentro da tela
        _trayTimer.Start();
    }

    void EndTrayPeek()
    {
        var (m, scale) = Native.PrimaryMonitor();
        Native.GetCursorPos(out var c);
        // Ainda em uso: mouse sobre a barra, ou um menu/painel da bandeja aberto.
        var overBar = c.X >= m.Left && c.X < m.Right && c.Y < m.Bottom && c.Y > m.Bottom - 60 * scale;
        if (overBar || Native.ClassOf(Native.GetForegroundWindow()) is "#32768" or "TopLevelWindowForOverflowXamlIsland") return;
        _trayTimer.Stop();
        TrayButton.Tag = null;
        _taskbar.Hide();
    }

    protected override void OnClosed(EventArgs e)
    {
        _fullscreenTimer.Stop();
        _edgeTimer.Stop();
        StopSliding();
        _tick.Stop();
        _beatTimer.Stop();
        _hoverTimer.Stop();
        DropMeter();
        StopMore();
        TrayHost.Stop();
        Settings.Changed -= ApplySettings;
        AudioVolume.Changed -= UpdateVolume;
        Theme.Changed -= PaintBar;
        Native.UnhookWinEvent(_hook);
        _updateTimer.Stop();
        Native.UnregisterHotKey(_hwnd, HotkeyId);
        Native.UnregisterHotKey(_hwnd, SearchHotkeyId);
        Native.UnregisterHotKey(_hwnd, MissionHotkeyId);
        if (_reserved) Release();
        base.OnClosed(e);
    }
}
