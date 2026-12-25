namespace MacBar;

public enum BarDate { Full, Short, None }

/// <summary>Personalizacao da barra do topo.</summary>
public sealed partial class Settings
{
    double _barHeight = 28, _barScale = 1, _barSpacing = 8, _barEnds = 8, _barOpacity = 0.55;
    string _barColor = "Auto", _barInk = "Auto";
    bool _barBlur = true, _barLine, _barSystem = true, _barAppName = true, _barWindowMenu = true;
    bool _barNetwork = true, _barVolume = true, _barBattery = true, _barMedia = true, _mediaHover = true, _islandNotices = true, _islandMic = true, _clock12;
    int _mediaChars = 15;
    BarDate _barDate = BarDate.Full;

    // Tamanho
    public double BarHeight { get => _barHeight; set => Set(ref _barHeight, Math.Clamp(value, 22, 48)); }
    /// <summary>Icones e textos; 1 e o tamanho normal.</summary>
    public double BarScale { get => _barScale; set => Set(ref _barScale, Math.Clamp(value, 0.8, 1.6)); }
    public double BarSpacing { get => _barSpacing; set => Set(ref _barSpacing, Math.Clamp(value, 2, 20)); }
    public double BarEnds { get => _barEnds; set => Set(ref _barEnds, Math.Clamp(value, 0, 80)); }

    // Visual. As cores sao "Auto", que segue o tema, ou #RRGGBB.
    public string BarColor { get => _barColor; set => Set(ref _barColor, value ?? "Auto"); }
    public double BarOpacity { get => _barOpacity; set => Set(ref _barOpacity, Math.Clamp(value, 0, 1)); }
    public bool BarBlur { get => _barBlur; set => Set(ref _barBlur, value); }
    public bool BarLine { get => _barLine; set => Set(ref _barLine, value); }
    public string BarInk { get => _barInk; set => Set(ref _barInk, value ?? "Auto"); }

    // Itens
    public bool BarSystem { get => _barSystem; set => Set(ref _barSystem, value); }
    public bool BarAppName { get => _barAppName; set => Set(ref _barAppName, value); }
    public bool BarWindowMenu { get => _barWindowMenu; set => Set(ref _barWindowMenu, value); }
    public bool BarNetwork { get => _barNetwork; set => Set(ref _barNetwork, value); }
    public bool BarVolume { get => _barVolume; set => Set(ref _barVolume, value); }
    public bool BarBattery { get => _barBattery; set => Set(ref _barBattery, value); }
    public bool BarMedia { get => _barMedia; set => Set(ref _barMedia, value); }
    /// <summary>O painel da musica abre so de passar o mouse.</summary>
    public bool MediaHover { get => _mediaHover; set => Set(ref _mediaHover, value); }
    /// <summary>Volume, bateria e fones aparecem por instantes na ilha.</summary>
    public bool IslandNotices { get => _islandNotices; set => Set(ref _islandNotices, value); }
    public bool IslandMic { get => _islandMic; set => Set(ref _islandMic, value); }
    /// <summary>Quantas letras do nome da musica aparecem. A largura da ilha sai daqui.</summary>
    public int MediaChars { get => _mediaChars; set => Set(ref _mediaChars, Math.Clamp(value, 10, 80)); }
    public BarDate BarDate { get => _barDate; set => Set(ref _barDate, value); }
    public bool Clock12 { get => _clock12; set => Set(ref _clock12, value); }

    static readonly string[] BarLook =
    [
        nameof(BarHeight), nameof(BarScale), nameof(BarSpacing), nameof(BarEnds),
        nameof(BarColor), nameof(BarOpacity), nameof(BarBlur), nameof(BarLine), nameof(BarInk)
    ];
    static readonly string[] BarRest =
    [
        nameof(HideBar), nameof(MergeAppMenus), nameof(ShowTray), nameof(ShowBluetooth), nameof(ShowSearch), nameof(ShowControlCenter), nameof(ShowMediaTitle), nameof(ShowSeconds),
        nameof(BarSystem), nameof(BarAppName), nameof(BarWindowMenu), nameof(BarNetwork), nameof(BarVolume), nameof(BarBattery), nameof(BarMedia), nameof(MediaHover), nameof(MediaChars), nameof(IslandNotices), nameof(IslandMic),
        nameof(BarDate), nameof(Clock12)
    ];

    public void ResetBar() => Reset(BarLook.Concat(BarRest));

    /// <summary>Muda so o visual; os itens ficam como estao.</summary>
    public void UseBarPreset(string name)
    {
        Reset(BarLook);
        switch (name)
        {
            case "Compacta": BarHeight = 24; BarScale = 0.9; BarSpacing = 6; break;
            case "Transparente": BarOpacity = 0; BarBlur = false; break;
            case "Oled": BarColor = "#000000"; BarOpacity = 1; BarBlur = false; break; // preto puro: pixel apagado
        }
    }
}
