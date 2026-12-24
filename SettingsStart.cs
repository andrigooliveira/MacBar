namespace MacBar;

public enum StartPlace { Center, Left }

/// <summary>Menu iniciar do MacBar, no lugar do menu do Windows.</summary>
public sealed partial class Settings
{
    bool _ownStart = true, _startRecents = true;
    StartPlace _startPlace = StartPlace.Center;
    double _startColumns = 6, _startIcon = 48;

    public bool OwnStart { get => _ownStart; set => Set(ref _ownStart, value); }
    public StartPlace StartPlace { get => _startPlace; set => Set(ref _startPlace, value); }
    public double StartColumns { get => _startColumns; set => Set(ref _startColumns, Math.Clamp(Math.Round(value), 5, 9)); }
    public double StartIcon { get => _startIcon; set => Set(ref _startIcon, Math.Clamp(value, 32, 72)); }
    public bool StartRecents { get => _startRecents; set => Set(ref _startRecents, value); }
}
