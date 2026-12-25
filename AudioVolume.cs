using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>Volume da saida de som padrao. Busca o dispositivo a cada uso, entao acompanha trocas de fone/caixa.</summary>
public static partial class AudioVolume
{
    /// <summary>O volume ou a saida mudou por aqui.</summary>
    public static event Action? Changed;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int states, out IMMDeviceCollection? devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object? result);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore? store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string? id);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        void GetChannelCount(); void SetMasterVolumeLevel();
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, IntPtr context);
        void GetMasterVolumeLevel();
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        void SetChannelVolumeLevel(); void SetChannelVolumeLevelScalar(); void GetChannelVolumeLevel(); void GetChannelVolumeLevelScalar();
        [PreserveSig] int SetMute(int mute, IntPtr context);
        [PreserveSig] int GetMute(out int mute);
    }

    static void With(Action<IAudioEndpointVolume> action)
    {
        var enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
        IMMDevice? device = null;
        object? endpoint = null;
        try
        {
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) != 0 || device is null) return;
            var iid = typeof(IAudioEndpointVolume).GUID;
            if (device.Activate(ref iid, 23, IntPtr.Zero, out endpoint) == 0 && endpoint is IAudioEndpointVolume v) action(v);
        }
        finally
        {
            if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
            if (device is not null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    /// <summary>null quando nao ha saida de som.</summary>
    public static (double Level, bool Muted)? Get()
    {
        (double, bool)? result = null;
        With(v => { if (v.GetMasterVolumeLevelScalar(out var l) == 0 && v.GetMute(out var m) == 0) result = (l, m != 0); });
        return result;
    }

    public static void Set(double level)
    {
        With(v =>
        {
            v.SetMasterVolumeLevelScalar((float)Math.Clamp(level, 0, 1), IntPtr.Zero);
            if (level > 0) v.SetMute(0, IntPtr.Zero);
        });
        Changed?.Invoke();
    }

    public static void ToggleMute()
    {
        With(v => { if (v.GetMute(out var m) == 0) v.SetMute(m == 0 ? 1 : 0, IntPtr.Zero); });
        Changed?.Invoke();
    }
}
