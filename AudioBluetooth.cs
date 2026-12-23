using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>Conecta e desconecta fones e caixas Bluetooth, pelo mesmo comando que o painel de som do Windows manda ao driver.</summary>
public static partial class AudioVolume
{
    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology
    {
        void GetConnectorCount();
        [PreserveSig] int GetConnector(int index, out IConnector? connector);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        void GetKind(); void GetDataFlow(); void ConnectTo(); void Disconnect(); void IsConnected(); void GetConnectedTo(); void GetConnectorIdConnectedTo();
        [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string? id);
    }

    [StructLayout(LayoutKind.Sequential)] struct KSPROPERTY { public Guid Set; public uint Id, Flags; }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl
    {
        [PreserveSig] int KsProperty(ref KSPROPERTY property, int propertySize, IntPtr data, int dataSize, out int returned);
    }

    /// <summary>container identifica o aparelho em todo o Windows. false se ele nao e de audio ou nao aceitou o pedido.</summary>
    public static bool ConnectBluetooth(Guid container, bool connect)
    {
        const int allFlows = 2, activeOrUnplugged = 1 | 8;
        var done = false;
        var enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
        IMMDeviceCollection? all = null;
        try
        {
            if (enumerator.EnumAudioEndpoints(allFlows, activeOrUnplugged, out all) != 0 || all is null) return false;
            all.GetCount(out var count);
            for (var i = 0; i < count; i++)
            {
                if (all.Item(i, out var device) != 0 || device is null) continue;
                try { if (ContainerOf(device) == container && Ask(enumerator, device, connect)) done = true; }
                finally { Free(device); }
            }
        }
        finally
        {
            Free(all);
            Free(enumerator);
        }
        return done;
    }

    static Guid ContainerOf(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) != 0 || store is null) return Guid.Empty;
        try
        {
            const int guid = 72;
            var key = new PROPERTYKEY { Id = new("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"), Pid = 2 };
            if (store.GetValue(ref key, out var v) != 0) return Guid.Empty;
            var id = v.Type == guid ? Marshal.PtrToStructure<Guid>(v.Value) : Guid.Empty;
            PropVariantClear(ref v);
            return id;
        }
        finally { Free(store); }
    }

    static bool Ask(IMMDeviceEnumerator enumerator, IMMDevice endpoint, bool connect)
    {
        object? topology = null, control = null;
        IConnector? connector = null;
        IMMDevice? driver = null;
        try
        {
            var iid = typeof(IDeviceTopology).GUID;
            if (endpoint.Activate(ref iid, 23, IntPtr.Zero, out topology) != 0 || topology is not IDeviceTopology t) return false;
            if (t.GetConnector(0, out connector) != 0 || connector is null) return false;
            if (connector.GetDeviceIdConnectedTo(out var id) != 0 || id is null) return false;
            if (enumerator.GetDevice(id, out driver) != 0 || driver is null) return false;
            iid = typeof(IKsControl).GUID;
            if (driver.Activate(ref iid, 23, IntPtr.Zero, out control) != 0 || control is not IKsControl ks) return false;
            const uint reconnect = 0, disconnect = 1, get = 1;
            var property = new KSPROPERTY { Set = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"), Id = connect ? reconnect : disconnect, Flags = get };
            return ks.KsProperty(ref property, Marshal.SizeOf<KSPROPERTY>(), IntPtr.Zero, 0, out _) == 0;
        }
        finally
        {
            Free(control);
            Free(driver);
            Free(connector);
            Free(topology);
        }
    }
}
