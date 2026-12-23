using System.Runtime.InteropServices;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace MacBar;

/// <summary>Liga e desliga Wi-Fi e Bluetooth.</summary>
public static class Radios
{
    static List<RadioKind> _beforeAirplane = [];

    static async Task<IReadOnlyList<Radio>> All()
    {
        try { return await Radio.GetRadiosAsync(); }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>Cada um: null quando o PC nao tem. Airplane: tudo desligado.</summary>
    public static async Task<(bool? Wifi, bool? Bluetooth, bool? Airplane)> Read()
    {
        var all = await All();
        bool? On(RadioKind kind) => all.FirstOrDefault(r => r.Kind == kind) is { } r ? r.State == RadioState.On : null;
        return (On(RadioKind.WiFi), On(RadioKind.Bluetooth), all.Count == 0 ? null : all.All(r => r.State != RadioState.On));
    }

    public static async Task Set(RadioKind kind, bool on) => await Set(r => r.Kind == kind, on);

    static async Task Set(Func<Radio, bool> which, bool on)
    {
        try
        {
            if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed) return;
            foreach (var radio in (await All()).Where(which)) await radio.SetStateAsync(on ? RadioState.On : RadioState.Off);
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { }
    }

    /// <summary>O Windows nao abre o modo aviao dele a outros programas; o efeito e o mesmo: desliga tudo e depois religa o que estava ligado.</summary>
    public static async Task SetAirplane(bool on)
    {
        if (on)
        {
            _beforeAirplane = [.. (await All()).Where(r => r.State == RadioState.On).Select(r => r.Kind)];
            await Set(_ => true, false);
            return;
        }
        var back = _beforeAirplane;
        await Set(r => back.Count == 0 || back.Contains(r.Kind), true);
    }

    /// <summary>Nome do aparelho Bluetooth conectado, ou null.</summary>
    public static async Task<string?> BluetoothDevice()
    {
        try
        {
            string[] selectors =
            [
                Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected),
                BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)
            ];
            foreach (var selector in selectors)
                if ((await DeviceInformation.FindAllAsync(selector)).FirstOrDefault(d => d.Name != "") is { } device) return device.Name;
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { }
        return null;
    }
}
