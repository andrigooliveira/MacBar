using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.Devices.Radios;

namespace MacBar;

/// <summary>Circulo que liga e desliga, com nome e estado ao lado. Clicar no nome abre os detalhes, como no macOS.</summary>
public sealed class Toggle : DockPanel
{
    readonly Button _circle;
    readonly TextBlock _status = Kit.Text("", 11, dim: true);

    public Toggle(string glyph, string name, Action click, Action? details = null)
    {
        Margin = new(0, 5, 0, 5);
        _circle = Kit.Circle(glyph, false, name, click, 30);
        var texts = Kit.Row(new StackPanel { Children = { Kit.Text(name, 12.5, bold: true), _status } }, Tr("{0}: detalhes", name), details ?? click);
        texts.Margin = new(2, -5, -4, -5);
        SetDock(_circle, System.Windows.Controls.Dock.Left);
        Children.Add(_circle);
        Children.Add(texts);
    }

    public bool On { get; private set; }

    public void Set(bool on, string? status = null)
    {
        On = on;
        _status.Text = status ?? (on ? Tr("Ligado") : Tr("Desligado"));
        Kit.Light(_circle, on);
    }

    public void Allow(bool available)
    {
        IsEnabled = available;
        Opacity = available ? 1 : 0.4;
    }
}

/// <summary>Central de acoes, no desenho da Central de Controle do macOS.</summary>
public sealed class ControlPanel : StackPanel
{
    const double Gap = 10;

    readonly NowPlaying _media;
    readonly Toggle _wifi, _bluetooth, _airplane;
    readonly VolumeSlider _volume = VolumeSlider.Master();
    readonly TextBlock _battery = Kit.Text("", 12, dim: true), _title = Kit.Text("", 12.5, bold: true), _artist = Kit.Text("", 11, dim: true);
    readonly Border _cover = new() { Width = 40, Height = 40, CornerRadius = new(8) }, _player;
    readonly Button _play, _captions, _saver;
    readonly Grid _scenes = new() { Margin = new(0, Gap, 0, 0) };
    DateTime _scenesOf;
    string? _coverOf;
    bool _reading, _changing;

