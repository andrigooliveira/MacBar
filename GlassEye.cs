using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Interop;
using System.Windows.Threading;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

namespace MacBar;

/// <summary>
/// Ve um pedaco da tela como se as nossas janelas nao existissem. Uma janela oculta espelha as dos outros apps, e a imagem
/// dela, reduzida e desfocada, vira o fundo do vidro. Assim a dock e a barra continuam aparecendo nas capturas de tela do usuario.
/// </summary>
public sealed class GlassEye : IDisposable
{
    const int Shrink = 2, Pace = 16, SlowPace = 50, Quiet = 20; // metade do tamanho; ate 60 quadros por segundo, ou 20 depois de varios iguais

    static IDirect3DDevice? _device;

    readonly HwndSource _window;
    readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    readonly Action<byte[], int, int, RECT> _show;
    readonly SemaphoreSlim _arrived = new(0, 1);
    readonly Lock _gate = new();
    readonly List<Mirror> _mirrors = [];
    Direct3D11CaptureFramePool? _pool;
    GraphicsCaptureSession? _session;
    Direct3D11CaptureFrame? _latest;
    volatile bool _closed;

    sealed record Mirror(IntPtr Window, IntPtr Thumb) { public RECT Bounds; public double ScaleX; }

    public RECT Region { get; private set; }
    /// <summary>Raio do desfoque em pixels da tela.</summary>
    public double Blur
    {
        get;
        set { if (field == value) return; field = value; lock (_gate) if (_arrived.CurrentCount == 0) _arrived.Release(); } // refaz mesmo com a tela parada
    }
    /// <summary>A placa de video falhou; o vidro volta para a cor lisa.</summary>
    public bool Failed { get; private set; }

    public GlassEye(RECT region, Action<byte[], int, int, RECT> show)
    {
        _show = show;
        const int popup = unchecked((int)0x80000000), toolNoActivate = 0x08000080;
        _window = new HwndSource(new HwndSourceParameters("MacBar Glass", 1, 1) { WindowStyle = popup, ExtendedWindowStyle = toolNoActivate });
        try { Start(region); }
        catch (Exception) { Dispose(); throw; }
    }

