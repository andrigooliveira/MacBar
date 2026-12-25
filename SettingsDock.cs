namespace MacBar;

/// <summary>Personalizacao da dock.</summary>
public sealed partial class Settings
{
    bool _genie = true, _showBadges = true, _dockEverywhere;
    double _genieOpenTime = 300, _genieMinimizeTime = 300, _genieCloseTime = 300;
    double _spacing = 10, _thickness = 72, _edgeGap = 6, _cornerRadius = 20, _reach = 150, _shelfOpacity = 0.47, _slideTime = 220, _hideDelay, _endSpace = 28, _previewDelay = 350, _peekDelay = 200;
    DockAlignment _alignment = DockAlignment.Center;
    IndicatorStyle _indicator = IndicatorStyle.Dot;
    ClickAction _clickActive = ClickAction.Minimize;
    string _shelfColor = "Auto", _indicatorColor = "Auto";
    bool _iconPack = true, _blur = true, _showShelfBorder = true, _iconPlate, _dimClosed, _showNames = true, _showDivider = true, _showRunning = true;
    bool _showStart, _showTrash, _bounce = true, _showWithStart = true, _lockDock, _middleClickOpens = true, _windowPreviews = true, _windowPeek = true;

    // Tamanho e posicao. As medidas valem para icones de 50 px e acompanham o tamanho deles.
    public double Spacing { get => _spacing; set => Set(ref _spacing, Math.Clamp(value, 0, 30)); }
    public double Thickness { get => _thickness; set => Set(ref _thickness, Math.Clamp(value, 58, 100)); }
    /// <summary>Area livre nas pontas, para o menu de atalhos.</summary>
    public double EndSpace { get => _endSpace; set => Set(ref _endSpace, Math.Clamp(value, 6, 80)); }
    public double EdgeGap { get => _edgeGap; set => Set(ref _edgeGap, Math.Clamp(value, 0, 40)); }
    public double CornerRadius { get => _cornerRadius; set => Set(ref _cornerRadius, Math.Clamp(value, 0, 50)); }
    public DockAlignment Alignment { get => _alignment; set => Set(ref _alignment, value); }
    public double Reach { get => _reach; set => Set(ref _reach, Math.Clamp(value, 60, 320)); }

    // Visual
    public bool Blur { get => _blur; set => Set(ref _blur, value); }
    public double ShelfOpacity { get => _shelfOpacity; set => Set(ref _shelfOpacity, Math.Clamp(value, 0, 1)); }
    /// <summary>"Auto" segue o tema; ou #RRGGBB.</summary>
    public string ShelfColor { get => _shelfColor; set => Set(ref _shelfColor, value ?? "Auto"); }
    public bool ShowShelfBorder { get => _showShelfBorder; set => Set(ref _showShelfBorder, value); }
    public IndicatorStyle Indicator { get => _indicator; set => Set(ref _indicator, value); }
    public string IndicatorColor { get => _indicatorColor; set => Set(ref _indicatorColor, value ?? "Auto"); }
    /// <summary>Usa os icones da pasta .macbar\icones no lugar dos originais.</summary>
    public bool IconPack { get => _iconPack; set => Set(ref _iconPack, value); }
    public bool IconPlate { get => _iconPlate; set => Set(ref _iconPlate, value); }
    public bool DimClosed { get => _dimClosed; set => Set(ref _dimClosed, value); }

    // Itens
    public bool ShowStart { get => _showStart; set => Set(ref _showStart, value); }
    public bool ShowTrash { get => _showTrash; set => Set(ref _showTrash, value); }
    public bool ShowRunning { get => _showRunning; set => Set(ref _showRunning, value); }
    public bool ShowDivider { get => _showDivider; set => Set(ref _showDivider, value); }
    public bool ShowNames { get => _showNames; set => Set(ref _showNames, value); }

    /// <summary>Novidades de cada app em um numero no canto do icone.</summary>
    public bool ShowBadges { get => _showBadges; set => Set(ref _showBadges, value); }
    public bool DockEverywhere { get => _dockEverywhere; set => Set(ref _dockEverywhere, value); }

