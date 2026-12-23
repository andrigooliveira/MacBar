using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace MacBar;

/// <param name="Profile">Nome do perfil salvo no Windows, ou vazio se a rede e nova.</param>
public record WifiNetwork(string Name, byte[] Ssid, int Signal, bool Secure, int Auth, int Cipher, string Profile, bool Connected)
{
    public bool Known => Profile != "";
    public int Bars => Signal switch { < 25 => 1, < 50 => 2, < 75 => 3, _ => 4 };
    /// <summary>As demais (empresa, WEP) pedem usuario ou certificado e ficam com o painel do Windows.</summary>
    public bool Simple => !Secure || Wlan.AuthName(Auth) is not null;
}

public enum WifiState { Ready, NoAdapter, Denied, Unavailable }

/// <summary>Redes sem fio pela API do Windows. As chamadas podem demorar: usar fora da thread da tela.</summary>
public static class Wlan
{
    const int NetworkSize = 628, InterfaceSize = 532, ListHeader = 8;

    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version, IntPtr reserved, out int negotiated, out IntPtr handle);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr handle, IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanGetAvailableNetworkList(IntPtr handle, ref Guid adapter, int flags, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanScan(IntPtr handle, ref Guid adapter, IntPtr ssid, IntPtr data, IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern int WlanConnect(IntPtr handle, ref Guid adapter, ref CONNECTION parameters, IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern int WlanDisconnect(IntPtr handle, ref Guid adapter, IntPtr reserved);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
    static extern int WlanSetProfile(IntPtr handle, ref Guid adapter, int flags, string xml, string? security, bool overwrite, IntPtr reserved, out int reason);
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)] static extern int WlanDeleteProfile(IntPtr handle, ref Guid adapter, string name, IntPtr reserved);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr memory);

    [StructLayout(LayoutKind.Sequential)]
    struct CONNECTION
    {
        public int Mode;
        [MarshalAs(UnmanagedType.LPWStr)] public string Profile;
        public IntPtr Ssid, Bssids;
        public int BssType, Flags;
    }

    /// <summary>Abre a API e escolhe a primeira placa. status: codigo de erro do Windows, ou -1 sem placa.</summary>
    static T With<T>(Func<IntPtr, Guid, int, T> action, Func<int, T> failed)
    {
        var status = WlanOpenHandle(2, IntPtr.Zero, out _, out var handle);
        if (status != 0) return failed(-1); // servico de Wi-Fi parado, como em um PC sem placa
        try
        {
            status = WlanEnumInterfaces(handle, IntPtr.Zero, out var list);
            if (status != 0) return failed(status);
            Guid adapter;
            int state;
            try
            {
                if (Marshal.ReadInt32(list) == 0) return failed(-1);
                adapter = Marshal.PtrToStructure<Guid>(list + ListHeader);
                state = Marshal.ReadInt32(list + ListHeader + InterfaceSize - 4);
            }
            finally { WlanFreeMemory(list); }
            return action(handle, adapter, state);
        }
        finally { WlanCloseHandle(handle, IntPtr.Zero); }
    }

    /// <summary>A conectada primeiro e depois as de sinal mais forte.</summary>
    public static (WifiState State, List<WifiNetwork> Networks) Read() => With<(WifiState, List<WifiNetwork>)>((handle, adapter, _) =>
    {
        const int accessDenied = 5;
        var status = WlanGetAvailableNetworkList(handle, ref adapter, 0, IntPtr.Zero, out var list);
        if (status != 0) return (status == accessDenied ? WifiState.Denied : WifiState.Unavailable, []);
        try
        {
            var all = Enumerable.Range(0, Marshal.ReadInt32(list)).Select(i => Parse(list + ListHeader + i * NetworkSize)).Where(n => n.Name != "");
            // O Windows repete a rede conhecida: uma vez com o perfil e outra sem.
            return (WifiState.Ready, [.. all.GroupBy(n => n.Name)
                .Select(g => g.OrderByDescending(n => n.Connected).ThenByDescending(n => n.Known).ThenByDescending(n => n.Signal).First())
                .OrderByDescending(n => n.Connected).ThenByDescending(n => n.Signal)]);
        }
        finally { WlanFreeMemory(list); }
    }, status => (status == -1 ? WifiState.NoAdapter : WifiState.Unavailable, []));

    static WifiNetwork Parse(IntPtr p)
    {
        const int connected = 1;
        var ssid = new byte[Math.Clamp(Marshal.ReadInt32(p + 512), 0, 32)];
        Marshal.Copy(p + 516, ssid, 0, ssid.Length);
        return new(Encoding.UTF8.GetString(ssid).Trim('\0'), ssid, Marshal.ReadInt32(p + 604), Marshal.ReadInt32(p + 608) != 0,
            Marshal.ReadInt32(p + 612), Marshal.ReadInt32(p + 616), Marshal.PtrToStringUni(p) ?? "", (Marshal.ReadInt32(p + 620) & connected) != 0);
    }

    public static void Scan() => With((handle, adapter, _) => WlanScan(handle, ref adapter, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero), e => e);
    public static void Disconnect() => With((handle, adapter, _) => WlanDisconnect(handle, ref adapter, IntPtr.Zero), e => e);
    public static void Forget(string profile) => With((handle, adapter, _) => WlanDeleteProfile(handle, ref adapter, profile, IntPtr.Zero), e => e);

    /// <summary>Conecta e espera o resultado. Em uma rede nova salva o perfil, e o apaga se nao der certo.</summary>
    public static bool Connect(WifiNetwork network, string password, bool automatic)
    {
        var profile = network.Known ? network.Profile : network.Name;
        var started = With((handle, adapter, _) =>
        {
            if (!network.Known)
            {
                var status = WlanSetProfile(handle, ref adapter, 0, ProfileXml(network, password, automatic), null, true, IntPtr.Zero, out var _);
                if (status != 0) return status;
            }
            const int infrastructure = 1;
            var parameters = new CONNECTION { Profile = profile, BssType = infrastructure };
            return WlanConnect(handle, ref adapter, ref parameters, IntPtr.Zero);
        }, e => e) == 0;
        if (started && WaitFor(network.Name)) return true;
        if (!network.Known) Forget(profile);
        return false;
    }

    static bool WaitFor(string name)
    {
        const int connected = 1, disconnected = 4;
        var start = Environment.TickCount64;
        while (Environment.TickCount64 - start < 25000)
        {
            Thread.Sleep(500);
            if (Read().Networks.Any(n => n.Connected && n.Name == name)) return true;
            // Nos primeiros segundos ainda aparece o estado anterior.
            if (Environment.TickCount64 - start > 6000 && With((_, _, state) => state, _ => disconnected) is connected or disconnected)
                return Read().Networks.Any(n => n.Connected && n.Name == name);
        }
        return false;
    }

    internal static string? AuthName(int auth) => auth switch { 4 => "WPAPSK", 7 => "WPA2PSK", 9 => "WPA3SAE", 10 => "OWE", _ => null };

    static string ProfileXml(WifiNetwork n, string password, bool automatic)
    {
        const int tkip = 2, owe = 10;
        var auth = AuthName(n.Auth) ?? "open";
        var cipher = auth == "open" ? "none" : n.Cipher == tkip ? "TKIP" : "AES";
        var name = SecurityElement.Escape(n.Name);
        var kind = password.Length == 64 ? "networkKey" : "passPhrase";
        var key = auth == "open" || n.Auth == owe ? ""
            : $"<sharedKey><keyType>{kind}</keyType><protected>false</protected><keyMaterial>{SecurityElement.Escape(password)}</keyMaterial></sharedKey>";
        return $"""
            <?xml version="1.0"?>
            <WLANProfile xmlns="http://www.microsoft.com/networking/WLAN/profile/v1">
              <name>{name}</name>
              <SSIDConfig><SSID><hex>{Convert.ToHexString(n.Ssid)}</hex><name>{name}</name></SSID></SSIDConfig>
              <connectionType>ESS</connectionType>
              <connectionMode>{(automatic ? "auto" : "manual")}</connectionMode>
              <MSM><security>
                <authEncryption><authentication>{auth}</authentication><encryption>{cipher}</encryption><useOneX>false</useOneX></authEncryption>{key}
              </security></MSM>
            </WLANProfile>
            """;
    }
}
