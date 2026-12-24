using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

namespace MacBar;

/// <summary>Liga o Glass.hlsl ao WPF. Os numeros de cada registro estao explicados la.</summary>
public sealed class GlassEffect : ShaderEffect
{
    static readonly PixelShader Shader = new() { UriSource = new Uri("pack://application:,,,/MacBar;component/Glass.ps"), ShaderRenderMode = ShaderRenderMode.HardwareOnly };

    static DependencyProperty Register(string name, int index) =>
        DependencyProperty.Register(name, typeof(Point4D), typeof(GlassEffect), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(index)));

    public static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty("Input", typeof(GlassEffect), 0);
    public static readonly DependencyProperty BackProperty = RegisterPixelShaderSamplerProperty("Back", typeof(GlassEffect), 1, SamplingMode.Bilinear);
    public static readonly DependencyProperty ShapeProperty = Register("Shape", 0), MapProperty = Register("Map", 1), LensProperty = Register("Lens", 2),
        TintProperty = Register("Tint", 3), LightProperty = Register("Light", 4);

    public GlassEffect()
    {
        PixelShader = Shader;
        foreach (var p in new[] { InputProperty, BackProperty, ShapeProperty, MapProperty, LensProperty, TintProperty, LightProperty }) UpdateShaderValue(p);
    }

    public Brush Back { set => SetValue(BackProperty, value); }
    public Point4D Shape { set => SetValue(ShapeProperty, value); }
    public Point4D Map { set => SetValue(MapProperty, value); }
    public Point4D Lens { set => SetValue(LensProperty, value); }
    public Point4D Tint { set => SetValue(TintProperty, value); }
    public Point4D Light { set => SetValue(LightProperty, value); }
}
