using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace MacBar;

/// <summary>Janela transparente onde a imagem de outra janela aparece parada ou escorre para a dock.</summary>
public sealed class GenieWindow : Window
{
    const int Rows = 90, Columns = 6;

    readonly MeshGeometry3D _mesh = new();
    readonly ImageBrush _brush = new() { ViewportUnits = BrushMappingMode.Absolute, Viewport = new(0, 0, 1, 1), Stretch = Stretch.Fill };
    readonly OrthographicCamera _camera = new() { LookDirection = new(0, 0, -1), UpDirection = new(0, 1, 0), NearPlaneDistance = 0 };
    readonly Viewport3D _view;
    readonly IntPtr _hwnd;
    RECT _area;
    IntPtr _mirror;
    bool _primed; // a imagem ja esta na tela, embaixo da janela de verdade

    public IntPtr Handle => _hwnd;

    public GenieWindow()
    {
        Title = "MacBar Genie";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        IsHitTestVisible = false;
        Background = Brushes.Transparent;
        for (var r = 0; r <= Rows; r++)
            for (var c = 0; c <= Columns; c++)
            {
                _mesh.TextureCoordinates.Add(new((double)c / Columns, (double)r / Rows));
                if (r == Rows || c == Columns) continue;
                int a = r * (Columns + 1) + c, b = a + 1, d = a + Columns + 1, e = d + 1;
                foreach (var i in new[] { a, d, b, b, d, e }) _mesh.TriangleIndices.Add(i);
            }
        var scene = new Model3DGroup();
        scene.Children.Add(new AmbientLight(Colors.White));
        scene.Children.Add(new GeometryModel3D(_mesh, new DiffuseMaterial(_brush)));
        _view = new Viewport3D { Camera = _camera, ClipToBounds = true };
        _view.Children.Add(new ModelVisual3D { Content = scene });
        RenderOptions.SetBitmapScalingMode(_brush, BitmapScalingMode.HighQuality);
        Content = _view;
        _hwnd = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(_hwnd)!.CompositionTarget!.BackgroundColor = Colors.Transparent;
        Native.MakeShellWindow(_hwnd);
        Native.MakeGlass(_hwnd);
        Native.SkipTransitions(_hwnd);
        Rest();
        Show(); // fica sempre aberta, vazia: criar a janela na hora deixaria um buraco na tela
        Rest();
    }

    /// <summary>Um ponto vazio no canto do monitor principal.</summary>
    void Rest() => Native.SetWindowPos(_hwnd, Native.HWND_BOTTOM, 0, 0, 1, 1, Native.SWP_NOACTIVATE);

