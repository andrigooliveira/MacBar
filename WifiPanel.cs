using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Windows.Devices.Radios;

namespace MacBar;

/// <summary>Redes sem fio: ligar, conectar com senha, desconectar e esquecer.</summary>
public sealed class WifiPanel : StackPanel
{
    readonly CheckBox _switch;
    readonly StackPanel _list = new();
    readonly TextBlock _message = Kit.Text("", 12, dim: true);
    List<WifiNetwork> _networks = [];
    string? _key, _selected, _connecting, _failed;
    bool _asking, _reading, _switching, _automatic = true;

    public WifiPanel(bool back = false)
    {
        Width = Kit.PanelWidth;
        _switch = Kit.Switch("Wi-Fi", true, Switch);
        _message.TextWrapping = TextWrapping.Wrap;
        Say("");
        Children.Add(Kit.Header("Wi-Fi", back, Kit.Round("\uE72C", "Procurar redes", Scan, 26), _switch));
        Children.Add(Kit.Divider());
        Children.Add(_message);
        Children.Add(Kit.Scroll(_list, 400));
        Children.Add(Kit.Divider());
        Children.Add(Kit.Item("Ajustes de Wi-Fi…", () => Kit.Open(this, "ms-settings:network-wifi")));
        Kit.Every(this, 3, Refresh);
        Scan();
    }

    async void Switch(bool on)
    {
        _asking = false;
        _selected = null;
        _switching = true;
        try
        {
            await Radios.Set(RadioKind.WiFi, on);
            await Task.Delay(500);
        }
        finally { _switching = false; }
        Scan();
    }

    async void Scan()
    {
        Refresh();
        await Task.Run(() => Wlan.Scan()); // o resultado chega em alguns segundos, nas proximas leituras
    }

    async void Refresh()
    {
        if (_reading || _switching) return;
        _reading = true;
        try
        {
            var (wifi, _, _) = await Radios.Read();
            var (state, networks) = await Task.Run(() => Wlan.Read());
            if (_switching) return;
            _switch.IsEnabled = wifi is not null;
            _switch.IsChecked = wifi == true;
            _networks = wifi == false ? [] : networks;
            var net = SystemStatus.Network();
            Say(wifi == false ? "O Wi-Fi está desligado."
                : state == WifiState.NoAdapter ? "Este PC não tem uma placa de Wi-Fi."
                : state == WifiState.Denied ? "O Windows só mostra as redes com a localização liberada para os programas."
                : state == WifiState.Unavailable ? "O Wi-Fi não respondeu. Tente procurar de novo."
                : _networks.Count == 0 ? "Procurando redes…"
                : net.Kind == NetworkKind.Ethernet ? $"Usando a internet pelo cabo: {net.Name}" : "");
            if (_asking) return; // nao mexe na lista com a senha sendo digitada
            Draw(state == WifiState.Denied && wifi != false);
        }
        finally { _reading = false; }
    }

    void Say(string text)
    {
        _message.Text = text;
        _message.Visibility = text == "" ? Visibility.Collapsed : Visibility.Visible;
        _message.Margin = new(6, 0, 6, 6);
    }

    void Draw(bool denied = false)
    {
        var key = $"{denied}|{_selected}|{_connecting}|{_failed}|{_asking}|" + string.Join('\n', _networks.Select(n => $"{n.Name}|{n.Bars}|{n.Known}|{n.Connected}"));
        if (key == _key) return;
        _key = key;
        _list.Children.Clear();
        if (denied) _list.Children.Add(Kit.Item("Liberar a localização…", () => Kit.Open(this, "ms-settings:privacy-location")));
        Group(_networks.Count(n => n.Known) > 1 ? "Redes Conhecidas" : "Rede Conhecida", _networks.Where(n => n.Known));
        Group("Outras Redes", _networks.Where(n => !n.Known));
    }

    void Group(string title, IEnumerable<WifiNetwork> networks)
    {
        var rows = networks.Select(Item).ToList();
        if (rows.Count == 0) return;
        var section = Kit.Section(title);
        if (_list.Children.Count > 0) section.Margin = new(6, 8, 0, 3);
        _list.Children.Add(section);
        foreach (var row in rows) _list.Children.Add(row);
    }