    public ControlPanel(NowPlaying media)
    {
        _media = media;
        Width = 296;
        void Page(string page) => Kit.Open(this, "ms-settings:" + page);

        _wifi = new("\uE701", "Wi-Fi", () => Change(_wifi!, on => Radios.Set(RadioKind.WiFi, on)), () => Kit.Go(this, new WifiPanel(back: true)));
        _bluetooth = new("\uE702", Tr("Bluetooth"), () => Change(_bluetooth!, on => Radios.Set(RadioKind.Bluetooth, on)), () => Kit.Go(this, new BluetoothPanel(back: true)));
        _airplane = new("\uE709", Tr("Modo avião"), () => Change(_airplane!, Radios.SetAirplane));
        var radios = Kit.Card(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _wifi, _bluetooth, _airplane } });
        var access = Kit.Text(Tr("Acessibilidade"), 12.5, bold: true);
        access.Margin = new(8, 0, 0, 0);
        var side = new Grid();
        side.RowDefinitions.Add(new());
        side.RowDefinitions.Add(new() { Height = new(Gap) });
        side.RowDefinitions.Add(new());
        side.Children.Add(Kit.CardButton(Kit.Line(Disc("\uE776"), access), Tr("Acessibilidade"), () => Page("easeofaccess")));
        var small = Columns(
            Kit.CardButton(Tall(Kit.Glyph("\uEBC6", 18), Tr("Projetar"), 10), Tr("Projetar"), () => Kit.Leave(this, () => Ui.WinKey('P'))),
            Kit.CardButton(Tall(Kit.Glyph("\uEC15", 18), Tr("Transmitir"), 10), Tr("Transmitir"), () => Kit.Leave(this, () => Ui.WinKey('K'))));
        Grid.SetRow(small, 2);
        side.Children.Add(small);
        var top = Columns(radios, side);
        top.Height = 142;
        Children.Add(top);

        _captions = Disc("\uED1E");
        _saver = Disc("\uEC0A");
        Block(Columns(
            Kit.CardButton(Tall(Disc("\uF08C"), Tr("Luz noturna"), 11), Tr("Luz noturna"), () => Page("nightlight")),
            Kit.CardButton(Tall(_captions, Tr("Legendas"), 11), Tr("Legendas ao vivo"), ToggleCaptions),
            Kit.CardButton(Tall(_saver, Tr("Economia"), 11), Tr("Economia de energia"), () => Page("powersleep")))).Height = 78;

        Children.Add(_scenes);
        PaintScenes();

        var sound = Kit.Text(Tr("Som"), 12.5, bold: true);
        sound.Margin = new(1, 0, 0, 7);
        var mixer = Kit.Circle("\uE9E9", false, Tr("Saída e programas"), () => Kit.Go(this, new SoundPanel(back: true)));
        mixer.Margin = new(8, 0, 0, 0);
        Block(Kit.Card(new StackPanel { Children = { sound, Kit.Line(null, _volume, mixer) } }));

        _cover.SetResourceReference(Border.BackgroundProperty, "CircleBrush");
        _play = Kit.Round("\uE768", Tr("Tocar ou pausar"), () => Send(_media.PlayPause), 30);
        var next = Kit.Round("\uE893", Tr("Próxima"), () => Send(_media.Next), 30);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 4, 0), Children = { _title, _artist } };
        _player = Kit.Card(Kit.Line(_cover, texts, _play, next));
        _player.Visibility = Visibility.Collapsed;
        Block(_player);

        var footer = Kit.Line(null, _battery, Kit.Plain(Tr("Ajustes do Sistema…"), () => Page("")));
        footer.Margin = new(4, Gap, 0, 0);
        Children.Add(footer);
        Kit.Every(this, 2, Refresh);
        Kit.Every(this, 0.5, _volume.Sync);
    }

    FrameworkElement Block(FrameworkElement block)
    {
        block.Margin = new(0, Gap, 0, 0);
        Children.Add(block);
        return block;
    }

    /// <summary>Os cenarios de telas do MacTV, para quem o usa. O em uso fica em azul.</summary>
    void PaintScenes()
    {
        var stamp = ScreenScenes.Stamp;
        if (stamp == _scenesOf) return;
        _scenesOf = stamp;
        _scenes.Children.Clear();
        _scenes.RowDefinitions.Clear();
        var (all, now) = Settings.Current.ShowScenes ? ScreenScenes.Read() : ([], 0);
        _scenes.Visibility = all.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var wide = all.Count is 5 or 6 ? 3 : 4;
        foreach (var (row, line) in all.Chunk(wide).Index())
        {
            var cells = Columns([.. line.Select(s => Card(s, s.Id == now)), .. Enumerable.Repeat(0, all.Count > wide ? wide - line.Length : 0).Select(_ => new Border())]);
            cells.Margin = new(0, row == 0 ? 0 : Gap, 0, 0);
            cells.Height = 78;
            _scenes.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Grid.SetRow(cells, row);
            _scenes.Children.Add(cells);
        }

        UIElement Card(Scene scene, bool on)
        {
            var card = Kit.CardButton(Tall(ScreenScenes.Tile(scene, 30), scene.Name, 11), Tr("Telas: {0}", scene.Name), () => Kit.Leave(this, () => ScreenScenes.Use(scene.Id)));
            card.ToolTip = scene.Name;
            if (!on) return card;
            card.Resources["CardBrush"] = card.Resources["HoverBrush"] = Application.Current.Resources["Accent"];
            card.Foreground = Brushes.White;
            return card;
        }
    }

    /// <summary>Colunas iguais com o vao padrao entre elas.</summary>
    static Grid Columns(params UIElement[] cells)
    {
        var grid = new Grid();
        for (var i = 0; i < cells.Length; i++)
        {
            if (i > 0) grid.ColumnDefinitions.Add(new() { Width = new(Gap) });
            grid.ColumnDefinitions.Add(new());
            Grid.SetColumn(cells[i], i * 2);
            grid.Children.Add(cells[i]);
        }
        return grid;
    }

    /// <summary>Circulo que so mostra o estado; quem recebe o clique e o cartao.</summary>
    static Button Disc(string glyph)
    {
        var b = Kit.Circle(glyph, false, "", () => { }, 30);
        b.IsHitTestVisible = false;
        return b;
    }

    static StackPanel Tall(UIElement icon, string text, double size)
    {
        var label = Kit.Text(text, size);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Margin = new(-6, 5, -6, 0);
        return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { icon, label } };
    }

    /// <summary>Muda na hora e depois confere com o Windows.</summary>
    async void Change(Toggle toggle, Func<bool, Task> set)
    {
        if (_changing) return;
        _changing = true;
        try
        {
            var on = !toggle.On;
            toggle.Set(on);
            await set(on);
            await Task.Delay(600);
        }
        finally { _changing = false; }
        Refresh();
    }

    async void Send(Func<Task> action)
    {
        await action();
        await Task.Delay(400); // o player leva um instante para publicar a mudanca
        ShowTrack();
    }

    async void ShowTrack()
    {
        var track = await _media.Get();
        _player.Visibility = track is null ? Visibility.Collapsed : Visibility.Visible;
        if (track is null) return;
        _title.Text = track.Title;
        _artist.Text = track.Artist;
        _play.Content = track.Playing ? "\uE769" : "\uE768";
        if (_coverOf == track.Title) return;
        _coverOf = track.Title;
        if (await _media.Cover() is { } image) _cover.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        else _cover.SetResourceReference(Border.BackgroundProperty, "CircleBrush");
    }

    async void Refresh()
    {
        if (_reading || _changing) return;
        _reading = true;
        try
        {
            PaintScenes();
            ShowTrack();
            _battery.Text = SystemStatus.Battery() is not { } b ? "" : b.Charging ? Tr("{0}%, na tomada", b.Percent) : Tr("{0}%, na bateria", b.Percent);
            Kit.Light(_saver, SystemStatus.EnergySaver());
            var captions = Captions();
            Kit.Light(_captions, captions.Length > 0);
            foreach (var p in captions) p.Dispose();

            var (wifi, bluetooth, airplane) = await Radios.Read();
            var device = bluetooth == true ? await Radios.BluetoothDevice() : null;
            if (_changing) return; // o usuario mexeu enquanto lia
            var net = SystemStatus.Network();
            _wifi.Allow(wifi is not null);
            _bluetooth.Allow(bluetooth is not null);
            _airplane.Allow(airplane is not null);
            _wifi.Set(wifi == true, wifi == true && net.Kind == NetworkKind.Wifi ? net.Name : null);
            _bluetooth.Set(bluetooth == true, device);
            _airplane.Set(airplane == true);
        }
        finally { _reading = false; }
    }

    static Process[] Captions() => Process.GetProcessesByName("LiveCaptions");

    void ToggleCaptions()
    {
        var running = Captions();
        if (running.Length == 0) { Kit.Open(this, "LiveCaptions.exe"); return; }
        foreach (var p in running) using (p) p.CloseMainWindow();
        Kit.Light(_captions, false);
    }
}
