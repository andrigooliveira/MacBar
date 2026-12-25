using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace MacBar;

/// <param name="Container">Identifica o aparelho em todo o Windows, inclusive no som.</param>
public record PairedDevice(string Name, Guid Container, bool Connected, string Glyph, int? Battery)
{
    const string IsConnected = "System.Devices.Aep.IsConnected", ContainerId = "System.Devices.Aep.ContainerId",
        Major = "System.Devices.Aep.Bluetooth.Cod.Major", Minor = "System.Devices.Aep.Bluetooth.Cod.Minor",
        NodeContainer = "System.Devices.ContainerId", BatteryLevel = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    /// <summary>Fone, caixa de som ou controle de jogo.</summary>
    public bool Entertains => Glyph is "\uE7F5" or "\uE7F6" or "\uE7FC";

    /// <summary>Os pareados, com os conectados primeiro.</summary>
    public static async Task<List<PairedDevice>> All()
    {
        var list = new Dictionary<Guid, PairedDevice>(); // um aparelho pode aparecer como classico e como LE
        try
        {
            var batteries = await Batteries();
            string[] selectors = [BluetoothDevice.GetDeviceSelectorFromPairingState(true), BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)];
            foreach (var selector in selectors)
                foreach (var d in await DeviceInformation.FindAllAsync(selector, [IsConnected, ContainerId, Major, Minor]))
                {
                    if (string.IsNullOrWhiteSpace(d.Name)) continue;
                    var id = Value(d, ContainerId) is Guid g ? g : Guid.NewGuid();
                    var connected = Value(d, IsConnected) is true;
                    if (list.TryGetValue(id, out var same) && (same.Connected || !connected)) continue;
                    list[id] = new(d.Name, id, connected, GlyphFor(Number(Value(d, Major)), Number(Value(d, Minor))),
                        batteries.TryGetValue(id, out var level) ? level : null);
                }
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or ArgumentException) { }
        return [.. list.Values.OrderByDescending(d => d.Connected).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    static object? Value(DeviceInformation d, string name) => d.Properties.TryGetValue(name, out var v) ? v : null;
    static int Number(object? v) => v is IConvertible c ? c.ToInt32(null) : 0;

    static async Task<Dictionary<Guid, int>> Batteries()
    {
        var levels = new Dictionary<Guid, int>();
        var nodes = await DeviceInformation.FindAllAsync("System.Devices.DeviceInstanceId:~<\"BTH\"", [BatteryLevel, NodeContainer], DeviceInformationKind.Device);
        foreach (var n in nodes)
            if (Value(n, BatteryLevel) is { } level && Value(n, NodeContainer) is Guid id) levels[id] = Number(level);
        return levels;
    }

    /// <summary>Pela classe que o aparelho anuncia.</summary>
    static string GlyphFor(int major, int minor) => major switch
    {
        1 => "\uE7F8", // computador
        2 => "\uE8EA", // celular
        4 => minor is 5 or 7 ? "\uE7F5" : "\uE7F6", // caixa de som ou fone
        5 => (minor & 0x10) != 0 ? "\uE92E" : (minor & 0x20) != 0 ? "\uE962" : "\uE7FC", // teclado, mouse ou controle
        _ => "\uE702"
    };
}

/// <summary>Aparelhos pareados: um clique conecta ou desconecta.</summary>
public sealed class BluetoothPanel : StackPanel
{
    readonly CheckBox _switch;
    readonly StackPanel _list = new();
    readonly TextBlock _section = Kit.Section(Tr("Dispositivos"));
    readonly Dictionary<Guid, string> _notes = [];
    List<PairedDevice> _devices = [];
    string? _key;
    Guid? _busy;
    bool? _on;
    bool _reading, _switching;

    public BluetoothPanel(bool back = false)
    {
        Width = Kit.PanelWidth;
        _switch = Kit.Switch(Tr("Bluetooth"), true, Switch);
        Children.Add(Kit.Header(Tr("Bluetooth"), back, _switch));
        Children.Add(Kit.Divider());
        Children.Add(_section);
        Children.Add(Kit.Scroll(_list, 380));
        Children.Add(Kit.Divider());
        Children.Add(Kit.Item(Tr("Adicionar Dispositivo…"), () => Kit.Open(this, "ms-settings:bluetooth")));
        Children.Add(Kit.Item(Tr("Ajustes de Bluetooth…"), () => Kit.Open(this, "ms-settings:bluetooth")));
        Kit.Every(this, 3, Refresh);
    }

    async void Switch(bool on)
    {
        _switching = true;
        try
        {
            await Radios.Set(RadioKind.Bluetooth, on);
            await Task.Delay(600);
        }
        finally { _switching = false; }
        Refresh();
    }

    async void Refresh()
    {
        if (_reading || _switching) return;
        _reading = true;
        try
        {
            var (_, bluetooth, _) = await Radios.Read();
            var devices = bluetooth == true ? await PairedDevice.All() : [];
            if (_switching) return;
            _on = bluetooth;
            _devices = devices;
            _switch.IsEnabled = _on is not null;
            _switch.IsChecked = _on == true;
            Draw();
        }
        finally { _reading = false; }
    }

    void Draw()
    {
        var key = $"{_on}|{_busy}|" + string.Join('\n', _devices) + string.Join('\n', _notes);
        if (key == _key) return;
        _key = key;
        _section.Text = _on switch
        {
            null => Tr("Este PC não tem Bluetooth"),
            false => Tr("O Bluetooth está desligado"),
            _ => _devices.Count == 0 ? Tr("Nenhum dispositivo pareado") : Tr("Dispositivos")
        };
        _list.Children.Clear();
        foreach (var d in _devices)
        {
            var status = d.Container == _busy ? (d.Connected ? Tr("Desconectando…") : Tr("Conectando…"))
                : _notes.TryGetValue(d.Container, out var note) ? note
                : d.Connected ? Tr("Conectado") : "";
            // Desligado, o Windows ainda guarda a ultima bateria, que ja nao vale.
            UIElement[] battery = d is { Connected: true, Battery: { } level } ? [Kit.Text($"{level}%", 11, dim: true)] : [];
            _list.Children.Add(Kit.Entry(d.Glyph, d.Connected, d.Name, status, () => Change(d), battery));
        }
    }

    async void Change(PairedDevice device)
    {
        if (_busy is not null) return;
        _busy = device.Container;
        _notes.Remove(device.Container);
        Draw();
        var connect = !device.Connected;
        var asked = await Task.Run(() => AudioVolume.ConnectBluetooth(device.Container, connect));
        var done = false;
        for (var i = 0; asked && !done && i < 12; i++)
        {
            await Task.Delay(1000);
            _devices = await PairedDevice.All();
            done = _devices.Any(d => d.Container == device.Container && d.Connected == connect);
        }
        _busy = null;
        // Teclados, mouses e controles se conectam sozinhos: o Windows so aceita este pedido para audio.
        if (!asked) _notes[device.Container] = connect ? Tr("Ligue o aparelho para ele se conectar") : Tr("Desligue o aparelho para desconectar");
        else if (!done) _notes[device.Container] = connect ? Tr("Não conectou. Ele está ligado e por perto?") : Tr("Não desconectou");
        Draw();
        Refresh();
    }
}
