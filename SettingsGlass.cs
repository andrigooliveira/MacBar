namespace MacBar;

/// <summary>Liquid Glass: vale para a dock, a barra, os paineis e os menus.</summary>
public sealed partial class Settings
{
    bool _glass;
    double _glassTint = 0.2, _glassBlur = 6, _glassDepth = 90, _glassBezel = 16, _glassDispersion = 0.02;

    public bool Glass { get => _glass; set => Set(ref _glass, value); }
    public double GlassTint { get => _glassTint; set => Set(ref _glassTint, Math.Clamp(value, 0, 0.9)); }
    public double GlassBlur { get => _glassBlur; set => Set(ref _glassBlur, Math.Clamp(value, 0, 30)); }
    /// <summary>Quanto o vidro entorta o que esta atras.</summary>
    public double GlassDepth { get => _glassDepth; set => Set(ref _glassDepth, Math.Clamp(value, 0, 160)); }
    public double GlassBezel { get => _glassBezel; set => Set(ref _glassBezel, Math.Clamp(value, 4, 40)); }
    /// <summary>Separacao das cores na borda, como em um prisma.</summary>
    public double GlassDispersion { get => _glassDispersion; set => Set(ref _glassDispersion, Math.Clamp(value, 0, 0.1)); }

    public void ResetGlass() => Reset([nameof(GlassTint), nameof(GlassBlur), nameof(GlassDepth), nameof(GlassBezel), nameof(GlassDispersion)]);
}
