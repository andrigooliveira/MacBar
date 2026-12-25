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
        ("PanelRim", "#48FFFFFF", "#30000000"), ("SearchRim", "#48FFFFFF", "#30000000"), ("StartRim", "#48FFFFFF", "#30000000"), ("MenuRim", "#48FFFFFF", "#30000000"), ("PreviewRim", "#48FFFFFF", "#30000000"),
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
        ("SideBrush", "#0EFFFFFF", "#0D000000"),
        // A ilha: no claro, as cores de aviso escurecem para continuarem legiveis.
        ("IslandBrush", "#FF000000", "#FFE1E1E6"), ("IslandSoft", "#99FFFFFF", "#A61D1D1F"), ("IslandRail", "#4DFFFFFF", "#331D1D1F"),
        ("IslandOrange", "#FFFF9F0A", "#FFA84800"), ("IslandRed", "#FFFF453A", "#FFC9000F"), ("IslandGreen", "#FF30D158", "#FF1D7A36"),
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

    /// <summary>Contornos que quase somem onde ha vidro: ele ja tem a propria borda.</summary>
    static readonly Dictionary<string, GlassRole> Rims = new()
    {
        ["PanelRim"] = GlassRole.Panel, ["SearchRim"] = GlassRole.Search, ["StartRim"] = GlassRole.Start, ["MenuRim"] = GlassRole.Menu, ["PreviewRim"] = GlassRole.Preview, ["ShelfBorder"] = GlassRole.Dock
    };
    static string[] _faded = [];

    static string[] Faded() => Rims.Where(r => GlassPane.On(r.Value)).Select(r => r.Key).ToArray();

    static bool Stale() => Read() != IsLight || !Faded().SequenceEqual(_faded);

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
        _faded = Faded();
        Paint(app.Resources, IsLight);
        Changed?.Invoke();
    }

    /// <summary>Poe as cores claras ou escuras. Uma janela com cor de fundo propria pode precisar das contrarias as do tema.</summary>
    public static void Paint(ResourceDictionary target, bool asLight)
    {
        foreach (var (key, dark, light) in Colors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(asLight ? light : dark));
            if (_faded.Contains(key)) brush.Opacity = 0.35;
            brush.Freeze();
            target[key] = brush;
        }
    }
}
