using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using WinRT;

namespace MacBar;

/// <summary>
/// Imagem de uma janela, tirada pela placa de video. Guarda sempre o ultimo quadro: com a fila cheia o Windows para de
/// copiar, entao manter uma captura aberta quase nao custa.
/// </summary>
public sealed class GenieCapture : IDisposable
{
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICaptureInterop { IntPtr CreateForWindow(IntPtr h, ref Guid id); }

    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, IntPtr level, IntPtr context);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr device);

    static IDirect3DDevice? _device;

    readonly Direct3D11CaptureFramePool _pool;
    readonly GraphicsCaptureSession? _session;
    readonly SemaphoreSlim _arrived = new(0);
    Direct3D11CaptureFrame? _frame;
    Windows.Graphics.SizeInt32 _size;
    bool _late, _renewed; // pode faltar uma mudanca; ja pedimos o quadro novo

    public IntPtr Window { get; }
    public bool HasImage => _frame is not null;

    public static bool Supported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) && GraphicsCaptureSession.IsSupported();

    /// <summary>Depois de uma falha da placa de video, a proxima captura comeca do zero.</summary>
    public static void Reset() { _device?.Dispose(); _device = null; }

    /// <summary>A placa so devolve o que foi solto quando alguem pede.</summary>
    internal static void Trim(IDirect3DDevice? device)
    {
        try { device?.Trim(); }
        catch (Exception e) when (e is ExternalException or InvalidOperationException) { } // a placa reiniciou: ja soltou tudo
    }

    internal static IDirect3DDevice CreateDevice()
    {
        const int hardware = 1;
        const uint bgra = 0x20, sdk = 7;
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(0, hardware, 0, bgra, 0, 0, sdk, out var d3d, 0, 0));
        IntPtr dxgi = 0, device = 0;
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3d, new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C"), out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out device));
            return MarshalInterface<IDirect3DDevice>.FromAbi(device);
        }
        finally { foreach (var p in new[] { device, dxgi, d3d }) if (p != 0) Marshal.Release(p); }
    }

    internal static GraphicsCaptureItem ItemFor(IntPtr window)
    {
        using var factory = ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem");
        var interop = (ICaptureInterop)Marshal.GetObjectForIUnknown(factory.ThisPtr);
        var id = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        var raw = interop.CreateForWindow(window, ref id);
        try { return GraphicsCaptureItem.FromAbi(raw); }
        finally { Marshal.Release(raw); }
    }

    public GenieCapture(IntPtr window)
    {
        Window = window;
        _device ??= CreateDevice();
        var item = ItemFor(window);
        _size = item.Size;
        _pool = Direct3D11CaptureFramePool.CreateFreeThreaded(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _size);
        try
        {
            _pool.FrameArrived += (_, _) => { try { _arrived.Release(); } catch (ObjectDisposedException) { } };
            _session = _pool.CreateCaptureSession(item);
            _session.IsCursorCaptureEnabled = false;
#pragma warning disable CA1416 // so roda no Windows 11: ver Supported
            _session.IsBorderRequired = false;
#pragma warning restore CA1416
            _session.StartCapture();
        }
        catch { Dispose(); throw; }
    }

    /// <summary>Fica com o quadro mais novo; true se havia um.</summary>
    public bool Refresh()
    {
        const int titleOnly = 48; // minimizada, a janela vira so a barrinha de titulo
        bool fresh = false, changed = false;
        while (_pool.TryGetNextFrame() is { } next)
        {
            var size = next.ContentSize;
            if (size.Width < 1 || size.Height <= titleOnly) { next.Dispose(); fresh = true; continue; }
            _frame?.Dispose();
            _frame = next;
            fresh = changed = true;
            if (size.Width == _size.Width && size.Height == _size.Height) continue;
            _size = size;
            Renew(); // a janela mudou de tamanho
            _renewed = false;
        }
        // Mudancas feitas com a fila cheia se perdem. Quando a janela sossega, pede um quadro novo, uma vez so.
        if (fresh) { if (_renewed) _renewed = _late = false; else _late = true; }
        else if (_late) { Renew(); _renewed = true; }
        return changed;
    }

    void Renew() => _pool.Recreate(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _size);

    public async Task<bool> WaitImage(int ms)
    {
        await _arrived.WaitAsync(ms);
        Refresh();
        return HasImage;
    }

    BitmapSource? _ready;
    Direct3D11CaptureFrame? _readyFrame;
    long _readyAt;

    /// <summary>Deixa a imagem pronta de antemao, para quando a janela fechar de repente.</summary>
    public async Task Prepare()
    {
        const int pace = 1500;
        var now = Environment.TickCount64;
        if (_frame is not { } frame || frame == _readyFrame || now - _readyAt < pace) return;
        _readyAt = now;
        if (await Read() is not { } image) return;
        (_ready, _readyFrame) = (image, frame);
    }

    /// <summary>A imagem mais nova que da para usar agora.</summary>
    public async Task<BitmapSource?> Latest() => _ready ?? await Read();

    /// <summary>Copia o quadro guardado, ja pronto para o WPF.</summary>
    public async Task<BitmapSource?> Read()
    {
        if (_frame is not { } frame) return null;
        using var surface = frame.Surface;
        using var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(surface, BitmapAlphaMode.Premultiplied);
        int w = bitmap.PixelWidth, h = bitmap.PixelHeight;
        var pixels = new byte[w * h * 4];
        bitmap.CopyToBuffer(pixels.AsBuffer());
        var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, w * 4);
        image.Freeze();
        return image;
    }

    public void Dispose()
    {
        // O quadro antes da fila: ao contrario, a placa de video fica com a memoria dos dois (uns 15 MB por janela) para sempre.
        _frame?.Dispose();
        _frame = null;
        _session?.Dispose();
        _pool.Dispose();
        Trim(_device);
        _arrived.Dispose();
    }
}
