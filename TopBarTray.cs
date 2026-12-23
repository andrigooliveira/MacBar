using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;

namespace MacBar;

/// <summary>Icones da bandeja na barra. A seta recolhe; com o botao direito, mostra a barra do Windows.</summary>
public partial class TopBar
{
    void InitTray()
    {
        TrayRow.ItemsSource = TrayHost.Icons;
        TrayRow.MouseDown += (_, e) => OnTrayMouse(e, true);
        TrayRow.MouseUp += (_, e) => OnTrayMouse(e, false);
        TrayButton.MouseRightButtonUp += (_, _) => PeekTaskbar();
    }

    void ApplyTray()
    {
        var s = Settings.Current;
        if (s.ShowTray) TrayHost.Start(); else TrayHost.Stop();
        TrayRow.Visibility = s.ShowTray && s.TrayExpanded ? Visibility.Visible : Visibility.Collapsed;
        TrayArrow.Text = s.TrayExpanded ? "\uE76C" : "\uE76B";
    }

    void OnTray(object s, RoutedEventArgs e) => Settings.Current.TrayExpanded = !Settings.Current.TrayExpanded;

    static void OnTrayMouse(MouseButtonEventArgs e, bool down)
    {
        if (e.OriginalSource is not FrameworkElement { DataContext: TrayIcon icon } element) return;
        const uint contextMenu = 0x7B, select = 0x400;
        var a = element.PointToScreen(new Point(0, 0));
        var b = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        var where = new RECT { Left = (int)a.X, Top = (int)a.Y, Right = (int)b.X, Bottom = (int)b.Y };
        uint[] messages = e.ChangedButton switch
        {
            MouseButton.Left when down => [e.ClickCount == 2 ? 0x203u : 0x201u],
            MouseButton.Left => icon.Version >= 4 ? [0x202, select] : [0x202],
            MouseButton.Right when down => [0x204],
            MouseButton.Right => icon.Version >= 3 ? [0x205, contextMenu] : [0x205],
            MouseButton.Middle => [down ? 0x207u : 0x208u],
            _ => []
        };
        TrayHost.Click(icon, where, messages);
        e.Handled = true;
    }
}
