using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;

namespace MacBar;

public enum ThemeChoice { Auto, Light, Dark }
public enum DockHiding { Smart, Always, Never }
public enum DockAlignment { Left, Center, Right }
public enum IndicatorStyle { Dot, Line, PerWindow, None }
/// <summary>O valor e a duracao em milissegundos.</summary>
public enum GenieSpeed { Custom = 0, Instant = 120, Fast = 200, Normal = 300, Slow = 500 }
public enum ClickAction { Minimize, Cycle, Nothing }

/// <summary>Ajustes do usuario, em %USERPROFILE%\.macbar\settings.json. Cada mudanca vale na hora.</summary>
public sealed partial class Settings : INotifyPropertyChanged
{
    static readonly string FilePath = Path.Combine(PinStore.Folder, "settings.json");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static Settings Current { get; } = Load();
    public static event Action? Changed;

    ThemeChoice _theme = ThemeChoice.Auto;
    DockHiding _dockHiding = DockHiding.Smart;
    double _iconSize = 50, _magnification = 0.6;
    bool _ownTasks, _showScenes = true, _hideInFullscreen = true, _showSeconds, _showMediaTitle = true, _showTray = true, _showSearch = true, _showBluetooth = true, _showControlCenter = true, _mergeAppMenus = true, _trayExpanded = true, _checkUpdates = true, _hideBar;
    string _searchHotkey = "3,32"; // Ctrl+Alt+Espaco
    string _missionHotkey = "8,114"; // Win+F3: no Mac e F3
    string[] _trayOrder = [], _trayKept = [];
    DispatcherTimer? _save;
    bool _loaded;

    public ThemeChoice Theme { get => _theme; set => Set(ref _theme, value); }
    public DockHiding DockHiding { get => _dockHiding; set => Set(ref _dockHiding, value); }
    public double IconSize { get => _iconSize; set => Set(ref _iconSize, Math.Clamp(value, 28, 96)); }
    public double Magnification { get => _magnification; set => Set(ref _magnification, Math.Clamp(value, 0, 1.5)); }
    public bool HideInFullscreen { get => _hideInFullscreen; set => Set(ref _hideInFullscreen, value); }
    /// <summary>O MacTask no lugar do Gerenciador de Tarefas. Ver TaskManager.</summary>
    public bool OwnTasks { get => _ownTasks; set => Set(ref _ownTasks, value); }
    /// <summary>Os cenarios do MacTV na central de acoes. Ver ScreenScenes.</summary>
    public bool ShowScenes { get => _showScenes; set => Set(ref _showScenes, value); }
    public bool HideBar { get => _hideBar; set => Set(ref _hideBar, value); }
    public bool ShowSeconds { get => _showSeconds; set => Set(ref _showSeconds, value); }
    public bool ShowMediaTitle { get => _showMediaTitle; set => Set(ref _showMediaTitle, value); }
    public bool ShowTray { get => _showTray; set => Set(ref _showTray, value); }
    public bool CheckUpdates { get => _checkUpdates; set => Set(ref _checkUpdates, value); }
    public string SearchHotkey { get => _searchHotkey; set => Set(ref _searchHotkey, value); }
    public string MissionHotkey { get => _missionHotkey; set => Set(ref _missionHotkey, value); }
    public bool ShowSearch { get => _showSearch; set => Set(ref _showSearch, value); }
    public bool ShowBluetooth { get => _showBluetooth; set => Set(ref _showBluetooth, value); }
    public bool ShowControlCenter { get => _showControlCenter; set => Set(ref _showControlCenter, value); }
    public bool MergeAppMenus { get => _mergeAppMenus; set => Set(ref _mergeAppMenus, value); }
    public bool TrayExpanded { get => _trayExpanded; set => Set(ref _trayExpanded, value); }
    /// <summary>Os icones da bandeja, em ordem, e quais ficam sempre a vista. Ver TrayShelf.</summary>
    public string[] TrayOrder { get => _trayOrder; set => Set(ref _trayOrder, value ?? []); }
    public string[] TrayKept { get => _trayKept; set => Set(ref _trayKept, value ?? []); }

    public event PropertyChangedEventHandler? PropertyChanged;

    void Tell(string name) { if (_loaded) PropertyChanged?.Invoke(this, new(name)); }

    void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        if (!_loaded) return;
        PropertyChanged?.Invoke(this, new(name));
        Changed?.Invoke();
        // Espera o controle deslizante parar antes de gravar.
        if (_save is null)
        {
            _save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _save.Tick += (_, _) => Flush();
        }
        _save.Stop();
        _save.Start();
    }

    /// <summary>Grava o que estiver pendente.</summary>
    public void Flush()
    {
        if (_save is not { IsEnabled: true }) return;
        _save.Stop();
        Directory.CreateDirectory(PinStore.Folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        File.Move(tmp, FilePath, true);
    }

    internal string Export() => JsonSerializer.Serialize(this, Options);
    /// <summary>Lanca JsonException se nao forem ajustes.</summary>
    internal static void Check(string text) => _ = JsonSerializer.Deserialize<Settings>(text, Options) ?? throw new JsonException("settings.json");

    static Settings Load()
    {
        Settings? s = null;
        try { if (File.Exists(FilePath)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Options); }
        catch (JsonException) { File.Copy(FilePath, FilePath + ".invalido", true); }
        s ??= new Settings();
        s._loaded = true;
        return s;
    }
}
