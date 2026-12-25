using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>Avisa na hora quando o volume muda, inclusive pelas teclas do teclado.</summary>
public static partial class AudioVolume
{
    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolumeCallback { [PreserveSig] int OnNotify(IntPtr data); }

    sealed class Ear : IAudioEndpointVolumeCallback
    {
        public int OnNotify(IntPtr data) { Heard?.Invoke(); return 0; }
    }

    static readonly Ear Listener = new();
    static IAudioEndpointVolume? _watched;

    /// <summary>A saida que esta sendo ouvida; muda ao ligar um fone.</summary>
    public static string WatchedId { get; private set; } = "";

    /// <summary>Chega fora da thread da tela.</summary>
    public static event Action? Heard;

    /// <summary>Passa a ouvir a saida padrao. Chamar de tempos em tempos: ela pode trocar.</summary>
    public static void Watch()
    {
        var enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
        IMMDevice? device = null;
        try
        {
            string? id = null;
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) == 0) device?.GetId(out id);
            if ((id ?? "") == WatchedId) return;
            Unwatch();
            if (device is null || id is null) return;
            var iid = typeof(IAudioEndpointVolume).GUID;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out var endpoint) != 0 || endpoint is not IAudioEndpointVolume v) return;
            if (v.RegisterControlChangeNotify(Listener) != 0) { Free(endpoint); return; }
            _watched = v;
            WatchedId = id;
        }
        finally
        {
            Free(device);
            Free(enumerator);
        }
    }

    public static void Unwatch()
    {
        WatchedId = "";
        if (_watched is not { } old) return;
        _watched = null;
        old.UnregisterControlChangeNotify(Listener);
        Free(old);
    }
}
