using System.Runtime.InteropServices;
using System.Windows.Media;

namespace MacBar;

/// <summary>Saidas de som e volume de cada programa.</summary>
public static partial class AudioVolume
{
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice? device);
    }

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort Type; ushort _a, _b, _c; public IntPtr Value; IntPtr _d; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(); void GetAt();
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        void GetAudioSessionControl(); void GetSimpleAudioVolume();
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator? sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object? session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        void GetDisplayName(); void SetDisplayName(); void GetIconPath(); void SetIconPath(); void GetGroupingParam(); void SetGroupingParam();
        void RegisterNotification(); void UnregisterNotification(); void GetSessionIdentifier(); void GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out uint pid);
        [PreserveSig] int IsSystemSoundsSession(); // 0 quer dizer sim
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, IntPtr context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute(int mute, IntPtr context);
        [PreserveSig] int GetMute(out int mute);
    }

    /// <summary>Nao documentada, mas e a que o proprio Windows e os trocadores de saida usam ha anos.</summary>
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat(); void GetProcessingPeriod();
        void SetProcessingPeriod(); void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfig { }

    public record Output(string Id, string Name, bool Current);

    static void Free(object? com) { if (com is not null) Marshal.ReleaseComObject(com); }

    /// <summary>Passa por cada saida ligada.</summary>
    static void EachOutput(Action<IMMDevice, string, bool> action)
    {
        var enumerator = (IMMDeviceEnumerator)new DeviceEnumerator();
        IMMDevice? current = null;
        IMMDeviceCollection? all = null;
        try
        {
            string? currentId = null;
            if (enumerator.GetDefaultAudioEndpoint(0, 1, out current) == 0) current?.GetId(out currentId);
            const int active = 1;
            if (enumerator.EnumAudioEndpoints(0, active, out all) != 0 || all is null) return;
            all.GetCount(out var count);
            for (var i = 0; i < count; i++)
            {
                if (all.Item(i, out var device) != 0 || device is null) continue;
                try { if (device.GetId(out var id) == 0 && id is not null) action(device, id, id == currentId); }
                finally { Free(device); }
            }
        }
        finally
        {
            Free(all);
            Free(current);
            Free(enumerator);
        }
    }

    public static List<Output> Outputs()
    {
        var list = new List<Output>();
        EachOutput((device, id, current) => list.Add(new(id, NameOf(device), current)));
        return list;
    }

    static string NameOf(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) != 0 || store is null) return Tr("Saída de som");
        try
        {
            var friendlyName = new PROPERTYKEY { Id = new("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Pid = 14 };
            if (store.GetValue(ref friendlyName, out var v) != 0) return Tr("Saída de som");
            var name = v.Type == 31 ? Marshal.PtrToStringUni(v.Value) : null;
            PropVariantClear(ref v);
            return name ?? Tr("Saída de som");
        }
        finally { Free(store); }
    }

    /// <summary>Troca a saida padrao, inclusive a de chamadas.</summary>
    public static void Use(Output output)
    {
        object? config = null;
        try
        {
            config = new PolicyConfig();
            if (config is IPolicyConfig p)
                for (var role = 0; role < 3; role++) p.SetDefaultEndpoint(output.Id, role);
        }
        catch (COMException) { }
        finally { Free(config); }
        Changed?.Invoke();
    }

    /// <summary>Um programa com som aberto. Pode ter varias sessoes, que mudam juntas.</summary>
    public sealed class App : IDisposable
    {
        readonly List<object> _sessions = [];

        /// <summary>Caminho do programa, ou vazio para os sons do sistema.</summary>
        public string Exe { get; }
        public string Name { get; }
        public ImageSource? Icon { get; }

        internal App(string exe)
        {
            Exe = exe;
            if (exe == "") { Name = Tr("Sons do sistema"); return; }
            var item = new DockItem(DockItem.NormalizePath(exe));
            (Name, Icon) = (item.Name, item.Icon);
        }

        internal void Add(object session) => _sessions.Add(session);

        public double Level
        {
            get => _sessions[0] is ISimpleAudioVolume v && v.GetMasterVolume(out var level) == 0 ? level : 0;
            set { foreach (var s in _sessions) (s as ISimpleAudioVolume)?.SetMasterVolume((float)Math.Clamp(value, 0, 1), IntPtr.Zero); }
        }

        public bool Muted
        {
            get => _sessions[0] is ISimpleAudioVolume v && v.GetMute(out var mute) == 0 && mute != 0;
            set { foreach (var s in _sessions) (s as ISimpleAudioVolume)?.SetMute(value ? 1 : 0, IntPtr.Zero); }
        }

        public void Dispose()
        {
            foreach (var s in _sessions) Free(s);
            _sessions.Clear();
        }
    }

    /// <summary>Diz quais sessoes existem agora; o painel so se refaz quando isto muda.</summary>
    public static string AppsKey()
    {
        var ids = new List<string>();
        EachSession((device, exe, pid, session) => { ids.Add($"{device}|{pid}"); Free(session); });
        return string.Join('\n', ids);
    }

    /// <summary>Os programas com som, em ordem alfabetica e com os sons do sistema por ultimo. Quem chama descarta cada um.</summary>
    public static List<App> Apps()
    {
        var apps = new Dictionary<string, App>(StringComparer.OrdinalIgnoreCase);
        EachSession((_, exe, _, session) =>
        {
            if (!apps.TryGetValue(exe, out var app)) apps[exe] = app = new App(exe);
            app.Add(session);
        });
        return [.. apps.Values.OrderBy(a => a.Exe == "").ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Entrega as sessoes de todas as saidas. Quem recebe libera cada uma.</summary>
    static void EachSession(Action<string, string, uint, object> action) => EachOutput((device, id, _) =>
    {
        const int expired = 2;
        var iid = typeof(IAudioSessionManager2).GUID;
        if (device.Activate(ref iid, 23, IntPtr.Zero, out var manager) != 0) return;
        IAudioSessionEnumerator? sessions = null;
        try
        {
            if (manager is not IAudioSessionManager2 m || m.GetSessionEnumerator(out sessions) != 0 || sessions is null) return;
            sessions.GetCount(out var count);
            for (var i = 0; i < count; i++)
            {
                if (sessions.GetSession(i, out var session) != 0 || session is null) continue;
                var exe = "";
                uint pid = 0;
                var use = false;
                if (session is IAudioSessionControl2 c && c.GetState(out var state) == 0 && state != expired)
                {
                    if (c.IsSystemSoundsSession() == 0) use = true;
                    else
                    {
                        c.GetProcessId(out pid);
                        exe = Native.ExeOf(pid);
                        use = exe != "";
                    }
                }
                if (use) action(id, exe, pid, session); else Free(session);
            }
        }
        finally
        {
            Free(sessions);
            Free(manager);
        }
    });
}
