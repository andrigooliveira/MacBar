using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MacBar;

/// <summary>
/// Conversa com o mod "MacOS Minimize Animation" do Windhawk, que faz as janelas voarem ao abrir e minimizar.
/// Ele aceita docks de fora pelo protocolo do WinMac Dock: propriedades na janela da dock e duas mensagens.
/// Sem o mod, nada disto tem efeito.
/// </summary>
public partial class Dock
{
    const string Protocol = "WinMac.Dock.Genie";
    const int EdgeBottom = 1; // o mod so trata 2 e 3 (laterais) de outro jeito
    static readonly string[] GenieProps = [Protocol + "Center.v2", Protocol + "IconPixels.v2", Protocol + "Lookup.v3", Protocol + "Material.v3", Protocol + "Edge.v2"];

    readonly int _genieLookup = Native.RegisterWindowMessageW(Protocol + "Lookup.v3"), _genieReveal = Native.RegisterWindowMessageW(Protocol + "Reveal.v1");
    long _revealUntil;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetPropW(IntPtr h, string name, IntPtr value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemovePropW(IntPtr h, string name);
    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint action, IntPtr status);

    void StartGenie()
    {
        const uint allow = 1; // apps da loja rodam com menos privilegio e tambem perguntam
        ChangeWindowMessageFilterEx(_hwnd, (uint)_genieLookup, allow, IntPtr.Zero);
        ChangeWindowMessageFilterEx(_hwnd, (uint)_genieReveal, allow, IntPtr.Zero);
    }

    /// <summary>Diz onde a dock esta. A borda vai por ultimo: e por ela que o mod reconhece uma dock pronta.</summary>
    void PublishGenie()
    {
        if (_hwnd == IntPtr.Zero || Shelf.ActualWidth <= 0) return;
        var scale = Native.PrimaryMonitor().Scale;
        var back = Settings.Current.Blur ? _backdrop.Handle : _hwnd; // a janela passa por tras do vidro
        IntPtr[] values = [ToScreen(ShelfLeft + Shelf.ActualWidth * _size / 2, IconBottom + 26), (IntPtr)(int)(50 * _size * scale), 1, back, EdgeBottom];
        for (var i = 0; i < values.Length; i++) SetPropW(_hwnd, GenieProps[i], values[i]);
    }

    void StopGenie()
    {
        foreach (var name in Enumerable.Reverse(GenieProps)) RemovePropW(_hwnd, name);
    }

    bool OnGenieMessage(int msg, IntPtr w, ref IntPtr result)
    {
        if (msg == _genieLookup) { result = IconPoint(w); return true; }
        if (msg != _genieReveal) return false;
        _revealUntil = Environment.TickCount64 + Math.Clamp((int)w, 0, 5000);
        Dispatcher.BeginInvoke(UpdateAutoHide);
        return true;
    }

    /// <summary>
    /// Centro do icone de uma janela, com o zoom do momento; zero se ela nao tem icone.
    /// O programa que pergunta fica esperando, entao aqui nao entra nada que dependa de outro processo.
    /// </summary>
    IntPtr IconPoint(IntPtr window)
    {
        var cells = Cells();
        var target = cells.FirstOrDefault(c => c is not null && c.Windows.Contains(window));
        if (target is null) // acabou de abrir: a dock ainda nao a viu
        {
            var (exe, id) = Native.ProcessOf(window);
            var path = DockItem.NormalizePath(exe);
            target = cells.FirstOrDefault(c => c is not null && (id != "" && c.Key.Equals(id, StringComparison.OrdinalIgnoreCase) || c.Key.Equals(path, StringComparison.OrdinalIgnoreCase)));
        }
        if (target is null) return IntPtr.Zero;
        var x = ShelfInset;
        foreach (var cell in cells)
        {
            var width = cell is null ? DividerWidth : ItemWidth * cell.Zoom;
            if (cell == target) return ToScreen(ShelfLeft + Slide.X + (x + width / 2) * _size, 1 + IconBottom + 25 * cell!.Zoom);
            x += width;
        }
        return IntPtr.Zero;
    }

    /// <summary>Para o genio do proprio MacBar, que chama de outra thread.</summary>
    WindowGenie.Target? FindTarget(IntPtr window)
    {
        try
        {
            return Dispatcher.Invoke<WindowGenie.Target?>(() =>
            {
                var (m, scale) = Native.PrimaryMonitor();
                var point = (long)IconPoint(window);
                if (point == 0) point = (long)ToScreen(ShelfLeft + Shelf.ActualWidth * _size / 2, IconBottom + 26);
                // Com a dock escondida, a janela entra pela borda da tela.
                var to = new Native.POINT { X = (short)point, Y = _tucked ? m.Bottom : (short)(point >> 16) };
                return new(to, 44 * _size * scale, Settings.Current.Blur ? _backdrop.Handle : _hwnd);
            }, DispatcherPriority.Send, CancellationToken.None, TimeSpan.FromMilliseconds(200));
        }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException) { return null; } // a dock esta ocupada ou fechando
    }

    /// <summary>x na janela; up a partir da base da prateleira, antes do tamanho. Empacotado como x e y de 16 bits.</summary>
    IntPtr ToScreen(double x, double up)
    {
        var (m, scale) = Native.PrimaryMonitor();
        int px = (int)Math.Round(m.Left + x * scale), py = (int)Math.Round(m.Bottom - (up * _size + Gap) * scale);
        return (IntPtr)(uint)((ushort)px | (uint)(ushort)py << 16);
    }
}
