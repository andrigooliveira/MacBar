using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace MacBar;

/// <summary>Movimento da dock: zoom sob o mouse e o vidro que acompanha a prateleira.</summary>
public partial class Dock
{
    const double DividerWidth = 13, SideMargin = 12;
    static double ShelfInset => 1 + Settings.Current.EndSpace; // borda + ponta livre
    double TuckedY => Shelf.Height * _size + Gap + 4;
    /// <summary>Quanto o maior icone passa do topo da prateleira.</summary>
    double Overflow => Math.Max(0, 50 * (1 + Settings.Current.Magnification) - (Shelf.Height - 2 - IconBottom)) * _size;

    bool OnGlass => IsMain && GlassPane.On(GlassRole.Dock);
    bool UsesBackdrop => Settings.Current.Blur && !OnGlass;

    readonly Backdrop _backdrop = new();
    readonly Stopwatch _frame = new();
    double _zoom, _mouseX;
    bool _hover, _animating;

    /// <summary>Roda quadro a quadro so enquanto algo se mexe; parada, a dock nao gasta CPU.</summary>
    void Animate()
    {
        if (_animating) return;
        _animating = true;
        _frame.Restart();
        CompositionTarget.Rendering += OnFrame;
    }

    void StopAnimating()
    {
        _animating = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    void OnFrame(object? sender, EventArgs e)
    {
        var dt = _frame.Elapsed.TotalSeconds;
        _frame.Restart();
        double target = _hover && !_dragging && !_menuOpen && !_tucked ? 1 : 0;
        _zoom += (target - _zoom) * (1 - Math.Exp(-dt / 0.05));
        if (Math.Abs(target - _zoom) < 0.004) _zoom = target;

        ApplyZoom();
        var dragging = StepDrag(dt);
        SyncBackdrop();
        var sliding = Math.Abs(Slide.Y - (_tucked ? TuckedY : 0)) > 0.1;
        if (_zoom == target && !sliding && !dragging) { StopAnimating(); PublishGenie(); }
    }

    /// <summary>Borda esquerda da prateleira na janela, sem o deslocamento do zoom.</summary>
    double ShelfLeft
    {
        get
        {
            var width = Shelf.ActualWidth * _size;
            return Settings.Current.Alignment switch
            {
                DockAlignment.Left => SideMargin,
                DockAlignment.Right => ActualWidth - SideMargin - width,
                _ => (ActualWidth - width) / 2
            };
        }
    }

    /// <summary>Todos os itens em ordem; null e uma divisoria.</summary>
    List<DockItem?> Cells()
    {
        List<DockItem?> cells = [.. _lead, .. _pinned];
        if (Divider.Visibility == Visibility.Visible) cells.Add(null);
        cells.AddRange(_running);
        if (TrashDivider.Visibility == Visibility.Visible) cells.Add(null);
        cells.AddRange(_tail);
        return cells;
    }

    /// <summary>Quanto a dock cresce com o mouse em um ponto dela, e quanto disso fica a esquerda do mouse.</summary>
    (double Growth, double Before) Wave(List<DockItem?> cells, double mouse, bool apply)
    {
        double x = 0, growth = 0, before = 0, item = ItemWidth, reach = Settings.Current.Reach;
        foreach (var cell in cells)
        {
            if (cell is null) { x += DividerWidth; continue; }
            var distance = Math.Abs(mouse - (x + item / 2));
            var wave = distance < reach ? (Math.Cos(Math.PI * distance / reach) + 1) / 2 : 0;
            var zoom = 1 + Settings.Current.Magnification * _zoom * wave;
            if (apply) cell.Zoom = zoom;
            var extra = item * (zoom - 1);
            growth += extra;
            before += extra * Math.Clamp((mouse - x) / item, 0, 1);
            x += item;
        }
        return (growth, before);
    }

    void ApplyZoom()
    {
        var cells = Cells();
        var baseWidth = cells.Sum(c => c is null ? DividerWidth : ItemWidth);
        // Posicao do mouse na dock sem zoom, para o calculo nao correr atras de si mesmo.
        if (Settings.Current.Alignment == DockAlignment.Center)
        {
            var (growth, before) = Wave(cells, (_mouseX - ActualWidth / 2) / _size + baseWidth / 2, true);
            Slide.X = (growth / 2 - before) * _size; // mantem sob o mouse o mesmo icone que estava la
            return;
        }

        // Num canto a borda fica parada, entao procura o ponto da dock que o zoom leva ate o mouse.
        Slide.X = 0;
        var left = Settings.Current.Alignment == DockAlignment.Left;
        var mouse = left ? (_mouseX - SideMargin) / _size - ShelfInset : baseWidth + ShelfInset - (ActualWidth - SideMargin - _mouseX) / _size;
        double lo = 0, hi = baseWidth;
        for (var i = 0; i < 16; i++)
        {
            var mid = (lo + hi) / 2;
            var (growth, before) = Wave(cells, mid, false);
            if (mid + (left ? before : before - growth) < mouse) lo = mid; else hi = mid;
        }
        Wave(cells, (lo + hi) / 2, true);
    }

    void SyncBackdrop()
    {
        Glass.Follow();
        if (!UsesBackdrop || _tucked && Slide.Y >= TuckedY - 0.5) { _backdrop.Conceal(); return; }
        // Recuo minimo para o canto do Windows (8 px) caber inteiro no canto arredondado da prateleira.
        var inset = Math.Max(1, (Math.Min(Settings.Current.CornerRadius, Shelf.Height / 2) * _size - 8) * 0.293 + 0.5);
        var (m, scale) = Area;
        var width = Shelf.ActualWidth * _size - 2 * inset;
        if (width <= 0) return;
        var left = m.Left + (ShelfLeft + Slide.X + inset) * scale;
        var top = m.Bottom - (Shelf.Height * _size + Gap - Slide.Y - inset) * scale;
        _backdrop.Place((int)Math.Round(left), (int)Math.Round(top), (int)Math.Round(width * scale), (int)Math.Round((Shelf.Height * _size - 2 * inset) * scale));
    }
}
