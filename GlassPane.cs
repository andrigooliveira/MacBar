using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MacBar;

public enum GlassRole { Panel, Search, Start, Menu, Preview, Dock, Bar }

/// <summary>Placa de vidro. Fica atras do conteudo e so aparece com o estilo Liquid Glass ligado e o fundo ja visto.</summary>
public sealed class GlassPane : FrameworkElement
{
    const int Reach = 48, MaxFailures = 5; // folga em volta para a curva buscar cor; falhas seguidas ate desistir
    static bool _broken; // a captura nao funciona aqui: volta o visual comum
    static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(33), Slow = TimeSpan.FromMilliseconds(100);

    readonly GlassEffect _glass = new();
    readonly DispatcherTimer _tick = new(DispatcherPriority.Render);
    GlassEye? _eye;
    WriteableBitmap? _image;
    RECT _seen, _placed;
    int _failures;
    int _still;

    public GlassRole Role { get; set; }
    public double Corner { get; set; } = 18;

    /// <summary>O estilo esta ligado e este computador da conta dele.</summary>
    public static bool Active => Settings.Current.Glass && Supported && !_broken;
    /// <summary>O vidro vale para esta parte da interface.</summary>
    public static bool On(GlassRole role) => Active && role switch
    {
        GlassRole.Dock => Settings.Current.GlassDock,
        GlassRole.Bar => Settings.Current.GlassBar,
        GlassRole.Search => Settings.Current.GlassSearch,
        GlassRole.Start => Settings.Current.GlassStart,
        GlassRole.Menu => Settings.Current.GlassMenus,
        GlassRole.Preview => Settings.Current.GlassPreviews,
        _ => Settings.Current.GlassPanels
    };

    bool Floats => Role is not (GlassRole.Dock or GlassRole.Bar);

    public static bool Supported { get; } = GenieCapture.Supported && RenderCapability.IsPixelShaderVersionSupported(3, 0);

