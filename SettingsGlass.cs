namespace MacBar;

/// <summary>Liquid Glass: como ele e e em que partes aparece.</summary>
public sealed partial class Settings
{
    bool _glass, _glassDock = true, _glassBar = true, _glassPanels = true, _glassSearch = true, _glassStart = true, _glassMenus = true, _glassPreviews = true;
    double _glassTint = 0.2, _glassBlur = 6, _glassDepth = 90, _glassBezel = 16, _glassDispersion = 0.02;

    public bool Glass { get => _glass; set => Set(ref _glass, value); }
    public bool GlassDock { get => _glassDock; set => Set(ref _glassDock, value); }
    public bool GlassBar { get => _glassBar; set => Set(ref _glassBar, value); }
    public bool GlassPanels { get => _glassPanels; set => Set(ref _glassPanels, value); }
    public bool GlassSearch { get => _glassSearch; set => Set(ref _glassSearch, value); }
    public bool GlassStart { get => _glassStart; set => Set(ref _glassStart, value); }
    public bool GlassMenus { get => _glassMenus; set => Set(ref _glassMenus, value); }
    public bool GlassPreviews { get => _glassPreviews; set => Set(ref _glassPreviews, value); }
    public double GlassTint { get => _glassTint; set => Set(ref _glassTint, Math.Clamp(value, 0, 0.9)); }
    public double GlassBlur { get => _glassBlur; set => Set(ref _glassBlur, Math.Clamp(value, 0, 30)); }
    /// <summary>Quanto o vidro entorta o que esta atras.</summary>
    public double GlassDepth { get => _glassDepth; set => Set(ref _glassDepth, Math.Clamp(value, 0, 160)); }
    public double GlassBezel { get => _glassBezel; set => Set(ref _glassBezel, Math.Clamp(value, 4, 40)); }
    /// <summary>Separacao das cores na borda, como em um prisma.</summary>
    public double GlassDispersion { get => _glassDispersion; set => Set(ref _glassDispersion, Math.Clamp(value, 0, 0.1)); }

    public void ResetGlass() => Reset([nameof(GlassTint), nameof(GlassBlur), nameof(GlassDepth), nameof(GlassBezel), nameof(GlassDispersion)]);
}
