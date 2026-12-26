using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace MacBar;

/// <summary>Um app na dock. Key e o caminho do .exe ou o AUMID (apps da Store e PWAs).</summary>
public sealed partial class DockItem(string key, string? name = null) : INotifyPropertyChanged
{
    public const string StartKey = "macbar:start", TrashKey = "macbar:trash";
    const string AppsFolder = @"shell:AppsFolder\";
    static readonly string Explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
    List<IntPtr> _windows = [];
    double _zoom = 1;
    ImageSource? _icon = IconPack.Fit(IconFor(key, name ?? NameOf(key)), Largest);
    int _fits = Largest;
    bool _packed = Settings.Current.IconPack;
    bool _launching;

    public string Key { get; } = key;
    public string Name { get; } = name ?? NameOf(key);
    /// <summary>O nome que aparece. O Name e o que fica gravado.</summary>
    public string Shown => FileManager.NameOf(Key, Name);
    string _shown = FileManager.NameOf(key, name ?? NameOf(key));
    public ImageSource? Icon { get => _icon; private set { _icon = value; Notify(nameof(Icon)); } }
    /// <summary>Iniciar, Lixeira e pastas: nao tem janelas nem podem ser arrastados.</summary>
    public bool IsSpecial => IsFolder || Key is StartKey or TrashKey;
    /// <summary>Uma pasta fixada: abre o conteudo em cima da dock.</summary>
    public bool IsFolder { get; init; }

    /// <summary>Novidades ainda nao vistas.</summary>
    public int Badge
    {
        get;
        set { if (field == value) return; field = value; Notify(nameof(Badge)); Notify(nameof(BadgeText)); Notify(nameof(BadgeVisibility)); }
    }
    public Visibility BadgeVisibility => Badge > 0 ? Visibility.Visible : Visibility.Collapsed;
    public string BadgeText => Badge > 99 ? "99+" : Badge.ToString();
    public bool IsRunning => _windows.Count > 0;

    /// <summary>Na ordem Z: a primeira e a usada mais recentemente.</summary>
    public List<IntPtr> Windows
    {
        get => _windows;
        set
        {
            _windows = value;
            if (IsRunning) IsLaunching = false;
            Notify(nameof(IsRunning));
            if (_shown != Shown) { _shown = Shown; Notify(nameof(Shown)); ReloadIcon(); } // o MacFiles entrou ou saiu do lugar do Explorer
            UpdateLook();
        }
    }

    /// <summary>1 e o tamanho normal; a dock aumenta perto do mouse.</summary>
    public double Zoom
    {
        get => _zoom;
        set
        {
            if (_zoom == value) return;
            _zoom = value;
            Notify(nameof(Zoom));
            Notify(nameof(Scale));
            Notify(nameof(CellWidth));
        }
    }
    public double CellWidth => (50 + Settings.Current.Spacing) * _zoom;

    /// <summary>Deslocamento e aumento enquanto e arrastado ou abre espaco para outro.</summary>
    public double ShiftX { get; private set; }
    public double ShiftY { get; private set; }
    public double Lift { get; private set; }
    public double Scale => _zoom * (1 + Lift);
    public int Layer => Lift > 0 ? 1 : 0; // o arrastado passa na frente dos outros

    public void Shift(double x, double y, double lift)
    {
        var layer = Layer;
        (ShiftX, ShiftY) = (x, y);
        Notify(nameof(ShiftX));
        Notify(nameof(ShiftY));
        if (lift == Lift) return;
        Lift = lift;
        Notify(nameof(Scale));
        if (layer != Layer) Notify(nameof(Layer));
    }

    /// <summary>Uma marca por ponto embaixo do icone.</summary>
    public int[] Dots { get; private set; } = [];
    public double IconOpacity { get; private set; } = 1;
    /// <summary>Com janelas abertas, a previa ja mostra os titulos.</summary>
    public bool ShowTip => Settings.Current.ShowNames && !(IsRunning && Settings.Current.WindowPreviews);

    void UpdateLook()
    {
        var limit = Settings.Current.Indicator switch { IndicatorStyle.None => 0, IndicatorStyle.PerWindow => 4, _ => 1 };
        var dots = Math.Min(limit, _windows.Count);
        if (dots != Dots.Length) { Dots = new int[dots]; Notify(nameof(Dots)); }
        var opacity = Settings.Current.DimClosed && !IsRunning && !IsSpecial ? 0.45 : 1;
        if (opacity != IconOpacity) { IconOpacity = opacity; Notify(nameof(IconOpacity)); }
        Notify(nameof(ShowTip));
    }

    /// <summary>Os ajustes da dock mudaram.</summary>
    public void ApplySettings()
    {
        Notify(nameof(CellWidth));
        UpdateLook();
        if (_packed != Settings.Current.IconPack || _fits != Largest) ReloadIcon();
    }

    public void ReloadIcon()
    {
        _packed = Settings.Current.IconPack;
        _fits = Largest;
        Icon = IconPack.Fit(IconFor(Key, Name), _fits);
    }

