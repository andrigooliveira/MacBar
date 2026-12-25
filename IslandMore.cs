using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace MacBar;

/// <summary>O que mais passa pela ilha: avisos rapidos, timer e microfone. Um aviso cobre o resto por instantes; sem musica, o timer ou o microfone fica no lugar dela.</summary>
public partial class TopBar
{
    enum Face { None, Music, Idle, Notice }

    const int Brief = 1700, Normal = 3500, Long = 8000;
    static readonly Brush Orange = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x0A)), Red = new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A));

    readonly IslandFace _idle = new(), _notice = new();
    readonly StackPanel _idleControls = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 0, 6, 0), Opacity = 0, IsHitTestVisible = false };
    readonly DispatcherTimer _noticeTimer = new();
    readonly TextBlock _pauseGlyph = Kit.Glyph("", 12);
    Face _face;
    MicUse.User? _mic;
    ImageSource? _micIcon;
    DeviceWatcher? _bluetooth;
    (double Level, bool Muted, string Device)? _volume;
    (int Percent, bool Charging)? _battery;
    bool _musicOn, _readingMic, _volumeAsked;
    long _callUntil; // recolhida, a barra desce para avisar que o tempo acabou

    void InitMore()
    {
        foreach (var face in new[] { _idle, _notice }) Faces.Children.Add(face);
        Button Control(TextBlock glyph, string name, Action click)
        {
            var b = new Button { Content = glyph, Padding = new(6, 0, 6, 0), Style = (Style)FindResource("BarButton") };
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            b.Click += (_, _) => click();
            return b;
        }
        _idleControls.Children.Add(Control(_pauseGlyph, Tr("Pausar ou continuar o timer"), Countdown.Toggle));
        _idleControls.Children.Add(Control(Kit.Glyph("\uE711", 11), Tr("Cancelar o timer"), Countdown.Cancel));
        _idle.Children.Add(_idleControls);
        _idle.Background = Brushes.Transparent;
        _idle.MouseLeftButtonDown += (s, e) => OnMedia(s, e);
        _noticeTimer.Tick += (_, _) => { _noticeTimer.Stop(); ShowIsland(); };
        Countdown.Changed += ShowIsland;
        Countdown.Rang += OnRang;
        AudioVolume.Heard += OnHeard;
    }

    void StopMore()
    {
        _noticeTimer.Stop();
        Countdown.Changed -= ShowIsland;
        Countdown.Rang -= OnRang;
        AudioVolume.Heard -= OnHeard;
        AudioVolume.Unwatch();
        WatchBluetooth(false);
    }

    bool HasPanel => _musicOn || Countdown.Active || _mic is not null;

    void ShowIsland()
    {
        var face = _noticeTimer.IsEnabled ? Face.Notice : _musicOn ? Face.Music : Countdown.Active || _mic is not null ? Face.Idle : Face.None;
        FillIdle();
        MicDot.Visibility = If(_mic is not null);
        SlotTime.Visibility = If(Countdown.Active);
        SlotTime.Text = Countdown.Text(Countdown.Remaining);
        SlotTime.Opacity = Countdown.Paused ? 0.5 : 1;

        var appears = face != Face.None && !_islandOn;
        _islandOn = face != Face.None;
        if (face != _face)
        {
            _face = face;
            if (face != Face.None) // sumindo, o conteudo vai junto com ela
            {
                MusicFace.IsHitTestVisible = face == Face.Music;
                Fade(MusicFace, face == Face.Music ? 1 : 0);
                _idle.Fade(face == Face.Idle);
                _notice.Fade(face == Face.Notice);
                if (appears || face != Face.Notice) FitTitle();
            }
        }
        Stage.Visibility = _islandOn && _fits ? Visibility.Visible : Visibility.Hidden; // sem recolher: a largura dela e a medida do espaco
        if (appears) Appear();
        RunBars();
    }

    void FillIdle()
    {
        if (Countdown.Active)
        {
            _idle.Show("\uE916", null, Countdown.Text(Countdown.Remaining), Island.Width < 160 ? "" : Countdown.Paused ? Tr("Pausado") : Countdown.Label, tint: Orange); // na ilha estreita so cabe o tempo
            _pauseGlyph.Text = Countdown.Paused ? "\uE768" : "\uE769";
        }
        else if (_mic is { } mic) _idle.Show("\uE720", _micIcon, mic.Name, "\uE720");
        _idle.SideAsGlyph(!Countdown.Active, Orange);
        OpenIdle(Island.IsMouseOver);
    }

    void OpenIdle(bool open)
    {
        open &= Countdown.Active;
        if (_idleControls.IsHitTestVisible == open) return;
        _idleControls.IsHitTestVisible = open;
        Fade(_idleControls, open ? 1 : 0);
        Fade(_idle.Side, open ? 0 : 1);
    }

    // ---- Avisos ----

    void Notify(int time, string glyph, string text, string side = "", double? level = null, Brush? tint = null)
    {
        if (!Settings.Current.IslandNotices || !Shown || InUse && _peeked is null) return; // um painel aberto ja mostra
        _notice.Show(glyph, null, text, side, level, tint);
        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromMilliseconds(time);
        _noticeTimer.Start();
        ShowIsland();
    }

    /// <summary>Uma tecla de volume segurada avisa dezenas de vezes por segundo: uma leitura por vez basta.</summary>
    void OnHeard()
    {
        if (_volumeAsked) return;
        _volumeAsked = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { _volumeAsked = false; UpdateVolume(); });
    }

    void NoticeVolume((double Level, bool Muted) v)
    {
        var now = (v.Level, v.Muted, AudioVolume.WatchedId);
        if (_volume is { } old && old.Device == now.WatchedId && (Math.Abs(old.Level - v.Level) > 0.004 || old.Muted != v.Muted))
            Notify(Brief, VolumeSlider.Icon(v.Level, v.Muted), "", v.Muted ? Tr("Mudo") : $"{Math.Round(v.Level * 100)}%", v.Muted ? 0 : v.Level);
        _volume = now;
    }

    void NoticeBattery((int Percent, bool Charging)? now)
    {
        if (_battery is { } old && now is { } b)
        {
            if (old.Charging != b.Charging) Notify(Normal, b.Charging ? "\uE945" : "\uE83F", b.Charging ? Tr("Carregando") : Tr("Na bateria"), $"{b.Percent}%", tint: b.Charging ? new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58)) : null);
            else if (!b.Charging && new[] { 20, 10, 5 }.Any(limit => old.Percent > limit && b.Percent <= limit)) Notify(Normal, "\uE851", Tr("Bateria fraca"), $"{b.Percent}%", tint: Red);
        }
        _battery = now;
    }

    void OnRang()
    {
        try
        {
            using var sound = new System.Media.SoundPlayer(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Media\Windows Notify Calendar.wav"));
            sound.Play();
        }
        catch (Exception e) when (e is System.IO.IOException or InvalidOperationException) { System.Media.SystemSounds.Exclamation.Play(); }
        if (Hides && !_concealed)
        {
            _callUntil = Environment.TickCount64 + Long;
            Reveal(true);
        }
        var text = !Countdown.Pomodoro ? Tr("O tempo acabou") : Countdown.Resting ? Tr("Hora da pausa") : Tr("Hora do foco");
        _notice.Show("\uE916", null, text, tint: Orange); // pedido por quem usa: vale mesmo com os avisos desligados
        _noticeTimer.Stop();
        _noticeTimer.Interval = TimeSpan.FromMilliseconds(Long);
        _noticeTimer.Start();
        ShowIsland();
    }

    /// <summary>Fones, caixas e controles. Teclado e mouse dormem e acordam o dia todo, entao ficam de fora.</summary>
    void WatchBluetooth(bool on)
    {
        if (on == (_bluetooth is not null)) return;
        if (!on)
        {
            try { _bluetooth!.Stop(); }
            catch (Exception e) when (e is InvalidOperationException or COMException) { }
            _bluetooth = null;
            return;
        }
        try
        {
            var names = new Dictionary<string, string>();
            var ready = false;
            var watcher = DeviceInformation.CreateWatcher(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
            watcher.EnumerationCompleted += (_, _) => ready = true;
            watcher.Added += (_, d) => { lock (names) names[d.Id] = d.Name; if (ready) Dispatcher.BeginInvoke(() => NoticeDevice(d.Name, true)); };
            watcher.Removed += (_, d) => { string? name; lock (names) names.Remove(d.Id, out name); if (name is not null) Dispatcher.BeginInvoke(() => NoticeDevice(name, false)); };
            watcher.Updated += (_, _) => { }; // sem isto o Windows nao manda os outros
            watcher.Start();
            _bluetooth = watcher;
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { } // sem Bluetooth
    }

    async void NoticeDevice(string name, bool connected)
    {
        if (connected) await Task.Delay(1200); // a bateria so aparece depois
        var device = (await PairedDevice.All()).FirstOrDefault(d => d.Name == name);
        if (device is null || !device.Entertains) return;
        Notify(Normal, device.Glyph, name, !connected ? Tr("Desconectado") : device.Battery is { } level ? $"{level}%" : Tr("Conectado"));
    }

    // ---- Microfone ----

    async void UpdateMic()
    {
        if (_readingMic) return;
        _readingMic = true;
        try
        {
            var user = Settings.Current.IslandMic ? await Task.Run(MicUse.Current) : null;
            if (user == _mic) return;
            _mic = null;
            if (user is not null) _micIcon = await AppIcons.Get(user.Key, user.Name);
            _mic = user;
            MicDot.ToolTip = user is null ? null : Tr("{0} está usando o microfone", user.Name);
            ShowIsland();
        }
        finally { _readingMic = false; }
    }

    // ---- Painel ----

    /// <summary>Tudo o que esta na ilha agora, um embaixo do outro.</summary>
    FrameworkElement IslandPanel()
    {
        var panel = new StackPanel { MinWidth = 278 };
        void Add(FrameworkElement part)
        {
            if (panel.Children.Count > 0) panel.Children.Add(Kit.Divider());
            panel.Children.Add(part);
        }
        if (_musicOn) Add(MediaPanel());
        if (Countdown.Active) Add(TimerPart());
        if (_mic is { } mic) Add(Kit.Line(Gapped(Kit.Picture(_micIcon, 28)), new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Kit.Text(mic.Name, bold: true), Kit.Text(Tr("Usando o microfone"), 11.5, dim: true) } }, new TextBlock { Text = "\uE720", FontFamily = new("Segoe Fluent Icons"), FontSize = 15, Foreground = Orange, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0, 6, 0) }));
        return panel;
    }

    static FrameworkElement Gapped(FrameworkElement item)
    {
        item.Margin = new(4, 2, 12, 2);
        return item;
    }

    static FrameworkElement TimerPart()
    {
        var label = Kit.Text("", 11.5, dim: true);
        var time = Kit.Text("", 22, bold: true);
        var glyph = Kit.Glyph("\uE916", 20);
        glyph.Foreground = Orange;
        (glyph.Width, glyph.TextAlignment, glyph.VerticalAlignment) = (28, TextAlignment.Center, VerticalAlignment.Center);
        var pause = Kit.Round("", Tr("Pausar ou continuar o timer"), Countdown.Toggle);
        var part = Kit.Line(Gapped(glyph), new StackPanel { Children = { label, time } }, pause, Kit.Round("\uE711", Tr("Cancelar o timer"), Countdown.Cancel));
        void Fill()
        {
            part.IsEnabled = Countdown.Active;
            part.Opacity = Countdown.Active ? 1 : 0.4;
            label.Text = Countdown.Paused ? Countdown.Label + " · " + Tr("Pausado") : Countdown.Label;
            time.Text = Countdown.Text(Countdown.Remaining);
            pause.Content = Countdown.Paused ? "\uE768" : "\uE769";
        }
        Fill();
        part.Loaded += (_, _) => Countdown.Changed += Fill;
        part.Unloaded += (_, _) => Countdown.Changed -= Fill;
        return part;
    }
}
