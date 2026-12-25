using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Poe o conteudo sempre no meio da tela. Quem usa cuida para ele caber entre os itens da barra.</summary>
public sealed class Middle : Panel
{
    double _at, _room;

    /// <summary>true se algo mudou.</summary>
    public bool Fit(double at, double room)
    {
        if (Math.Abs(at - _at) + Math.Abs(room - _room) < 0.5) return false;
        (_at, _room) = (at, room);
        InvalidateArrange();
        return true;
    }

    protected override Size MeasureOverride(Size room)
    {
        double height = 0;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(9999, 9999)); // sem depender da altura: ao descer a barra comeca com quase nada
            height = Math.Max(height, child.DesiredSize.Height);
        }
        return new Size(0, height); // nunca pede largura a barra
    }

    protected override Size ArrangeOverride(Size room)
    {
        foreach (UIElement child in InternalChildren)
        {
            var width = child.DesiredSize.Width;
            child.Arrange(new Rect(_at - width / 2, room.Height - child.DesiredSize.Height, width, child.DesiredSize.Height));
        }
        return room;
    }
}

/// <summary>A ilha: o que esta tocando, no centro da barra. Em repouso mostra a fonte e o titulo; com o mouse em cima, abre os controles.</summary>
public partial class TopBar
{
    const double ControlsWidth = 88, IconPart = 34, Gap = 12;
    const double LetterWidth = 7; // em media, no tamanho do titulo
    const int FakeBeat = 130, LiveBeat = 100;
    static readonly double[] Beat = [0.35, 0.8, 0.5, 1, 0.6, 0.9, 0.4, 0.7];

