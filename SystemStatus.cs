using System.Runtime.InteropServices;
using Windows.Networking.Connectivity;

namespace MacBar;

public enum NetworkKind { None, Ethernet, Wifi }

/// <summary>Bateria, rede e acoes de energia.</summary>
public static class SystemStatus
{
    [StructLayout(LayoutKind.Sequential)]
    struct POWER { public byte AcLine, BatteryFlag, Percent, Saver; public int Life, FullLife; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("powrprof.dll")] static extern byte SetSuspendState(byte hibernate, byte force, byte disableWake);

    public static void Sleep() => SetSuspendState(0, 0, 0);

    public static bool EnergySaver() => GetSystemPowerStatus(out var p) && p.Saver == 1;

    /// <summary>null quando o PC nao tem bateria.</summary>
    public static (int Percent, bool Charging)? Battery()
    {
        const int noBattery = 128, unknown = 255;
        if (!GetSystemPowerStatus(out var p) || p.BatteryFlag == unknown || (p.BatteryFlag & noBattery) != 0 || p.Percent > 100) return null;
        return (p.Percent, p.AcLine == 1);
    }

    /// <summary>Bars vai de 0 a 5 e so vale para Wi-Fi.</summary>
    public static (NetworkKind Kind, string Name, int Bars) Network()
    {
        try
        {
            var profile = NetworkInformation.GetInternetConnectionProfile();
            if (profile is null) return (NetworkKind.None, Tr("Sem conexão"), 0);
            return profile.IsWlanConnectionProfile
                ? (NetworkKind.Wifi, profile.ProfileName, profile.GetSignalBars() ?? 5)
                : (NetworkKind.Ethernet, profile.ProfileName, 0);
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { return (NetworkKind.None, Tr("Sem conexão"), 0); }
    }
}
