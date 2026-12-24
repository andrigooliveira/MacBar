namespace MacBar;

public enum StartPlace { Center, Left, Right, Middle }
public enum StartPage { Pinned, All }
public enum StartList { Grid, Letters, Rows }
/// <summary>Duracao em milissegundos.</summary>
public enum StartFade { None = 0, Fast = 110, Soft = 260 }

/// <summary>Menu iniciar do MacBar, no lugar do menu do Windows.</summary>
public sealed partial class Settings
{
    bool _ownStart = true, _startRecents = true, _startNames = true;
    bool _startAccount = true, _startHome = true, _startDocuments, _startDownloads, _startGear = true, _startPower = true;
    StartPlace _startPlace = StartPlace.Center;
    StartPage _startPage = StartPage.Pinned;
    StartList _startList = StartList.Grid;
    StartFade _startFade = StartFade.Fast;
    double _startColumns = 6, _startIcon = 48, _startSpacing = 56, _startHeight = 432, _startText = 12, _startCorner = 18, _startOpacity = 0.97, _startRecentCount = 6;
    string _startColor = "Auto";

    public bool OwnStart { get => _ownStart; set => Set(ref _ownStart, value); }
    public StartPlace StartPlace { get => _startPlace; set => Set(ref _startPlace, value); }

    // Tamanho
    public double StartColumns { get => _startColumns; set => Set(ref _startColumns, Math.Clamp(Math.Round(value), 4, 10)); }
    /// <summary>Altura da area dos programas, sem a busca e o rodape.</summary>
    public double StartHeight { get => _startHeight; set => Set(ref _startHeight, Math.Clamp(value, 240, 900)); }
    public double StartIcon { get => _startIcon; set => Set(ref _startIcon, Math.Clamp(value, 28, 80)); }
    public double StartSpacing { get => _startSpacing; set => Set(ref _startSpacing, Math.Clamp(value, 24, 90)); }
    public bool StartNames { get => _startNames; set => Set(ref _startNames, value); }
    public double StartText { get => _startText; set => Set(ref _startText, Math.Clamp(value, 10, 16)); }

    // Visual. A cor e "Auto", que segue o tema, ou #RRGGBB.
    public string StartColor { get => _startColor; set => Set(ref _startColor, value ?? "Auto"); }
    public double StartOpacity { get => _startOpacity; set => Set(ref _startOpacity, Math.Clamp(value, 0.4, 1)); }
    public double StartCorner { get => _startCorner; set => Set(ref _startCorner, Math.Clamp(value, 0, 36)); }
    public StartFade StartFade { get => _startFade; set => Set(ref _startFade, value); }

    // Conteudo
    public StartPage StartPage { get => _startPage; set => Set(ref _startPage, value); }
    public StartList StartList { get => _startList; set => Set(ref _startList, value); }
    public bool StartRecents { get => _startRecents; set => Set(ref _startRecents, value); }
    public double StartRecentCount { get => _startRecentCount; set => Set(ref _startRecentCount, Math.Clamp(Math.Round(value), 2, 12)); }

    // Rodape
    public bool StartAccount { get => _startAccount; set => Set(ref _startAccount, value); }
    public bool StartHome { get => _startHome; set => Set(ref _startHome, value); }
    public bool StartDocuments { get => _startDocuments; set => Set(ref _startDocuments, value); }
    public bool StartDownloads { get => _startDownloads; set => Set(ref _startDownloads, value); }
    public bool StartGear { get => _startGear; set => Set(ref _startGear, value); }
    public bool StartPower { get => _startPower; set => Set(ref _startPower, value); }

    static readonly string[] StartLook =
    [
        nameof(StartColumns), nameof(StartHeight), nameof(StartIcon), nameof(StartSpacing), nameof(StartNames), nameof(StartText),
        nameof(StartColor), nameof(StartOpacity), nameof(StartCorner), nameof(StartFade)
    ];
    static readonly string[] StartRest =
    [
        nameof(StartPlace), nameof(StartPage), nameof(StartList), nameof(StartRecents), nameof(StartRecentCount),
        nameof(StartAccount), nameof(StartHome), nameof(StartDocuments), nameof(StartDownloads), nameof(StartGear), nameof(StartPower)
    ];

    public void ResetStart() => Reset(StartLook.Concat(StartRest));

    /// <summary>Muda so o visual; o conteudo fica como esta.</summary>
    public void UseStartPreset(string name)
    {
        Reset(StartLook);
        switch (name)
        {
            case "Compacto": StartColumns = 5; StartHeight = 320; StartIcon = 36; StartSpacing = 48; StartText = 11; StartCorner = 14; break;
            case "Grande": StartColumns = 8; StartHeight = 640; StartIcon = 64; StartSpacing = 64; StartText = 13; StartCorner = 24; break;
            case "SoIcones": StartColumns = 8; StartHeight = 340; StartNames = false; StartSpacing = 32; break;
        }
    }
}
