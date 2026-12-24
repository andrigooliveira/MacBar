using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MacBar;

/// <summary>Reposicionar os fixados do iniciar com o mesmo movimento da dock: o arrastado segue o mouse e os vizinhos deslizam.</summary>
public sealed partial class Launchpad
{
    const double Lift = 1.1, Slack = 10; // Slack: quanto o arrastado pode passar da borda da grade

    Point _origin; // onde o arrastado estava ao ser pego

    static Point Seat(LaunchTile tile) => (Point)VisualTreeHelper.GetOffset(tile);

    /// <summary>Muda a grade e deixa cada fixado partir de onde estava na tela. Quem acabou de entrar cresce no lugar.</summary>
    void Rearrange(Action change)
    {
        var seen = _pinGrid.IsVisible && _pinGrid.ActualWidth > 0;
        var before = _pinGrid.Children.Cast<LaunchTile>().ToDictionary(t => t, t => Seat(t) + t.Shift);
        change();
        if (!seen) return;
        _pinGrid.UpdateLayout();
        foreach (LaunchTile tile in _pinGrid.Children)
        {
            if (tile == _held) continue; // este segue o mouse
            if (!before.TryGetValue(tile, out var old)) tile.Appear();
            else if ((old - Seat(tile)).Length > 0.5) tile.Glide(old - Seat(tile));
        }
    }

    void Grab(LaunchTile tile, Point at)
    {
        _grabbed = at;
        _origin = Seat(tile) + tile.Shift;
    }

    void Follow(LaunchTile tile, Point at)
    {
        var to = _origin + (at - _grabbed);
        to.X = Math.Clamp(to.X, -Slack, Math.Max(0, _pinGrid.ActualWidth - tile.ActualWidth) + Slack);
        to.Y = Math.Clamp(to.Y, -Slack, Math.Max(0, _pinGrid.ActualHeight - tile.ActualHeight) + Slack);
        tile.Hold(to - Seat(tile));
    }

    void PickUp(LaunchTile tile)
    {
        _dragging = true;
        _held = tile;
        foreach (LaunchTile other in _pinGrid.Children) Panel.SetZIndex(other, other == tile ? 1 : 0);
        tile.Zoom(Lift);
    }
}

public sealed partial class LaunchTile
{
    readonly TranslateTransform _shift = new();
    readonly ScaleTransform _zoom = new();

    /// <summary>Distancia, agora, entre onde aparece e o seu lugar na grade.</summary>
    public Vector Shift => new(_shift.X, _shift.Y);

    void Prepare()
    {
        RenderTransformOrigin = new(0.5, 0.5);
        RenderTransform = new TransformGroup { Children = { _zoom, _shift } };
    }

    /// <summary>Fica parado a esta distancia do lugar.</summary>
    public void Hold(Vector from)
    {
        _shift.BeginAnimation(TranslateTransform.XProperty, null);
        _shift.BeginAnimation(TranslateTransform.YProperty, null);
        (_shift.X, _shift.Y) = (from.X, from.Y);
    }

    /// <summary>Desliza desta distancia ate o lugar.</summary>
    public void Glide(Vector from)
    {
        Hold(from); // vale ate o primeiro quadro: outra troca antes dele parte daqui, sem salto
        _shift.BeginAnimation(TranslateTransform.XProperty, Ease(from.X, 0));
        _shift.BeginAnimation(TranslateTransform.YProperty, Ease(from.Y, 0));
    }

    public void Zoom(double to)
    {
        _zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(_zoom.ScaleX, to));
        _zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(_zoom.ScaleY, to));
    }

    public void Appear()
    {
        _zoom.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(0.6, 1));
        _zoom.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(0.6, 1));
        BeginAnimation(OpacityProperty, Ease(0, 1));
    }

    /// <summary>A mesma curva da dock: cada 0,07 s vence dois tercos do caminho.</summary>
    static DoubleAnimation Ease(double from, double to) =>
        new(from, to, TimeSpan.FromMilliseconds(350)) { EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 } };
}