    /// <summary>"behind" e a dock: a janela passa por tras dela.</summary>
    void Place(RECT area, IntPtr behind)
    {
        _area = area;
        void Move() => Native.SetWindowPos(_hwnd, behind == IntPtr.Zero ? Native.HWND_TOPMOST : behind, area.Left, area.Top, area.Width, area.Height, Native.SWP_NOACTIVATE);
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, area.Left, area.Top, area.Width, area.Height, Native.SWP_NOACTIVATE);
        Move();
    }

    /// <summary>Mostra na hora a ultima imagem que o Windows tem da janela, mesmo minimizada.</summary>
    public bool Mirror(IntPtr window, RECT area, IntPtr behind)
    {
        EndMirror();
        _mirror = Native.StartMirror(_hwnd, window, out var w, out var h);
        if (_mirror == IntPtr.Zero) return false;
        _view.Visibility = Visibility.Collapsed;
        Native.PlaceMirror(_mirror, new RECT { Right = area.Width, Bottom = area.Height });
        Place(area, behind);
        return true;
    }

    void EndMirror()
    {
        if (_mirror != IntPtr.Zero) Native.EndMirror(_mirror);
        _mirror = IntPtr.Zero;
    }

    /// <summary>Deixa a imagem parada logo abaixo da janela de verdade: quando ela sumir, nada muda na tela.</summary>
    public void Prime(BitmapSource image, RECT frame, Native.POINT to, double neck, IntPtr window)
    {
        Load(image);
        _area = AreaOf(frame, to, neck); // ja do tamanho do voo: crescer depois daria uma piscada
        Native.SetWindowPos(_hwnd, window, _area.Left, _area.Top, _area.Width, _area.Height, Native.SWP_NOACTIVATE);
        Frame();
        Shape(0, frame, to, neck, _scale);
        UpdateLayout();
        _primed = true;
    }

    static RECT AreaOf(RECT from, Native.POINT to, double neck) => new()
    {
        Left = Math.Min(from.Left, to.X - (int)neck), Top = from.Top,
        Right = Math.Max(from.Right, to.X + (int)neck), Bottom = Math.Max(from.Bottom, to.Y)
    };

    void Load(BitmapSource image)
    {
        _view.Visibility = Visibility.Visible;
        _brush.ImageSource = image;
    }

    double _scale = 1;

    /// <summary>Ajusta a camera ao tamanho da janela, um para um com os pixels.</summary>
    void Frame()
    {
        _scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        _camera.Width = _area.Width / _scale;
        _camera.Position = new(_area.Width / _scale / 2, -_area.Height / _scale / 2, 1);
    }

    /// <summary>Escorre a imagem de "from" ate o ponto "to", ou sai dele com "reverse". Medidas em pixels da tela.</summary>
    public async Task Pour(BitmapSource image, RECT from, Native.POINT to, double neck, bool reverse, IntPtr behind, double ms, Action started, CancellationToken cancel)
    {
        if (!_primed) Load(image);
        Place(AreaOf(from, to, neck), behind);
        Frame();
        var scale = _scale;
        Shape(reverse ? 1 : 0, from, to, neck, scale);
        UpdateLayout();

        var done = new TaskCompletionSource();
        var clock = new Stopwatch();
        var frames = 0;
        var lead = _primed ? 1 : 4;
        void Step(object? s, EventArgs e)
        {
            // Os primeiros quadros so enviam a imagem para a placa. A parada sai um pouco depois, ja encoberta.
            if (++frames == lead) clock.Start();
            if (frames == lead + 4) started();
            var t = Math.Min(1, clock.Elapsed.TotalMilliseconds / ms);
            Shape(reverse ? 1 - t : t, from, to, neck, scale);
            if (t >= 1 || cancel.IsCancellationRequested) done.TrySetResult();
        }
        CompositionTarget.Rendering += Step;
        try { await done.Task; }
        finally { CompositionTarget.Rendering -= Step; }
    }

    static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// A lampada do Mac: primeiro as laterais se curvam e a base estica ate o icone; depois a janela inteira escorre pelo
    /// funil, que fica parado no lugar.
    /// </summary>
    void Shape(double t, RECT from, Native.POINT to, double neck, double scale)
    {
        const double bend = 0.45, pull = 0.22; // fim da curva e comeco do escorrer
        double curve = Ease(t / bend), slide = Ease((t - pull) / (1 - pull));
        double top = from.Top + (to.Y - from.Top) * slide;
        double bottom = from.Bottom + (to.Y - from.Bottom) * Ease(t / bend);
        double span = Math.Max(1, to.Y - from.Top);
        var points = new Point3DCollection((Rows + 1) * (Columns + 1));
        for (var r = 0; r <= Rows; r++)
        {
            var y = top + (bottom - top) * r / Rows;
            var squeeze = Ease((y - from.Top) / span) * curve;
            double left = from.Left + (to.X - neck / 2 - from.Left) * squeeze, right = from.Right + (to.X + neck / 2 - from.Right) * squeeze;
            for (var c = 0; c <= Columns; c++)
                points.Add(new((left + (right - left) * c / Columns - _area.Left) / scale, -(y - _area.Top) / scale, 0));
        }
        points.Freeze();
        _mesh.Positions = points;
    }

    public void Clear()
    {
        EndMirror();
        _view.Visibility = Visibility.Collapsed;
        _mesh.Positions = null;
        _brush.ImageSource = null;
        _primed = false;
        Rest();
    }
}
