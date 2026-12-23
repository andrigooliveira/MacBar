using System.Windows.Threading;

namespace MacBar;

/// <summary>Quando mostrar e fechar a previa das janelas.</summary>
public partial class Dock
{
    const int SwitchDelay = 80, LeaveDelay = 250;

    readonly DispatcherTimer _previewTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
    WindowPreview? _preview;
    DockItem? _hoverItem, _mutedItem; // _mutedItem: foi clicado; so volta a mostrar a previa depois que o mouse sair dele
    long _hoverSince, _awaySince;

    bool PreviewOpen => _preview?.Item is not null;

    /// <summary>O mouse esta sobre este item, ou sobre nenhum.</summary>
    void HoverItem(DockItem? item)
    {
        if (item != _mutedItem) _mutedItem = null;
        if (item == _hoverItem) return;
        _hoverItem = item;
        _hoverSince = Environment.TickCount64;
        if (item is not null && Settings.Current.WindowPreviews) _previewTimer.Start();
    }

    /// <summary>Clique ou menu: a previa sai da frente.</summary>
    void MutePreview()
    {
        _mutedItem = _hoverItem;
        ClosePreview();
    }

    void ClosePreview()
    {
        _awaySince = 0;
        _preview?.Dismiss();
    }

    /// <summary>Roda so com o mouse na dock ou com a previa aberta.</summary>
    void WatchPreview()
    {
        var now = Environment.TickCount64;
        var open = _preview?.Item;
        var allowed = Settings.Current.WindowPreviews && !_tucked && !_menuOpen && _pressed is null;
        if (!allowed) ClosePreview();
        else if (_hoverItem is { IsSpecial: false, IsRunning: true } item && item != _mutedItem)
        {
            _awaySince = 0;
            // Com a previa ja aberta, passar para o icone vizinho troca quase na hora.
            if (item != open && now - _hoverSince >= (open is null ? Settings.Current.PreviewDelay : SwitchDelay)) OpenPreview(item);
        }
        else if (open is not null)
        {
            if (_hoverItem is null && OnPreview()) _awaySince = 0;
            else if (_awaySince == 0) _awaySince = now;
            else if (now - _awaySince >= LeaveDelay) ClosePreview();
        }
        if (_hoverItem is null && !PreviewOpen) _previewTimer.Stop();
    }

    bool OnPreview()
    {
        Native.GetCursorPos(out var c);
        var scale = Native.PrimaryMonitor().Scale;
        return _preview!.Holds(c, (int)((PreviewLift - Shelf.Height * _size - Gap) * scale));
    }

    /// <summary>Distancia da borda da tela ate a previa: acima do maior icone.</summary>
    double PreviewLift => Shelf.Height * _size + Gap + Overflow + 10;

    void OpenPreview(DockItem item)
    {
        if (!Centers().TryGetValue(item, out var center)) return;
        if (_preview is null)
        {
            _preview = new WindowPreview(this);
            _preview.Picked += ClosePreview;
        }
        var (m, scale) = Native.PrimaryMonitor();
        _preview.Open(item, m.Left + (int)(center * _size * scale), m.Bottom - (int)(PreviewLift * scale));
    }

    /// <summary>As janelas abertas mudaram.</summary>
    void SyncPreview()
    {
        if (_preview?.Item is not { } item) return;
        if (item.IsRunning && Cells().Contains(item)) _preview.Sync();
        else ClosePreview();
    }
}
