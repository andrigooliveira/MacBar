using System.Windows;
using System.Windows.Threading;

namespace MacBar;

/// <summary>O painel da musica abre com o mouse parado na ilha e fecha quando ele sai dos dois. Um clique no nome o mantem aberto.</summary>
public partial class TopBar
{
    const int HoverOpen = 250, HoverClose = 300; // passar por cima a caminho de outro item nao abre nada

    readonly DispatcherTimer _hoverTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    Flyout? _peeked; // aberto pelo mouse, ainda sem clique
    long _overSince, _outSince;
    bool _dismissed; // fechado com um clique: so volta a abrir depois que o mouse sair

    void InitHover()
    {
        _hoverTimer.Tick += (_, _) =>
        {
            Native.GetCursorPos(out var c);
            WatchIsland(c, GetAsyncKeyState(1) < 0, Environment.TickCount64);
        };
        Island.MouseEnter += (_, _) => { if (Settings.Current.MediaHover) _hoverTimer.Start(); };
    }

    void WatchIsland(Native.POINT c, bool pressed, long now)
    {
        var over = HasPanel && _fits && Shown && Inside(ScreenBox(Island), c);
        if (_peeked is { } panel)
        {
            _overSince = 0;
            if (over || panel.Holds(c, BarBottom)) _outSince = 0;
            else if (_outSince == 0) _outSince = now;
            else if (now - _outSince >= HoverClose) panel.CloseOnce();
            return;
        }
        if (!over)
        {
            _hoverTimer.Stop();
            _overSince = _outSince = 0;
            _dismissed = false;
            return;
        }
        if (pressed || _dismissed || InUse || _spotlight is not null) _overSince = 0;
        else if (_overSince == 0) _overSince = now;
        else if (now - _overSince >= HoverOpen) Peek();
    }

    double BarBottom => ScreenBox(Island).Bottom;

    static Rect ScreenBox(FrameworkElement item) => new(item.PointToScreen(new Point()), item.PointToScreen(new Point(item.ActualWidth, item.ActualHeight)));

    static bool Inside(Rect box, Native.POINT c) => c.X >= box.Left && c.X < box.Right && c.Y >= Math.Min(box.Top, 0) && c.Y < box.Bottom;

    void Peek()
    {
        _overSince = _outSince = 0;
        var panel = _peeked = _flyout = new Flyout(MediaButton, IslandPanel(), Tr("Tocando agora"), Island) { ShowActivated = false }; // quem esta digitando nao perde o foco
        panel.Closed += (_, _) => { if (_peeked == panel) _peeked = null; };
        panel.Show();
    }

    void OnMedia(object s, RoutedEventArgs e)
    {
        if (!HasPanel) return;
        if (_peeked is { } panel)
        {
            _peeked = null; // de agora em diante so um clique fecha
            panel.Activate();
            return;
        }
        _dismissed = true;
        Toggle(MediaButton, IslandPanel, Tr("Tocando agora"), Island);
    }
}
