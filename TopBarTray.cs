using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MacBar;

/// <summary>
/// Icones da bandeja na barra. A seta recolhe os que estao antes dela; com o botao direito, mostra a barra do Windows.
/// Arrastar muda a ordem, e passar um icone pela seta escolhe se ele some ou fica sempre a vista.
/// </summary>
public partial class TopBar
{
    TrayIcon? _trayHeld; // com o botao esquerdo apertado
    bool _trayDragging;
    double _trayFrom, _trayGrab; // onde o mouse apertou, e a distancia dali ao centro do icone
    uint _trayPress;
    RECT _trayWhere;

    void InitTray()
    {
        TrayShelf.Load();
        TrayRow.ItemsSource = TrayShelf.Folded;
        KeptRow.ItemsSource = TrayShelf.Kept;
        foreach (var row in new[] { TrayRow, KeptRow })
        {
            row.MouseDown += (_, e) => OnTrayMouse(e, true);
            row.MouseUp += (_, e) => OnTrayMouse(e, false);
        }
        // O mouse fica preso a barra: o icone e recriado quando troca de lado.
        Row.MouseMove += (_, e) => DragTray(e.GetPosition(Row).X);
        Row.MouseLeftButtonUp += (_, _) => ReleaseTray(true);
        Row.LostMouseCapture += (_, _) => ReleaseTray(false);
        TrayButton.MouseRightButtonUp += (_, _) => PeekTaskbar();
    }

    void ApplyTray()
    {
        var s = Settings.Current;
        if (s.ShowTray) TrayHost.Start(); else TrayHost.Stop();
        TrayRow.Visibility = If(s.ShowTray && (s.TrayExpanded || _trayDragging)); // recolhida, abre para receber o icone
        KeptRow.Visibility = If(s.ShowTray);
        TrayArrow.Text = s.TrayExpanded ? "\uE76C" : "\uE76B";
    }

    void OnTray(object s, RoutedEventArgs e) => Settings.Current.TrayExpanded = !Settings.Current.TrayExpanded;

    void OnTrayMouse(MouseButtonEventArgs e, bool down)
    {
        if (e.OriginalSource is not FrameworkElement { DataContext: TrayIcon icon } element) return;
        const uint contextMenu = 0x7B;
        var a = element.PointToScreen(new Point(0, 0));
        var b = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        var where = new RECT { Left = (int)a.X, Top = (int)a.Y, Right = (int)b.X, Bottom = (int)b.Y };
        if (e.ChangedButton == MouseButton.Left)
        {
            if (!down) return;
            HoldTray(icon, where, e.GetPosition(Row).X, e.ClickCount == 2);
            e.Handled = true;
            return;
        }
        uint[] messages = e.ChangedButton switch
        {
            MouseButton.Right when down => [0x204],
            MouseButton.Right => icon.Version >= 3 ? [0x205, contextMenu] : [0x205],
            MouseButton.Middle => [down ? 0x207u : 0x208u],
            _ => []
        };
        TrayHost.Click(icon, where, messages);
        e.Handled = true;
    }

    /// <summary>O clique so vai para o app ao soltar: ate la, pode ser um arraste.</summary>
    void HoldTray(TrayIcon icon, RECT where, double x, bool twice)
    {
        if (TrayCell(icon) is not { } cell) return;
        _trayHeld = icon;
        _trayWhere = where;
        _trayPress = twice ? 0x203u : 0x201u;
        _trayFrom = x;
        _trayGrab = _trayFrom - RestingCenter(cell);
        Row.CaptureMouse();
    }

    void ReleaseTray(bool click)
    {
        if (_trayHeld is not { } icon) return;
        var dragged = _trayDragging;
        _trayHeld = null; // antes de soltar o mouse, que chama este metodo de novo
        _trayDragging = false;
        Row.ReleaseMouseCapture();
        if (dragged) DropTray(icon);
        else if (click) TrayHost.Click(icon, _trayWhere, icon.Version >= 4 ? [_trayPress, 0x202, 0x400] : [_trayPress, 0x202]);
    }

    // ---- Arrastar ----

    void DragTray(double x)
    {
        if (_trayHeld is not { } icon) return;
        if (!TrayHost.Icons.Contains(icon)) { ReleaseTray(false); return; } // o app fechou no meio
        if (!_trayDragging)
        {
            if (Math.Abs(x - _trayFrom) < SystemParameters.MinimumHorizontalDragDistance) return;
            _trayDragging = true;
            ApplyTray();
            LiftTray(icon);
        }
        var center = Math.Clamp(x - _trayGrab, 0, Row.ActualWidth);
        MoveCarried(center);
        SlideTray(() => SortTray(icon, center));
    }