    /// <summary>O icone pula ate a primeira janela aparecer.</summary>
    public bool IsLaunching
    {
        get => _launching;
        set { if (_launching != value) { _launching = value; Notify(nameof(IsLaunching)); } }
    }

    /// <summary>Pixels do icone no maior zoom, em degraus para o ajuste de tamanho nao recarregar a cada passo. Maior que isso so pesa.</summary>
    static int Largest
    {
        get
        {
            const int step = 32;
            var s = Settings.Current;
            return Math.Clamp((int)Math.Ceiling(s.IconSize * (1 + s.Magnification) * Native.PrimaryMonitor().Scale * 1.15 / step) * step, 96, 288);
        }
    }

    void Notify(string property) => PropertyChanged?.Invoke(this, new(property));

    public event PropertyChangedEventHandler? PropertyChanged;

    public static ImageSource? IconFor(string key, string? name, int size = 256) => IconChoices.For(key, name) ?? key switch
    {
        StartKey => StartIcon(),
        TrashKey => ShellApi.Icon("shell:RecycleBinFolder", 256),
        _ => ShellApi.Icon(FileOf(FileManager.Behind(key, name).Key), size)
    };

    static DrawingImage StartIcon()
    {
        var tile = new LinearGradientBrush(Color.FromRgb(0x4C, 0xC2, 0xFF), Color.FromRgb(0x00, 0x67, 0xC0), 90);
        var logo = Geometry.Parse("M66,66H124V124H66Z M132,66H190V124H132Z M66,132H124V190H66Z M132,132H190V190H132Z");
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 256, 256))));
        group.Children.Add(new GeometryDrawing(tile, null, new RectangleGeometry(new Rect(14, 14, 228, 228), 52, 52)));
        group.Children.Add(new GeometryDrawing(Brushes.White, null, logo));
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    static bool IsPath(string key) => key.Contains(":\\");

    public static string NameOf(string key)
    {
        if (!IsPath(key)) return ShellApi.DisplayName(AppsFolder + key) ?? key;
        if (Directory.Exists(key)) return ShellApi.DisplayName(key) ?? Path.GetFileName(key);
        var file = FileOf(key);
        var desc = File.Exists(file) ? FileVersionInfo.GetVersionInfo(file).FileDescription : null;
        return string.IsNullOrWhiteSpace(desc) ? Path.GetFileNameWithoutExtension(key) : desc.Trim();
    }

    /// <summary>O executavel que existe de fato, ou o endereco do app da Store.</summary>
    public static string FileOf(string key)
    {
        if (!IsPath(key)) return AppsFolder + key;
        if (File.Exists(key) || Directory.Exists(key)) return key;
        // Squirrel sem atalho na raiz (ex.: Discord): usa a versao mais nova.
        var dir = Path.GetDirectoryName(key);
        if (!Directory.Exists(dir)) return key;
        return Directory.GetDirectories(dir, "app-*").Select(d => Path.Combine(d, Path.GetFileName(key)))
            .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() ?? key;
    }

    [GeneratedRegex(@"\\app-\d[^\\]*(?=\\[^\\]+$)")] private static partial Regex SquirrelDir();

    /// <summary>Tira a pasta de versao do Squirrel: Figma\app-1.2\Figma.exe vira Figma\Figma.exe.</summary>
    public static string NormalizePath(string exe) => SquirrelDir().Replace(exe, "");

    public static string KeyOf(IntPtr hwnd)
    {
        var (exe, processId) = Native.ProcessOf(hwnd);
        var windowId = ShellApi.WindowAumid(hwnd);
        if (windowId.Contains("_crx_")) return windowId; // app instalado pelo Chrome/Edge
        if (exe.EndsWith(@"\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) return windowId;
        // So vale para quem mora em WindowsApps: processos filhos herdam o ID do pacote de quem os abriu.
        if (exe.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) && processId != "") return processId;
        return FileManager.StandsIn(exe) ? Explorer : NormalizePath(exe);
    }

    public void Launch()
    {
        if (Key == StartKey) { Launchpad.Click(); return; }
        if (IsFolder) { FileManager.Open(Key); return; }
        if (Key == TrashKey) { Ui.Run(Lean.Tool("explorer.exe"), "shell:RecycleBinFolder"); return; }
        var update = IsPath(Key) ? Path.Combine(Path.GetDirectoryName(Key)!, "Update.exe") : "";
        ProcessStartInfo start;
        if (Key.Equals(Explorer, StringComparison.OrdinalIgnoreCase)) { FileManager.Open(); return; }
        if (!IsPath(Key)) start = new(Explorer, $"\"{AppsFolder}{Key}\"");
        else if (!File.Exists(Key) && File.Exists(update)) start = new(update, $"--processStart \"{Path.GetFileName(Key)}\"");
        else start = new(Explorer, $"\"{Key}\""); // pelo Explorer, para o app nao virar filho do MacBar
        try { using (Process.Start(start)) { } }
        catch (Win32Exception) { }
    }
}