    FrameworkElement Item(WifiNetwork n)
    {
        var signal = n.Bars switch { 1 => "\uE872", 2 => "\uE873", 3 => "\uE874", _ => "\uE701" };
        var status = n.Name == _connecting ? "Conectando…"
            : n.Name == _failed ? (n.Known ? "Não conectou. Se a senha mudou, esqueça a rede e tente de novo." : "Não conectou. Confira a senha.")
            : n.Connected ? "Conectado"
            : n.Secure ? "" : "Aberta: outras pessoas podem ver o que você envia";
        var right = new List<UIElement>();
        if (n.Secure) right.Add(Kit.Glyph("\uE72E", 11));
        if (n.Known)
        {
            Button? more = null;
            more = Kit.Round("\uE712", "Opções de " + n.Name, () => Options(more!, n), 24);
            right.Add(more);
        }
        var row = Kit.Entry(signal, n.Connected, n.Name, status, () => Pick(n), [.. right]);
        if (!_asking || n.Name != _selected) return row;
        var card = Kit.Card(new StackPanel { Children = { row, Password(n) } });
        card.Padding = new(0);
        return card;
    }

    /// <summary>Um clique conecta; so pede algo quando a rede e nova e tem senha.</summary>
    void Pick(WifiNetwork n)
    {
        if (n.Connected || _connecting is not null) return;
        if (!n.Known && !n.Simple) { Kit.Open(this, "ms-availablenetworks:"); return; }
        _failed = null;
        if (n.Known || !NeedsPassword(n)) { Connect(n, ""); return; }
        (_selected, _asking) = (n.Name, true);
        Draw();
    }

    void Options(Button from, WifiNetwork n)
    {
        var menu = new ContextMenu();
        if (n.Connected) menu.Add("close", "Desconectar", () => Do(Wlan.Disconnect));
        else menu.Add("wifi", "Conectar", () => Pick(n));
        menu.Add("info", "Propriedades…", () => Kit.Open(this, "ms-settings:network-wifi"));
        menu.AddSeparator();
        menu.Add("trash", "Esquecer Esta Rede", () => Do(() => Wlan.Forget(n.Profile)));
        Kit.Drop(from, menu);
    }

    static StackPanel Buttons(params UIElement[] buttons)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(8, 4, 8, 10) };
        foreach (var b in buttons) p.Children.Add(b);
        return p;
    }

    static bool NeedsPassword(WifiNetwork n) => n.Secure && Wlan.AuthName(n.Auth) != "OWE";

    FrameworkElement Password(WifiNetwork n)
    {
        var box = new PasswordBox { Margin = new(10, 4, 8, 4) };
        box.SetResourceReference(StyleProperty, "PasswordField");
        AutomationProperties.SetName(box, "Senha da rede " + n.Name);
        var go = Kit.Plain("Conectar", () => Connect(n, box.Password));
        go.IsEnabled = false;
        box.PasswordChanged += (_, _) => go.IsEnabled = box.Password.Length is >= 8 and <= 64;
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter && go.IsEnabled) Connect(n, box.Password); };
        box.Loaded += (_, _) => box.Focus();
        var automatic = Kit.Line(null, Kit.Text("Conectar automaticamente", 12), Kit.Switch("Conectar automaticamente", _automatic, on => _automatic = on));
        automatic.Margin = new(10, 4, 6, 2);
        var label = Kit.Text("Senha da rede", 12);
        label.Margin = new(10, 2, 8, 0);
        return new StackPanel { Children = { label, box, automatic, Buttons(Kit.Plain("Cancelar", () => { _asking = false; Draw(); }), go) } };
    }

    async void Do(Action action)
    {
        await Task.Run(action);
        await Task.Delay(700);
        _selected = null;
        Refresh();
    }

    async void Connect(WifiNetwork n, string password)
    {
        if (_connecting is not null) return;
        _asking = false;
        _failed = null;
        _connecting = n.Name;
        Draw();
        var automatic = _automatic && password != ""; // rede aberta nao: ela pode ser imitada
        var ok = await Task.Run(() => Wlan.Connect(n, password, automatic));
        _connecting = null;
        _failed = ok ? null : n.Name;
        _selected = ok ? null : n.Name;
        Draw();
        Refresh();
    }
}
