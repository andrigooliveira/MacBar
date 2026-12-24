using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace MacBar.Setup;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        Lang.Folder = Places.Data;
        Lang.Start();
        var app = new Application();
        Paint(app.Resources);
        app.Run(new SetupWindow());
    }

    /// <summary>Claro ou escuro, como o Windows.</summary>
    static void Paint(ResourceDictionary target)
    {
        var light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not 0;
        if (Environment.GetEnvironmentVariable("MACBAR_SETUP_TEMA") is { Length: > 0 } theme) light = theme == "claro"; // para testar
        void Add(string key, string bright, string dark)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(light ? bright : dark));
            brush.Freeze();
            target[key] = brush;
        }
        Add("Back", "#F5F5F8", "#1F1F23");
        Add("Glow", "#403FB2FF", "#383FB2FF");
        Add("Rim", "#26000000", "#38FFFFFF");
        Add("Fg", "#1D1D1F", "#F5F5F7");
        Add("Dim", "#6E6E73", "#A1A1A8");
        Add("Card", "#FFFFFF", "#0FFFFFFF");
        Add("Line", "#14000000", "#1AFFFFFF");
        Add("Soft", "#E6E6EB", "#24FFFFFF");
        Add("SoftOver", "#DADAE0", "#33FFFFFF");
        Add("Track", "#D9D9DF", "#38FFFFFF");
        Add("Accent", "#0A7AFF", "#0A84FF");
        Add("AccentOver", "#0669DB", "#2E95FF");
        Add("Alert", "#D70015", "#FF6961");
    }
}
