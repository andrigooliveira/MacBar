using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace MacBar;

/// <summary>
/// Desfoque com o canto que a prateleira tiver. O desfoque comum do Windows so conhece o canto de 8 px e ignora recortes na janela;
/// este e feito pelo compositor do Windows, que recorta em qualquer curva.
/// </summary>
sealed class BackdropGlass : IDisposable
{
    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopInterop { void CreateDesktopWindowTarget(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool topmost, out IntPtr target); }
    [StructLayout(LayoutKind.Sequential)] struct QueueOptions { public int Size, Thread, Apartment; }
    [DllImport("CoreMessaging.dll", PreserveSig = false)] static extern void CreateDispatcherQueueController(QueueOptions options, out IntPtr controller);
    [DllImport("dwmapi.dll", PreserveSig = false)] static extern void DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);

    static IntPtr _queue; // o compositor precisa de uma fila na thread; vale para o app todo

    readonly Compositor _compositor;
    readonly DesktopWindowTarget _target;
    readonly ContainerVisual _root;
    readonly CompositionRoundedRectangleGeometry _shape;
    readonly CompositionColorBrush _tint;

    public BackdropGlass(IntPtr window)
    {
        const int hostBackdrop = 17;
        var on = 1;
        DwmSetWindowAttribute(window, hostBackdrop, ref on, sizeof(int)); // Windows 11; no 10 lanca erro
        if (_queue == IntPtr.Zero && Windows.System.DispatcherQueue.GetForCurrentThread() is null)
            CreateDispatcherQueueController(new QueueOptions { Size = Marshal.SizeOf<QueueOptions>(), Thread = 2, Apartment = 0 }, out _queue);

        _compositor = new Compositor();
        _compositor.As<IDesktopInterop>().CreateDesktopWindowTarget(window, true, out var target);
        _target = DesktopWindowTarget.FromAbi(target);
        Marshal.Release(target);
        _root = _compositor.CreateContainerVisual();
        _shape = _compositor.CreateRoundedRectangleGeometry();
        _root.Clip = _compositor.CreateGeometricClip(_shape);
        _tint = _compositor.CreateColorBrush();
        foreach (CompositionBrush brush in new CompositionBrush[] { _compositor.CreateHostBackdropBrush(), _tint })
        {
            var layer = _compositor.CreateSpriteVisual();
            layer.RelativeSizeAdjustment = Vector2.One;
            layer.Brush = brush;
            _root.Children.InsertAtTop(layer);
        }
        _target.Root = _root;
        Paint();
    }

    public void Paint() => _tint.Color = Theme.IsLight ? Windows.UI.Color.FromArgb(0x40, 0xF5, 0xF5, 0xF5) : Windows.UI.Color.FromArgb(0x40, 0x1E, 0x1E, 0x20);

    public void Shape(int width, int height, float corner)
    {
        _root.Size = _shape.Size = new Vector2(width, height);
        _shape.CornerRadius = new Vector2(corner);
    }

    public void Dispose()
    {
        _target.Dispose();
        _compositor.Dispose();
    }
}