    // Comportamento
    /// <summary>Miniaturas das janelas ao parar o mouse em um app aberto.</summary>
    public bool WindowPreviews { get => _windowPreviews; set => Set(ref _windowPreviews, value); }
    public double PreviewDelay { get => _previewDelay; set => Set(ref _previewDelay, Math.Clamp(value, 0, 1500)); }
    /// <summary>Visao grande ao parar o mouse em uma miniatura.</summary>
    public bool WindowPeek { get => _windowPeek; set => Set(ref _windowPeek, value); }
    public double PeekDelay { get => _peekDelay; set => Set(ref _peekDelay, Math.Clamp(value, 0, 1500)); }
    /// <summary>As janelas saem do icone e voltam para ele, como no Mac.</summary>
    public bool Genie { get => _genie; set => Set(ref _genie, value); }
    public double GenieOpenTime { get => _genieOpenTime; set { Set(ref _genieOpenTime, GenieTime(value)); Tell(nameof(GenieSpeed)); } }
    public double GenieMinimizeTime { get => _genieMinimizeTime; set { Set(ref _genieMinimizeTime, GenieTime(value)); Tell(nameof(GenieSpeed)); } }
    public double GenieCloseTime { get => _genieCloseTime; set { Set(ref _genieCloseTime, GenieTime(value)); Tell(nameof(GenieSpeed)); } }
    static double GenieTime(double ms) => Math.Clamp(ms, 80, 1000);

    /// <summary>As tres duracoes de uma vez. Custom e qualquer outra combinacao.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public GenieSpeed GenieSpeed
    {
        get => _genieOpenTime == _genieMinimizeTime && _genieOpenTime == _genieCloseTime && Enum.IsDefined((GenieSpeed)(int)_genieOpenTime) ? (GenieSpeed)(int)_genieOpenTime : GenieSpeed.Custom;
        set { if (value != GenieSpeed.Custom) GenieOpenTime = GenieMinimizeTime = GenieCloseTime = (int)value; }
    }
    public double SlideTime { get => _slideTime; set => Set(ref _slideTime, Math.Clamp(value, 0, 800)); }
    public double HideDelay { get => _hideDelay; set => Set(ref _hideDelay, Math.Clamp(value, 0, 3000)); }
    public bool ShowWithStart { get => _showWithStart; set => Set(ref _showWithStart, value); }
    public ClickAction ClickActive { get => _clickActive; set => Set(ref _clickActive, value); }
    public bool MiddleClickOpens { get => _middleClickOpens; set => Set(ref _middleClickOpens, value); }
    public bool Bounce { get => _bounce; set => Set(ref _bounce, value); }
    public bool LockDock { get => _lockDock; set => Set(ref _lockDock, value); }

    static readonly string[] Look =
    [
        nameof(IconSize), nameof(Magnification), nameof(Spacing), nameof(Thickness), nameof(EndSpace), nameof(EdgeGap), nameof(CornerRadius), nameof(Reach),
        nameof(Blur), nameof(ShelfOpacity), nameof(ShelfColor), nameof(ShowShelfBorder), nameof(Indicator), nameof(IndicatorColor),
        nameof(IconPlate), nameof(DimClosed), nameof(ShowDivider)
    ];
    static readonly string[] Rest =
    [
        nameof(DockHiding), nameof(IconPack), nameof(Alignment), nameof(ShowStart), nameof(ShowTrash), nameof(ShowRunning), nameof(ShowNames), nameof(ShowBadges), nameof(DockEverywhere),
        nameof(ShowWithStart), nameof(SlideTime), nameof(HideDelay), nameof(ClickActive), nameof(MiddleClickOpens), nameof(Bounce), nameof(LockDock),
        nameof(WindowPreviews), nameof(PreviewDelay), nameof(WindowPeek), nameof(PeekDelay),
        nameof(Genie), nameof(GenieOpenTime), nameof(GenieMinimizeTime), nameof(GenieCloseTime)
    ];

    void Reset(IEnumerable<string> names)
    {
        var fresh = new Settings();
        foreach (var name in names)
        {
            var p = typeof(Settings).GetProperty(name)!;
            p.SetValue(this, p.GetValue(fresh));
        }
    }

    public void ResetDock() => Reset(Look.Concat(Rest));

    /// <summary>Muda so o visual; itens e comportamento ficam como estao.</summary>
    public void UsePreset(string name)
    {
        Reset(Look);
        switch (name)
        {
            case "Compacta":
                IconSize = 38; Spacing = 6; Thickness = 62; EndSpace = 20; EdgeGap = 4; CornerRadius = 16; Magnification = 0.35;
                break;
            case "Minimalista":
                Blur = false; ShelfOpacity = 0; ShowShelfBorder = false; ShowDivider = false; Indicator = IndicatorStyle.Line; Spacing = 14;
                break;
            case "Windows":
                IconSize = 40; Magnification = 0; Spacing = 8; Thickness = 66; CornerRadius = 10; EdgeGap = 8; Indicator = IndicatorStyle.Line; IndicatorColor = "#0A84FF";
                break;
        }
    }
}
