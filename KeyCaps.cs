using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MacBar;

/// <summary>Um atalho desenhado como teclas. "+" junta as teclas, " / " separa dois jeitos de fazer a mesma coisa.</summary>
public sealed class KeyCaps : StackPanel
{
    string _keys = "";

    public KeyCaps()
    {
        Orientation = Orientation.Horizontal;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(this, System.Windows.Controls.Dock.Right);
    }

    public string Keys
    {
        get => _keys;
        set
        {
            _keys = value;
            Children.Clear();
            var ways = value.Split(" / ").Select(way => way.Split('+').Select(key => Tr(key)).ToArray()).ToArray();
            foreach (var way in ways)
            {
                if (Children.Count > 0) Children.Add(Loose(Tr("ou")));
                foreach (var key in way) Children.Add(Cap(key));
            }
            AutomationProperties.SetName(this, string.Join(" " + Tr("ou") + " ", ways.Select(way => string.Join("+", way))));
        }
    }

    static TextBlock Loose(string text)
    {
        var word = Kit.Text(text, 11.5, dim: true);
        word.Margin = new(8, 0, 4, 0);
        return word;
    }

    static Border Cap(string key)
    {
        var text = Kit.Text(key, 12);
        text.HorizontalAlignment = HorizontalAlignment.Center;
        var cap = new Border { Child = text, MinWidth = 26, Height = 24, CornerRadius = new(6), Padding = new(7, 0, 7, 1), Margin = new(4, 0, 0, 0), BorderThickness = new(1, 1, 1, 2) };
        cap.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
        cap.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        return cap;
    }
}
