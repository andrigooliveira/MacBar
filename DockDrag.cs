using System.Windows.Controls;

namespace MacBar;

/// <summary>Animacao de reposicionar: o icone arrastado segue o mouse e os vizinhos deslizam para abrir espaco.</summary>
public partial class Dock
{
    double _mouseY, _grab; // _grab: distancia entre o mouse e o centro do icone quando foi pego

    /// <summary>Centro de cada item na janela, em unidades sem escala e sem contar o deslocamento da animacao.</summary>
    Dictionary<DockItem, double> Centers()
    {
        var cells = Cells();
        var total = cells.Sum(c => c?.CellWidth ?? DividerWidth);
        var x = Settings.Current.Alignment switch
        {
            DockAlignment.Left => SideMargin / _size + ShelfInset,
            DockAlignment.Right => (ActualWidth - SideMargin) / _size - ShelfInset - total,
            _ => (ActualWidth / _size - total) / 2 + Slide.X / _size
        };
        var centers = new Dictionary<DockItem, double>();
        foreach (var cell in cells)
        {
            var width = cell?.CellWidth ?? DividerWidth;
            if (cell is not null) centers[cell] = x + width / 2;
            x += width;
        }
        return centers;
    }

    void BeginDrag(DockItem item)
    {
        _dragging = true;
        _grab = Centers().TryGetValue(item, out var center) ? _pressedAt.X / _size - center : 0;
        Panel.SetZIndex(PinnedRow, _pinned.Contains(item) ? 1 : 0); // na frente da outra fileira tambem
        Panel.SetZIndex(RunningRow, _pinned.Contains(item) ? 0 : 1);
    }

    /// <summary>Faz a troca e deixa cada vizinho partir visualmente de onde estava.</summary>
    void Reorder(Action change)
    {
        var before = Centers();
        change();
        foreach (var (item, center) in Centers())
            if (item != _pressed && before.TryGetValue(item, out var old)) item.Shift(item.ShiftX + old - center, item.ShiftY, item.Lift);
        Animate();
    }

    /// <summary>Um quadro da animacao. true enquanto algo ainda se mexe.</summary>
    bool StepDrag(double dt)
    {
        static double Toward(double value, double target, double k) => Math.Abs(target - value) < 0.004 ? target : value + (target - value) * k;
        var k = 1 - Math.Exp(-dt / 0.07);
        var moving = false;
        foreach (var item in _pinned.Concat(_running))
        {
            if (_dragging && item == _pressed)
            {
                if (!Centers().TryGetValue(item, out var center)) continue;
                var lift = Toward(item.Lift, 0.14, k);
                item.Shift(_mouseX / _size - _grab - center, Math.Clamp((_mouseY - _pressedAt.Y) / _size, -45, 6), lift);
                moving |= lift != 0.14;
                continue;
            }
            if (item.ShiftX == 0 && item.ShiftY == 0 && item.Lift == 0) continue;
            item.Shift(Toward(item.ShiftX, 0, k), Toward(item.ShiftY, 0, k), Toward(item.Lift, 0, k));
            moving = true;
        }
        return moving;
    }
}
