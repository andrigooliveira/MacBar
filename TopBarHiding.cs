using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Threading;

namespace MacBar;

/// <summary>
/// Barra que se recolhe: some por inteiro, para nao marcar telas OLED, e desce quando o mouse encosta no topo.
/// Ela encolhe em vez de subir, porque acima pode haver outro monitor.
/// </summary>
public partial class TopBar
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    const int TouchTime = 150, LeaveTime = 450; // um toque de passagem no topo nao chama a barra
    const double RevealTime = 0.18;

    readonly DispatcherTimer _edgeTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    readonly System.Diagnostics.Stopwatch _frame = new();
    bool _wanted = true, _sliding;
    double _reveal = 1; // 0 recolhida, 1 inteira
    long _touchSince, _awaySince;

    bool Hides => Settings.Current.HideBar;
    bool Shown => !_concealed && _reveal > 0;

    /// <summary>Um menu ou painel dela esta aberto.</summary>
    bool InUse => _menuOpen || _trayHeld is not null || new[] { SystemButton, AppButton, WindowButton, ClockButton, ControlButton, UpdateButton, SearchButton, NetworkButton, BluetoothButton, VolumeButton, BatteryButton, MediaButton, TrayButton }
        .Any(b => (string?)b.Tag == "open");

    void ApplyHiding()
    {
        if (Hides == _edgeTimer.IsEnabled) return;
        _touchSince = _awaySince = 0;
        if (Hides) { _edgeTimer.Start(); return; }
        _edgeTimer.Stop();
        Reveal(true);
    }

    void WatchTop()
    {
        Native.GetCursorPos(out var c);
        WatchTop(c, GetAsyncKeyState(1) < 0, Environment.TickCount64);
    }

    /// <summary>pressed: botao do mouse apertado, como ao arrastar uma janela para o topo.</summary>
    void WatchTop(Native.POINT c, bool pressed, long now)
    {
        var m = Native.PrimaryMonitor().Bounds;
        var inside = c.X >= m.Left && c.X < m.Right && c.Y >= m.Top;
        if (_wanted)
        {
            if (inside && c.Y < _slot.Bottom + 4 || InUse || now < _callUntil) _awaySince = 0;
            else if (_awaySince == 0) _awaySince = now;
            else if (now - _awaySince >= LeaveTime) Reveal(false);
            return;
        }
        if (_concealed || pressed || !inside || c.Y > m.Top + 1) _touchSince = 0;
        else if (_touchSince == 0) _touchSince = now;
        else if (now - _touchSince >= TouchTime) Reveal(true);
    }

    void Reveal(bool on)
    {
        _wanted = on;
        _touchSince = _awaySince = 0;
        if (_sliding || _reveal == (on ? 1 : 0)) return;
        _sliding = true;
        _frame.Restart();
        CompositionTarget.Rendering += OnSlide;
    }

    void OnSlide(object? sender, EventArgs e)
    {
        var step = _frame.Elapsed.TotalSeconds / RevealTime;
        _frame.Restart();
        _reveal = Math.Clamp(_reveal + (_wanted ? step : -step), 0, 1);
        MoveBar();
        if (_reveal == (_wanted ? 1 : 0)) StopSliding();
    }

    void StopSliding()
    {
        _sliding = false;
        CompositionTarget.Rendering -= OnSlide;
    }
}
