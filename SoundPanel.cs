using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MacBar;

/// <summary>Volume no estilo do macOS: capsula grossa com o alto-falante dentro. Clicar no alto-falante tira ou devolve o som.
/// slim: barra fina, para as listas; o alto-falante fica por conta de quem monta a linha.</summary>
public sealed class VolumeSlider : Grid
{
    readonly Func<(double Level, bool Muted)?> _read;
    readonly Slider _slider = new() { Maximum = 1, SmallChange = 0.02, LargeChange = 0.1 };
    readonly Button _mute;
    readonly TextBlock _glyph;
    readonly bool _slim;
    bool _syncing;

    /// <summary>So no modo fino: o botao de mudo, para por na linha.</summary>
    public Button Mute => _mute;

    public VolumeSlider(string name, Func<(double Level, bool Muted)?> read, Action<double> set, Action toggleMute, bool slim = false)
    {
        _read = read;
        var height = slim ? 14 : 22;
        Height = height;
        VerticalAlignment = VerticalAlignment.Center;
        _slider.Height = height;
        _slider.SetResourceReference(StyleProperty, slim ? "SlimSlider" : "PillSlider");
        AutomationProperties.SetName(_slider, Tr("Volume: {0}", name));
        _slider.ValueChanged += (_, e) =>
        {
            if (_syncing) return;
            set(e.NewValue);
            Sync();
        };
        _glyph = Kit.Glyph("", 12);
        if (slim) _glyph.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        else _glyph.Foreground = new SolidColorBrush(Color.FromArgb(0x90, 0, 0, 0)); // fica sempre sobre o branco
        _slim = slim;
        _mute = new Button { Content = _glyph, Width = 28, Padding = new(0), HorizontalAlignment = HorizontalAlignment.Left };
        _mute.SetResourceReference(StyleProperty, "CircleButton");
        _mute.Background = Brushes.Transparent;
        AutomationProperties.SetName(_mute, Tr("Mudo: {0}", name));
        _mute.Click += (_, _) => { toggleMute(); Sync(); };
        Children.Add(_slider);
        if (!slim) Children.Add(_mute);
        MouseWheel += (_, e) => { _slider.Value += Math.Sign(e.Delta) * 0.02; e.Handled = true; };
        Sync();
    }

    /// <summary>Le de novo: o volume tambem muda pelo teclado e pelos proprios programas.</summary>
    public void Sync()
    {
        var now = _read();
        IsEnabled = now is not null;
        if (now is not { } v) return;
        _syncing = true;
        if (!_slider.IsMouseCaptureWithin) _slider.Value = v.Level;
        _syncing = false;
        _mute.IsHitTestVisible = _slim || v.Muted || v.Level > 0.15; // com o volume baixo, a bolinha fica embaixo do alto-falante
        _glyph.Text = Icon(v.Level, v.Muted);
        _slider.Opacity = v.Muted ? 0.45 : 1;
        ToolTip = $"{Math.Round(v.Level * 100)}%";
    }

    public static string Icon(double level, bool muted) =>
        muted ? "\uE74F" : level switch { <= 0.005 => "\uE992", < 0.34 => "\uE993", < 0.67 => "\uE994", _ => "\uE995" };

    public static VolumeSlider Master() => new(Tr("Geral"), AudioVolume.Get, AudioVolume.Set, AudioVolume.ToggleMute);
}

/// <summary>Volume geral, saida de som e volume por programa.</summary>
public sealed class SoundPanel : StackPanel
{
    readonly StackPanel _outputs = new(), _apps = new();
    readonly VolumeSlider _master = VolumeSlider.Master();
    readonly TextBlock _percent = Kit.Text("", 12, dim: true);
    readonly List<(AudioVolume.App App, VolumeSlider Slider)> _rows = [];
    string? _outputsKey, _appsKey;

    public SoundPanel(bool back = false)
    {
        Width = Kit.PanelWidth;
        _master.Margin = new(6, 4, 6, 2);
        _percent.Margin = new(0, 0, 4, 0);
        Children.Add(Kit.Header(Tr("Som"), back, _percent));
        Children.Add(_master);
        Children.Add(Kit.Divider());
        Children.Add(Kit.Section(Tr("Saída")));
        Children.Add(_outputs);
        Children.Add(Kit.Divider());
        Children.Add(Kit.Section(Tr("Programas")));
        Children.Add(Kit.Scroll(_apps, 300));
        Children.Add(Kit.Divider());
        Children.Add(Kit.Item(Tr("Ajustes de Som…"), () => Kit.Open(this, "ms-settings:sound")));
        Children.Add(Kit.Item(Tr("Mixer do Windows…"), () => Kit.Open(this, "ms-settings:apps-volume")));
        Refresh();
        Kit.Every(this, 1, Refresh);
        AudioVolume.Changed += ShowPercent;
        Unloaded += (_, _) =>
        {
            AudioVolume.Changed -= ShowPercent;
            FreeApps();
            _appsKey = null;
        };
    }

    void ShowPercent() => _percent.Text = AudioVolume.Get() is { } v ? $"{Math.Round(v.Level * 100)}%" : "";

    void Refresh()
    {
        _master.Sync();
        ShowPercent();
        var outputs = AudioVolume.Outputs();
        var key = string.Join('\n', outputs);
        if (key != _outputsKey)
        {
            _outputsKey = key;
            _outputs.Children.Clear();
            foreach (var o in outputs) _outputs.Children.Add(OutputRow(o));
            if (outputs.Count == 0) _outputs.Children.Add(Kit.Item(Tr("Nenhuma saída de som ligada"), () => { }));
        }

        key = AudioVolume.AppsKey();
        if (key != _appsKey)
        {
            _appsKey = key;
            FreeApps();
            foreach (var app in AudioVolume.Apps()) AddApp(app);
        }
        foreach (var (_, slider) in _rows) slider.Sync();
    }

    Button OutputRow(AudioVolume.Output output)
    {
        var headset = output.Name.Contains("fone", StringComparison.OrdinalIgnoreCase) || output.Name.Contains("head", StringComparison.OrdinalIgnoreCase);
        var row = Kit.Entry(headset ? "\uE7F6" : "\uE7F5", output.Current, output.Name, "", () =>
        {
            if (!output.Current) AudioVolume.Use(output);
            Refresh();
        });
        row.ToolTip = output.Name;
        return row;
    }

    void AddApp(AudioVolume.App app)
    {
        UIElement icon = app.Icon is null ? Kit.Glyph("\uE7F5", 16) : Kit.Picture(app.Icon, 22);
        var slot = new Grid { Width = 22, Children = { icon } }; // mesma largura para todos: nomes e barras ficam alinhados
        var slider = new VolumeSlider(app.Name, () => (app.Level, app.Muted), v => { app.Level = v; if (v > 0) app.Muted = false; }, () => app.Muted = !app.Muted, slim: true);
        var name = Kit.Text(app.Name, 12);
        slider.Margin = new(0, 3, 0, 0);
        slider.Mute.Width = 18;
        var row = Kit.Line(slot, new StackPanel { Margin = new(10, 0, 0, 0), Children = { Kit.Line(null, name, slider.Mute), slider } });
        row.Margin = new(6, 5, 6, 7);
        _apps.Children.Add(row);
        _rows.Add((app, slider));
    }

    void FreeApps()
    {
        _apps.Children.Clear();
        foreach (var (app, _) in _rows) app.Dispose();
        _rows.Clear();
    }
}