    void Start(RECT region)
    {
        Native.Cloak(_window.Handle);
        Move(region);
        Look();
        _device ??= GenieCapture.CreateDevice();
        var item = GenieCapture.ItemFor(_window.Handle);
        _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 4, item.Size);
        _pool.FrameArrived += OnFrame;
        _session = _pool.CreateCaptureSession(item);
        _session.IsCursorCaptureEnabled = false;
#pragma warning disable CA1416 // so roda no Windows 11: ver GenieCapture.Supported
        _session.IsBorderRequired = false;
#pragma warning restore CA1416
        _session.StartCapture();
        _ = Task.Run(Loop);
    }

    public void Move(RECT region)
    {
        const uint noZOrder = 0x4, showWindow = 0x40;
        Region = region;
        Native.SetWindowPos(_window.Handle, IntPtr.Zero, 0, 0, Math.Max(1, region.Width / Shrink), Math.Max(1, region.Height / Shrink), Native.SWP_NOACTIVATE | noZOrder | showWindow);
        foreach (var m in _mirrors) m.Bounds = default;
    }

    /// <summary>Acompanha as janelas que abriram, fecharam, andaram ou trocaram de ordem. Diz se algo mudou.</summary>
    public bool Look()
    {
        var region = Region;
        var stack = Native.WindowStack().Where(w => w.Bounds.Left < region.Right && w.Bounds.Right > region.Left && w.Bounds.Top < region.Bottom && w.Bounds.Bottom > region.Top).ToList();
        if (!stack.Select(w => w.Window).SequenceEqual(_mirrors.Select(m => m.Window)))
        {
            // Os espelhos novos entram por cima antes de os velhos sairem, para o fundo nao piscar.
            var old = _mirrors.ToList();
            _mirrors.Clear();
            foreach (var (h, _) in stack) _mirrors.Add(new(h, Native.OpenMirror(_window.Handle, h)));
            Place(stack);
            foreach (var m in old) if (m.Thumb != 0) Native.EndMirror(m.Thumb);
            return true;
        }
        return Place(stack);
    }

    bool Place(List<(IntPtr Window, RECT Bounds)> stack)
    {
        var moved = false;
        for (var i = 0; i < stack.Count; i++)
        {
            var m = _mirrors[i];
            if (m.Thumb == 0) continue;
            var (r, x, y) = Native.MeasureMirror(m.Thumb, m.Window, stack[i].Bounds);
            if (r.Equals(m.Bounds) && x == m.ScaleX) continue;
            (m.Bounds, m.ScaleX) = (r, x);
            moved = true;
            // So o pedaco que cai na regiao: uma miniatura que comeca fora da janela some quando o Windows redesenha parte dela.
            int left = Math.Max(r.Left, Region.Left), top = Math.Max(r.Top, Region.Top), right = Math.Min(r.Right, Region.Right), bottom = Math.Min(r.Bottom, Region.Bottom);
            var area = new RECT { Left = (left - Region.Left) / Shrink, Top = (top - Region.Top) / Shrink, Right = (right - Region.Left) / Shrink, Bottom = (bottom - Region.Top) / Shrink };
            var part = new RECT { Left = (int)((left - r.Left) * x), Top = (int)((top - r.Top) * y), Right = (int)((right - r.Left) * x), Bottom = (int)((bottom - r.Top) * y) };
            Native.PlaceMirror(m.Thumb, area, part);
        }
        return moved;
    }

    /// <summary>Esvazia a fila sempre: com ela cheia o Windows deixaria de avisar as mudancas.</summary>
    void OnFrame(Direct3D11CaptureFramePool pool, object _)
    {
        lock (_gate)
        {
            if (_closed) return;
            while (pool.TryGetNextFrame() is { } next)
            {
                _latest?.Dispose();
                _latest = next;
            }
            if (_latest is not null && _arrived.CurrentCount == 0) _arrived.Release();
        }
    }

    async Task Loop()
    {
        byte[] raw = [], last = [], pixels = [], spare = [];
        int w = 0, h = 0;
        var size = new Windows.Graphics.SizeInt32();
        var where = default(RECT);
        var blurred = -1.0;
        var same = 0;
        try
        {
            while (true)
            {
                await _arrived.WaitAsync();
                if (_closed) return;
                var started = Environment.TickCount64;
                Direct3D11CaptureFrame? frame;
                lock (_gate) (frame, _latest) = (_latest, null);
                var fresh = false;
                if (frame is not null) using (frame)
                {
                    var now = frame.ContentSize;
                    if (now.Width < 1 || now.Height < 1) continue;
                    var stale = size.Width != 0 && (now.Width != size.Width || now.Height != size.Height);
                    size = now;
                    if (stale)
                    {
                        lock (_gate) { if (_closed) return; _pool!.Recreate(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 4, now); }
                        continue; // este quadro veio cortado no tamanho antigo
                    }
                    var region = Region;
                    // Um quadro de antes da troca de tamanho nao serve para a regiao nova.
                    if (Math.Abs(now.Width - region.Width / Shrink) > 1 || Math.Abs(now.Height - region.Height / Shrink) > 1) continue;
                    using var surface = frame.Surface;
                    using var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(surface, BitmapAlphaMode.Ignore);
                    (w, h) = (bitmap.PixelWidth, bitmap.PixelHeight);
                    var bytes = w * h * 4;
                    if (raw.Length != bytes) (raw, last, pixels, spare) = (new byte[bytes], new byte[bytes], new byte[bytes], new byte[bytes]);
                    bitmap.CopyToBuffer(raw.AsBuffer());
                    // O Windows avisa tambem quando muda algo que outra janela cobre: a imagem e a mesma, nao ha o que refazer.
                    fresh = !where.Equals(region) || !raw.AsSpan().SequenceEqual(last);
                    where = region;
                    (raw, last) = (last, raw);
                    same = fresh ? 0 : same + 1;
                }
                if (last.Length > 0 && (fresh || blurred != Blur))
                {
                    blurred = Blur;
                    last.CopyTo(pixels, 0);
                    GlassBlur.Run(pixels, spare, w, h, blurred / Shrink);
                    await _dispatcher.InvokeAsync(() => { if (!_closed) _show(pixels, w, h, where); }, DispatcherPriority.Render);
                }
                await Task.Delay(Math.Max(1, (same > Quiet ? SlowPace : Pace) - (int)(Environment.TickCount64 - started)));
            }
        }
        catch (Exception) when (_closed) { }
        catch (Exception)
        {
            Failed = true;
            _device = null;
        }
        finally { if (_closed) GenieCapture.Trim(_device); } // o ultimo quadro so e solto aqui
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed) return;
            _closed = true;
            _latest?.Dispose(); // antes da fila: ver GenieCapture.Dispose
            _latest = null;
            _session?.Dispose();
            _pool?.Dispose();
            GenieCapture.Trim(_device);
            if (_arrived.CurrentCount == 0) _arrived.Release(); // solta o laco, que ve _closed e termina
        }
        foreach (var m in _mirrors) if (m.Thumb != 0) Native.EndMirror(m.Thumb);
        _mirrors.Clear();
        _window.Dispose();
    }
}
