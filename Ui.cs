using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace MacBar;

/// <summary>Pecas comuns a barra e a dock.</summary>
public static class Ui
{
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extra);

    /// <summary>Margem transparente em volta dos menus, onde fica a sombra. Quem posiciona um menu precisa descontar.</summary>
    public static readonly Thickness MenuHalo = new(16, 8, 16, 20);

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

    /// <summary>A barra de titulo do Windows acompanha o tema do MacBar.</summary>
    public static void PaintTitleBar(Window window)
    {
        const int immersiveDarkMode = 20;
        var dark = Theme.IsLight ? 0 : 1;
        DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, immersiveDarkMode, ref dark, sizeof(int));
    }

    public static void LoadTheme(Application app)
    {
        Lang.Everywhere();
        Theme.Start(app);
        app.Resources["MenuHalo"] = MenuHalo;
        app.Resources["Still"] = Kit.Still();
        Icons.Register(app.Resources);
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Theme.xaml") });
    }

    /// <summary>icon: um nome de Icons.</summary>
    public static MenuItem Add(this ContextMenu menu, string icon, string text, Action action, string shortcut = "")
    {
        var item = new MenuItem
        {
            Header = new TextBlock { Text = text, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis },
            InputGestureText = shortcut,
            Icon = new Image { Source = Icons.Get(icon), Width = 18, Height = 18 }
        };
        System.Windows.Automation.AutomationProperties.SetName(item, text);
        item.Click += (_, _) => action();
        menu.Items.Add(item);
        return item;
    }

    /// <summary>Encosta o menu embaixo do botao, alinhado pela esquerda.</summary>
    /// <summary>#RRGGBB dos ajustes; null se for "Auto" ou nao der para ler.</summary>
    public static System.Windows.Media.Color? ColorOf(string text)
    {
        if (text == "Auto") return null;
        try { return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(text); }
        catch (FormatException) { return null; }
    }

    public static void PlaceBelow(this ContextMenu menu, UIElement button)
    {
        menu.PlacementTarget = button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.HorizontalOffset = -MenuHalo.Left;
        menu.VerticalOffset = 4 - MenuHalo.Top;
    }

    public static void AddSeparator(this ContextMenu menu) => menu.Items.Add(new Separator());

    /// <summary>
    /// Sem o foco, o menu nao fecharia ao clicar em outro app. O foco vai para a janela dona antes de abrir
    /// (dar foco ao proprio menu o fecha) e volta para o app anterior ao fechar.
    /// </summary>
    public static void Open(this ContextMenu menu, Window owner)
    {
        var previous = Native.GetForegroundWindow();
        if (Native.IsOwn(previous)) previous = Native.TopAppWindow();
        var host = new WindowInteropHelper(owner).Handle;
        // Depois de fechar, o WPF ainda puxa o foco para a janela dona; por isso a devolucao espera a fila esvaziar.
        menu.Closed += (_, _) => owner.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
        {
            if (!menu.IsOpen && Native.GetForegroundWindow() == host) Native.SetForegroundWindow(previous);
        });
        Native.SetForegroundWindow(host);
        menu.IsOpen = true;
    }

    /// <summary>Win + tecla, para abrir os paineis do proprio Windows.</summary>
    public static void WinKey(char key)
    {
        const byte win = 0x5B; const uint up = 2;
        keybd_event(win, 0, 0, 0);
        keybd_event((byte)key, 0, 0, 0);
        keybd_event((byte)key, 0, up, 0);
        keybd_event(win, 0, up, 0);
    }

    /// <summary>O menu Iniciar do Windows.</summary>
    public static void StartMenu()
    {
        const byte win = 0x5B;
        keybd_event(win, 0, 0, StartKey.Own);
        keybd_event(win, 0, 2, StartKey.Own);
    }

    public static void Run(string target, string args = "", string verb = "")
    {
        try { using (Process.Start(new ProcessStartInfo(target, args) { UseShellExecute = true, Verb = verb })) { } }
        catch (Win32Exception) { }
    }
}