    /// <summary>Troca com os vizinhos cujo centro o icone ja passou. A seta e um deles.</summary>
    void SortTray(TrayIcon icon, double center)
    {
        UpdateLayout();
        for (var tries = TrayHost.Icons.Count + 1; tries > 0; tries--)
        {
            var cells = TrayCells();
            var at = cells.FindIndex(c => c.Icon == icon);
            if (at < 0) return;
            bool after;
            if (at + 1 < cells.Count && center > RestingCenter(cells[at + 1].Cell)) after = true;
            else if (at > 0 && center < RestingCenter(cells[at - 1].Cell)) after = false;
            else return;
            if (cells[at + (after ? 1 : -1)].Icon is { } neighbour) TrayShelf.Place(icon, neighbour, after);
            else TrayShelf.Cross(icon, keep: after);
            UpdateLayout();
        }
    }

    void DropTray(TrayIcon icon)
    {
        var from = Carried.TranslatePoint(new Point(Carried.ActualWidth / 2, 0), Row).X;
        Carried.Visibility = Visibility.Collapsed;
        Carried.Source = null;
        icon.Carried = false;
        icon.Refresh();
        TrayShelf.Save(); // os ajustes mudam e a bandeja volta a se recolher, se estava recolhida
        ApplyTray();
        UpdateLayout();
        if (TrayCell(icon) is { IsVisible: true } cell) Slide(cell, from - RestingCenter(cell));
    }

    /// <summary>Uma copia segue o mouse; o lugar do icone fica vazio.</summary>
    void LiftTray(TrayIcon icon)
    {
        UpdateLayout();
        if (TrayCell(icon) is not { } cell) return;
        const double size = 18; // um pouco maior que na fileira
        Carried.Width = Carried.Height = size * _size;
        Carried.Source = icon.Image;
        var middle = cell.TranslatePoint(new Point(0, cell.ActualHeight / 2), (UIElement)Content).Y;
        Carried.Margin = new Thickness(0, middle - Carried.Height / 2, 0, 0);
        Carried.Visibility = Visibility.Visible;
        icon.Carried = true;
        icon.Refresh();
    }

    void MoveCarried(double center)
    {
        var x = Row.TranslatePoint(new Point(center, 0), (UIElement)Content).X;
        Carried.Margin = new Thickness(x - Carried.Width / 2, Carried.Margin.Top, 0, 0);
    }

    FrameworkElement? TrayCell(TrayIcon icon) =>
        (TrayRow.ItemContainerGenerator.ContainerFromItem(icon) ?? KeptRow.ItemContainerGenerator.ContainerFromItem(icon)) as FrameworkElement;

    /// <summary>O que aparece, da esquerda para a direita. Sem icone, e a seta.</summary>
    List<(TrayIcon? Icon, FrameworkElement Cell)> TrayCells()
    {
        IEnumerable<(TrayIcon?, FrameworkElement)> Of(IEnumerable<TrayIcon> icons) =>
            icons.Where(i => i.Visibility == Visibility.Visible).Select(i => ((TrayIcon?)i, TrayCell(i)!)).Where(c => c.Item2 is not null);
        return [.. Of(TrayShelf.Folded), (null, TrayButton), .. Of(TrayShelf.Kept)];
    }

    static double Shifted(FrameworkElement cell) => (cell.RenderTransform as TranslateTransform)?.X ?? 0;

    /// <summary>Centro na barra, sem contar a animacao.</summary>
    double RestingCenter(FrameworkElement cell) => cell.TranslatePoint(new Point(cell.ActualWidth / 2, 0), Row).X - Shifted(cell);

    /// <summary>Faz a troca e deixa cada vizinho partir de onde estava.</summary>
    void SlideTray(Action change)
    {
        var before = TrayCells().ToDictionary(c => (object?)c.Icon ?? TrayButton, c => RestingCenter(c.Cell) + Shifted(c.Cell));
        var order = TrayShelf.Folded.Append(null).Concat(TrayShelf.Kept).ToList();
        change();
        if (order.SequenceEqual(TrayShelf.Folded.Append(null).Concat(TrayShelf.Kept))) return;
        foreach (var (icon, cell) in TrayCells())
            if (icon != _trayHeld && before.TryGetValue((object?)icon ?? TrayButton, out var old)) Slide(cell, old - RestingCenter(cell));
    }

    static void Slide(FrameworkElement cell, double from)
    {
        if (Math.Abs(from) < 0.5 && Shifted(cell) == 0) return;
        var move = new TranslateTransform();
        cell.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase() });
    }
}