    public GlassPane()
    {
        IsHitTestVisible = false;
        _tick.Tick += (_, _) => Follow();
        IsVisibleChanged += (_, _) => Sync();
        Loaded += (_, _) => { Settings.Changed += Sync; Theme.Changed += Sync; Sync(); };
        Unloaded += (_, _) => { Settings.Changed -= Sync; Theme.Changed -= Sync; Stop(); };
        // Fora do meio do layout, onde o WPF nao deixa criar janelas.
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Render, Follow);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Effect is not null) dc.DrawRectangle(Brushes.Black, null, new Rect(RenderSize));
    }

    void Sync()
    {
        if (!On(Role) || !IsVisible || !IsLoaded) { _failures = 0; Stop(); return; }
        if (_eye is not null) { _eye.Blur = Settings.Current.GlassBlur; _placed = default; }
        _tick.Interval = Fast;
        _still = 0;
        _tick.Start();
        Follow();
    }

    void Stop()
    {
        _tick.Stop();
        Rest();
        if (Effect is null) return;
        Effect = null;
        _image = null;
        InvalidateVisual();
    }

    void Rest()
    {
        _eye?.Dispose();
        _eye = null;
    }

    /// <summary>Confere onde a placa esta e o que ha atras dela.</summary>
    public void Follow()
    {
        if (!_tick.IsEnabled || _failures >= MaxFailures) return;
        if (PresentationSource.FromVisual(this) is not HwndSource source || ActualWidth < 1 || ActualHeight < 1) return;
        var a = PointToScreen(new Point());
        var b = PointToScreen(new Point(ActualWidth, ActualHeight));
        var pane = new RECT { Left = (int)Math.Round(a.X), Top = (int)Math.Round(a.Y), Right = (int)Math.Round(b.X), Bottom = (int)Math.Round(b.Y) };
        var m = Native.PrimaryMonitor().Bounds;
        if (!Native.OnScreen(source.Handle) || pane.Bottom <= m.Top || pane.Top >= m.Bottom) { Rest(); return; } // recolhida ou em tela cheia

        var wide = !Floats; // a dock cresce com o mouse: ja olha a largura toda
        var need = new RECT
        {
            Left = wide ? m.Left : Math.Max(m.Left, pane.Left - Reach), Right = wide ? m.Right : Math.Min(m.Right, pane.Right + Reach),
            Top = Math.Max(m.Top, pane.Top - Reach), Bottom = Math.Min(m.Bottom, pane.Bottom + Reach)
        };
        // A dock e a barra deslizam para fora da tela: a regiao ja nasce do tamanho da placa inteira.
        if (Role == GlassRole.Dock) need.Top = Math.Min(need.Top, Math.Max(m.Top, m.Bottom - pane.Height - 2 * Reach));
        if (Role == GlassRole.Bar) need.Bottom = Math.Max(need.Bottom, m.Top + pane.Height + Reach);
        try
        {
            if (_eye is null) _eye = new GlassEye(need, Show) { Blur = Settings.Current.GlassBlur };
            else
            {
                var r = _eye.Region;
                var fits = r.Left <= need.Left && r.Top <= need.Top && r.Right >= need.Right && r.Bottom >= need.Bottom;
                if (!fits || !wide && (r.Width != need.Width || r.Height != need.Height)) _eye.Move(need);
                if (_eye.Look()) _still = 0; else _still++;
                var pace = _still > 30 ? Slow : Fast; // nada anda ha um segundo
                if (_tick.Interval != pace) _tick.Interval = pace;
            }
        }
        catch (Exception) { Miss(); return; }
        if (_eye.Failed) { Miss(); return; }
        if (!pane.Equals(_placed)) Adjust(pane);
    }

    /// <summary>A captura falhou. Tenta de novo no proximo tique; se insistir, volta o visual comum ate reabrir o MacBar.</summary>
    void Miss()
    {
        Rest();
        if (++_failures < MaxFailures) return;
        _broken = true;
        Theme.Refresh();
    }

    void Show(byte[] pixels, int width, int height, RECT region)
    {
        if (_image is null || _image.PixelWidth != width || _image.PixelHeight != height)
        {
            _image = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
            _glass.Back = new ImageBrush(_image);
        }
        _image.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        if (!region.Equals(_seen)) { _seen = region; Adjust(_placed); }
        _failures = 0;
        if (Effect is not null) return;
        Effect = _glass;
        InvalidateVisual();
    }

    void Adjust(RECT pane)
    {
        _placed = pane;
        if (_seen.Width <= 0 || pane.Width <= 0) return;
        var s = Settings.Current;
        double scale = pane.Width / ActualWidth, w = _seen.Width, h = _seen.Height;
        var bar = Role == GlassRole.Bar;
        var corner = Math.Min(Corner * scale, Math.Min(pane.Width, pane.Height) / 2.0);
        // Na barra, baixa, a curva cheia buscaria cor longe demais.
        var strength = bar ? 0.3 : 1;
        _glass.Shape = new(pane.Width, pane.Height, corner, Math.Min(s.GlassBezel * scale, Math.Min(pane.Width, pane.Height) * 0.45));
        _glass.Map = new((pane.Left - _seen.Left) / w, (pane.Top - _seen.Top) / h, 1 / w, 1 / h);
        _glass.Lens = new(s.GlassDepth * strength, s.GlassDispersion, bar ? 100 : 0, bar ? 100 : 0);
        var tint = Ui.ColorOf(Role switch { GlassRole.Dock => s.ShelfColor, GlassRole.Bar => s.BarColor, GlassRole.Start => s.StartColor, _ => "Auto" }) ?? (Theme.IsLight ? Colors.White : Color.FromRgb(0x18, 0x18, 0x1C));
        // Paineis tem texto pequeno: precisam de mais cor para dar leitura.
        var amount = Floats ? 0.55 + 0.45 * s.GlassTint : s.GlassTint;
        _glass.Tint = new(tint.R / 255.0, tint.G / 255.0, tint.B / 255.0, amount);
        _glass.Light = new(0.45, 18, 1, 1.2);
    }
}
