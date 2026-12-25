using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MacBar;

/// <summary>Ajustes aplicados na dock: tamanho, ampliacao e espaco reservado.</summary>
public partial class Dock
{
    readonly int _taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
    double _size = 1; // 1 = icones de 50 px
    bool _reserved;
    Trash? _trash;
    /// <summary>Espaco embaixo do icone: centralizado, com uma folga para o indicador.</summary>
    double IconBottom => (Shelf.Height - 52) / 2 + 2;

    void ApplySettings()
    {
        var s = Settings.Current;
        _size = s.IconSize / 50;
        Shelf.Height = s.Thickness;
        Shelf.Padding = new Thickness(s.EndSpace, 0, s.EndSpace, 0);
        Shelf.CornerRadius = new CornerRadius(Math.Min(s.CornerRadius, s.Thickness / 2));
        Shelf.HorizontalAlignment = s.Alignment switch
        {
            DockAlignment.Left => HorizontalAlignment.Left,
            DockAlignment.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        var side = s.Alignment == DockAlignment.Center ? 0 : SideMargin;
        Shelf.Margin = new Thickness(side, 0, side, s.EdgeGap);
        var line = s.Indicator == IndicatorStyle.Line;
        Resources["CellHeight"] = s.Thickness - 2;
        Resources["IconMargin"] = new Thickness(0, 0, 0, IconBottom);
        Resources["DotMargin"] = new Thickness(0, 0, 0, Math.Min(4, (IconBottom - 4) / 2));
        Resources["DotWidth"] = line ? 16.0 : 4.0;
        Resources["DotHeight"] = line ? 3.0 : 4.0;
        Resources["PlateInset"] = new Thickness(s.IconPlate ? 8 : 0);
        PaintShelf();
        SyncSpecials();
        Shelf.LayoutTransform = new ScaleTransform(_size, _size);
        Resources["TipOffset"] = -(Overflow + 8);
        foreach (var item in Cells()) item?.ApplySettings();
        if (_hwnd == IntPtr.Zero) return;
        Place();
        Reserve();
        if (_tucked) SlideToRest();
        _refresh.Start(); // apps abertos podem ter entrado ou saido
        Animate();
    }

    void PaintShelf()
    {
        var s = Settings.Current;
        var fill = Ui.ColorOf(s.ShelfColor) ?? (Theme.IsLight ? Color.FromRgb(0xF0, 0xF0, 0xF2) : Color.FromRgb(0x30, 0x30, 0x34));
        Glass.Margin = new Thickness(-ShelfInset, -1, -ShelfInset, -1); // por cima do contorno tambem
        Glass.Corner = Shelf.CornerRadius.TopLeft;
        fill.A = (byte)Math.Max(1, OnGlass ? 0 : s.ShelfOpacity * 255); // com 0 o clique atravessaria a janela
        Shelf.Background = new SolidColorBrush(fill);
        if (s.ShowShelfBorder) Shelf.SetResourceReference(Border.BorderBrushProperty, "ShelfBorder");
        else Shelf.BorderBrush = Brushes.Transparent;
        var dot = Ui.ColorOf(s.IndicatorColor) ?? (Theme.IsLight ? Color.FromRgb(0x1D, 0x1D, 0x1F) : Colors.White);
        Resources["DotBrush"] = new SolidColorBrush(dot) { Opacity = 0.9 };
        Resources["PlateBrush"] = !s.IconPlate ? Brushes.Transparent : new SolidColorBrush(Theme.IsLight ? Colors.White : Color.FromRgb(0x3A, 0x3A, 0x3E));
    }

    /// <summary>Poe ou tira o Iniciar e a Lixeira.</summary>
    void SyncSpecials()
    {
        var s = Settings.Current;
        if (!s.ShowStart) _lead.Clear();
        else if (_lead.Count == 0) _lead.Add(new DockItem(DockItem.StartKey, Tr("Iniciar")));
        if (!s.ShowTrash)
        {
            _trash?.Stop();
            _trash = null;
            foreach (var item in _tail.Where(t => !t.IsFolder).ToList()) _tail.Remove(item);
        }
        else if (_trash is null) _tail.Add((_trash = new Trash()).Item);
        UpdateDivider();
        if (_hwnd != IntPtr.Zero) SyncBadges();
    }

    /// <summary>Se a dock nunca se esconde, as janelas maximizadas terminam acima dela, como no Mac.</summary>
    void Reserve()
    {
        if (Settings.Current.DockHiding != DockHiding.Never) { Release(); return; }
        const uint bottom = 3;
        var d = APPBARDATA.For(_hwnd);
        if (!_reserved) Native.SHAppBarMessage(Native.ABM_NEW, ref d);
        _reserved = true;
        var (m, scale) = Area;
        d.uEdge = bottom;
        d.rc = new RECT { Left = m.Left, Right = m.Right, Bottom = m.Bottom, Top = m.Bottom - (int)((Shelf.Height * _size + 2 * Gap) * scale) };
        Native.SHAppBarMessage(Native.ABM_SETPOS, ref d);
    }

    void Release()
    {
        if (!_reserved) return;
        _reserved = false;
        var d = APPBARDATA.For(_hwnd);
        Native.SHAppBarMessage(Native.ABM_REMOVE, ref d);
    }
}