    readonly DispatcherTimer _beatTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(FakeBeat) };
    AudioVolume.Meter? _meter;
    double _titleRoom, _level;
    long _meterAt;
    int _beat;
    long _silentSince;
    bool _islandOn, _fits = true;

    void InitIsland()
    {
        Stage.Visibility = Visibility.Hidden;
        Row.LayoutUpdated += (_, _) => PlaceIsland();
        MediaSlot.Width = ControlsWidth;
        Island.MouseEnter += (_, _) => OpenIsland(true);
        Island.MouseLeave += (_, _) => OpenIsland(false);
        _beatTimer.Tick += (_, _) => MoveBars();
        _media.Changed += () => Dispatcher.BeginInvoke(UpdateMedia);
    }

    /// <summary>Mede o espaco livre dos dois lados do centro. Quando falta, o titulo perde letras; sem lugar nem para os controles, a ilha some.</summary>
    void PlaceIsland()
    {
        if (!_islandOn || Row.ActualWidth == 0 || Stage.ActualWidth == 0) return;
        double low = 0, high = Stage.ActualWidth;
        foreach (FrameworkElement item in Row.Children)
        {
            if (!item.IsVisible || item.ActualWidth == 0) continue;
            if (item == LeftPanel) low = item.TranslatePoint(new Point(item.ActualWidth, 0), Stage).X;
            else high = Math.Min(high, item.TranslatePoint(new Point(), Stage).X);
        }
        low += Gap;
        high -= Gap;
        // Junto dos menus de um app a barra nao ocupa a tela toda: o meio continua sendo o da tela.
        var (m, scale) = Native.PrimaryMonitor();
        var at = ((m.Left + m.Right) / 2.0 - BarLeft) / scale;
        var room = 2 * Math.Min(at - low, high - at); // igual para os dois lados: ela nunca sai do centro
        if (!Stage.Fit(at, room)) return;
        _titleRoom = room / _size - IconPart - ControlsWidth;
        _fits = _titleRoom >= 0;
        Stage.Visibility = _fits ? Visibility.Visible : Visibility.Hidden;
        FitTitle();
    }

    void ShapeIsland()
    {
        var height = Math.Max(20, Row.Height - 4);
        Island.LayoutTransform = Row.LayoutTransform;
        Island.Height = height;
        Island.CornerRadius = new CornerRadius(height / 2);
        SourceBox.Height = Math.Min(18, height - 6); // na barra mais baixa o icone encolhe junto
        _idle.Fit(SourceBox.Height);
        _notice.Fit(SourceBox.Height);
        Island.Margin = new Thickness(0, 0, 0, Math.Max(0, (Row.Height - height) / 2));
    }

    /// <summary>O tamanho e sempre o mesmo, com nome curto, nome longo ou controles a mostra: so os ajustes e a falta de espaco mudam.</summary>
    void FitTitle()
    {
        var s = Settings.Current;
        // A largura conta com os controles. Em repouso o nome usa o lugar deles, e no hover encurta.
        var title = s.ShowMediaTitle ? Math.Max(0, Math.Min(s.MediaChars * LetterWidth, _titleRoom)) : 0;
        Island.Width = IconPart + title + ControlsWidth;
        MediaTitle.Visibility = If(title >= 30); // menos que isso seria so "…"
        MediaTitle.Text = _track?.Title ?? "";
        FitSlot();
    }

    double _slotWidth = ControlsWidth;

    /// <summary>O canto direito: so o que aparece em repouso, ou os controles inteiros com o mouse em cima.</summary>
    void FitSlot()
    {
        var wide = _opened || MediaTitle.Visibility != Visibility.Visible;
        if (!wide) AtRest.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = wide ? ControlsWidth : Math.Min(ControlsWidth, Math.Ceiling(AtRest.DesiredSize.Width) + 8);
        if (Math.Abs(width - _slotWidth) < 0.5) return;
        _slotWidth = width;
        MediaSlot.BeginAnimation(WidthProperty, new DoubleAnimation(width, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    bool _opened;

    void OpenIsland(bool open)
    {
        _opened = open;
        FitSlot();
        AtRest.IsHitTestVisible = !open;
        Controls.IsHitTestVisible = open;
        Fade(AtRest, open ? 0 : 1);
        Fade(Controls, open ? 1 : 0);
        OpenIdle(open);
    }

    void ShowTrack()
    {
        var wanted = Settings.Current.BarMedia;
        if (_track is null && _musicOn && wanted) // entre uma musica e outra o player fica um instante sem titulo
        {
            if (_silentSince == 0) _silentSince = Environment.TickCount64;
            if (Environment.TickCount64 - _silentSince < 1500) return;
        }
        if (_track is not null) _silentSince = 0;
        var on = wanted && _track is not null;
        _musicOn = on;
        if (_track is { } t && on)
        {
            FitTitle();
            MediaButton.ToolTip = Settings.Current.MediaHover ? null : t.Artist == "" ? t.Title : t.Title + "\n" + t.Artist;
            MediaIcon.Text = t.Playing ? "\uE769" : "\uE768";
            ShowSource(t.Source);
        }
        ShowIsland();
    }

    void Appear()
    {
        ShapeIsland();
        PlaceIsland();
        var grow = new ScaleTransform(1, 1);
        Island.RenderTransform = grow;
        grow.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.5, 1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 }, FillBehavior = FillBehavior.Stop });
        Island.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { FillBehavior = FillBehavior.Stop });
    }

    async void ShowSource(string source)
    {
        var icon = await MediaSource.Icon(source);
        if (_track?.Source != source) return; // trocou de player enquanto procurava
        SourceIcon.Source = icon;
        MediaNote.Visibility = If(icon is null);
    }

    // ---- Movimento ----

    /// <summary>So ha movimento com musica tocando e a barra a vista.</summary>
    void RunBars()
    {
        var seen = _musicOn && _fits && Shown;
        var run = seen && (_track?.Playing == true || _level > 0.02);
        if (run == _beatTimer.IsEnabled) return;
        if (run) { _beatTimer.Start(); return; }
        _beatTimer.Stop();
        _level = 0;
        DropMeter();
        foreach (FrameworkElement bar in Bars.Children) bar.Height = 3;
    }

    void MoveBars()
    {
        RunBars();
        if (!_beatTimer.IsEnabled) return;
        _beat++;
        var real = Listen();
        _beatTimer.Interval = TimeSpan.FromMilliseconds(real ? LiveBeat : FakeBeat);
        var heard = _track?.Playing != true ? 0 : real ? _meter!.Read() : 0.6;
        _level += (heard - _level) * (heard > _level ? 0.6 : 0.2); // sobe rapido e desce devagar
        for (var i = 0; i < Bars.Children.Count; i++)
        {
            var step = Beat[(_beat / (real ? 2 : 1) + i * 3) % Beat.Length];
            ((FrameworkElement)Bars.Children[i]).Height = Math.Round(3 + 8 * step * (real ? _level : 1));
        }
    }

    /// <summary>true se da para medir o som do player. Ele pode ter comecado depois, entao tenta de novo de tempos em tempos.</summary>
    bool Listen()
    {
        if (_track is not { } track || MediaSource.KeyOf(track.Source) is not { } key) return false;
        var now = Environment.TickCount64;
        if (_level > 0.02 && _meter is { Found: true }) _meterAt = now;
        if (_meter is null || now - _meterAt > 4000)
        {
            _meter?.Dispose();
            _meter = new(key);
            _meterAt = now;
        }
        return _meter.Found;
    }

    void DropMeter()
    {
        _meter?.Dispose();
        _meter = null;
    }

    static void Fade(UIElement item, double to) =>
        item.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(140)));
}
