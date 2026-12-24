using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace MacBar;

/// <summary>Cores do tema claro ou escuro, seguindo a configuracao do Windows na hora.</summary>
public static class Theme
{
    static readonly (string Key, string Dark, string Light)[] Colors =
    [
        ("Fg", "#FFFFFFFF", "#FF1D1D1F"),
        ("Dim", "#A0FFFFFF", "#901D1D1F"),
        ("Knob", "#FF1E1E20", "#FFF6F6F6"),
        ("ShelfBorder", "#50FFFFFF", "#90FFFFFF"),
        ("PanelBorder", "#48FFFFFF", "#30000000"),
        ("FlyoutBrush", "#F7252527", "#F9EBEBEE"),
        ("CardBrush", "#16FFFFFF", "#B8FFFFFF"),
        ("CardBorder", "#12FFFFFF", "#12000000"),
        ("CircleBrush", "#30FFFFFF", "#1C000000"),
        ("HoverBrush", "#28FFFFFF", "#14000000"),
        ("OpenBrush", "#38FFFFFF", "#22000000"),
        ("LineBrush", "#30FFFFFF", "#22000000"),
        ("TrackBrush", "#40FFFFFF", "#28000000"),
        ("SliderFill", "#FFFFFFFF", "#FF0A84FF"),
        ("Accent", "#FF0A84FF", "#FF0A84FF"),
    ];

    public static bool IsLight { get; private set; }
    public static event Action? Changed;

    public static void Start(Application app)
    {
        Settings.Changed += () => { if (Stale()) Apply(app); };
        Apply(app);
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General) app.Dispatcher.BeginInvoke(() => { if (Read() != IsLight) Apply(app); });
        };
    }

    static readonly string[] Rims = ["PanelBorder", "ShelfBorder"];
    static bool _glass;

    static bool Stale() => Read() != IsLight || GlassPane.Active != _glass;

    static bool Read() => Settings.Current.Theme switch
    {
        ThemeChoice.Light => true,
        ThemeChoice.Dark => false,
        _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1
    };

    public static void Refresh() => Apply(Application.Current);

    static void Apply(Application app)
    {
        IsLight = Read();
        _glass = GlassPane.Active;
        foreach (var (key, dark, light) in Colors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(IsLight ? light : dark));
            if (_glass && Rims.Contains(key)) brush.Opacity = 0.35; // o vidro ja tem a propria borda
            brush.Freeze();
            app.Resources[key] = brush;
        }
        Changed?.Invoke();
    }
}
