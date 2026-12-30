using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MacBar;

/// <summary>Aparencia da barra: tamanho, cores e o que aparece nela.</summary>
public partial class TopBar
{
    double _height, _size = 1;
    bool _menuOpen;

    static Visibility If(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    void ApplyLook()
    {
        var s = Settings.Current;
        const double smallest = 24; // altura que os icones pedem no tamanho normal
        _size = Math.Min(s.BarScale, s.BarHeight / smallest);
        Row.LayoutTransform = new ScaleTransform(_size, _size);
        Row.Margin = new Thickness(s.BarEnds, 0, s.BarEnds, 0);
        Resources["ItemPadding"] = new Thickness(s.BarSpacing, 0, s.BarSpacing, 0);
        Resources["SmallPadding"] = new Thickness(s.BarSpacing * 0.7, 0, s.BarSpacing * 0.7, 0);

        SystemButton.Visibility = If(s.BarSystem);
        AppButton.Visibility = If(s.BarAppName);
        WindowButton.Visibility = If(s.BarWindowMenu);
        NetworkButton.Visibility = If(s.BarNetwork);
        PaintBar();
        if (_height != s.BarHeight)
        {
            _height = s.BarHeight;
            Place();
        }
        else MoveBar();
    }

    void PaintBar()
    {
        var s = Settings.Current;
        var merged = _strip is not null;
        LeftPanel.Visibility = If(!merged);
        // Junta, a barra fica sem fundo: aparecem so os icones sobre a faixa do app, e o vazio deixa o clique passar.
        var bare = merged && !Theme.IsLight;
        var fill = Ui.ColorOf(s.BarColor) ?? (Theme.IsLight ? Color.FromRgb(0xF6, 0xF6, 0xF6) : Color.FromRgb(0x1E, 0x1E, 0x20));
        fill.A = (byte)Math.Max(1, s.BarOpacity * 255); // com 0 o clique atravessaria a barra
        var glass = GlassPane.On(GlassRole.Bar);
        Glass.Visibility = If(!bare);
        if (glass) fill.A = 1;
        Background = bare ? Brushes.Transparent : new SolidColorBrush(fill);
        BorderThickness = new Thickness(0, 0, 0, s.BarLine && !merged ? 1 : 0);
        SetResourceReference(BorderBrushProperty, "LineBrush");
        Blur.Set(_hwnd, !bare && s.BarBlur && !glass);
        Island.Resources["Fg"] = Application.Current.Resources["Fg"]; // a ilha tem fundo proprio: nao usa a cor de texto escolhida para a barra
        PaintInk(merged ? null : Ui.ColorOf(s.BarInk));
    }

    /// <summary>Cor de textos e icones. Vale so dentro da barra: menus e paineis seguem o tema.</summary>
    void PaintInk(Color? ink)
    {
        if (ink is not { } c)
        {
            foreach (var key in new[] { "Fg", "Dim", "Knob" }) Row.Resources.Remove(key);
            return;
        }
        Row.Resources["Fg"] = new SolidColorBrush(c);
        Row.Resources["Dim"] = new SolidColorBrush(c) { Opacity = 0.6 };
        var light = c.R * 0.3 + c.G * 0.6 + c.B * 0.1 > 128;
        Row.Resources["Knob"] = light ? Brushes.Black : Brushes.White;
    }

    /// <summary>Botao direito em qualquer lugar da barra: os ajustes continuam a mao mesmo sem o botao do Windows.</summary>
    void OnBarMenu(object s, MouseButtonEventArgs e)
    {
        if (e.Handled) return;
        var m = new ContextMenu();
        m.Add("brush", Tr("Ajustes da Barra…"), SettingsWindow.OpenBar);
        m.Add("apps", Tr("Módulos…"), SettingsWindow.OpenModules);
        m.Add("tasks", TaskManager.Name, TaskManager.Open);
        m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        _menuOpen = true;
        m.Closed += (_, _) => _menuOpen = false;
        m.Open(this);
        e.Handled = true;
    }
}
