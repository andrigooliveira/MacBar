using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MacBar;

/// <summary>Programas fixados no iniciar, em %USERPROFILE%\.macbar\inicio.json. Comeca com os da dock e alguns do Windows.</summary>
public static class StartPins
{
    static readonly string FilePath = Path.Combine(PinStore.Folder, "inicio.json");
    static readonly string[] Basics =
    [
        "windows.immersivecontrolpanel_", "Microsoft.WindowsStore_", "Microsoft.Windows.Photos_", "Microsoft.WindowsCalculator_", "Microsoft.WindowsNotepad_",
        "Microsoft.Paint_", "Microsoft.ScreenSketch_", "Microsoft.WindowsAlarms_", "Microsoft.WindowsTerminal_", "Microsoft.WindowsCamera_"
    ];

    public static (List<Pin> Pins, bool Fresh) Load() => PinStore.Read(FilePath) is { } pins ? (pins, false) : (PinStore.Load(), true);

    public static void Save(IEnumerable<Pin> pins) => PinStore.Write(FilePath, pins);

    /// <summary>Completa a primeira lista. false enquanto os programas nao foram lidos.</summary>
    public static bool Fill(List<Pin> pins)
    {
        foreach (var id in Basics)
            if (Finder.Apps.FirstOrDefault(a => a.Key.StartsWith(id, StringComparison.OrdinalIgnoreCase)) is { } app && !pins.Any(p => Same(p, app))) pins.Add(new(app.Key, app.Name));
        return Finder.Apps.Count > 0;
    }

    /// <summary>Tira se ja estiver; senao, poe no fim.</summary>
    public static void Toggle(List<Pin> pins, Hit app)
    {
        if (pins.RemoveAll(p => Same(p, app)) == 0) pins.Add(new(app.Key, app.Name));
    }

    /// <summary>O mesmo programa pode vir pelo caminho (dock) ou pelo identificador (lista do Windows); o nome e igual.</summary>
    public static bool Same(Pin pin, Hit app) =>
        pin.Key.Equals(app.Key, StringComparison.OrdinalIgnoreCase) || string.Equals(pin.Name, app.Name, StringComparison.CurrentCultureIgnoreCase);
}

/// <summary>A conta do Windows.</summary>
static class Account
{
    [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern byte GetUserNameExW(int format, StringBuilder name, ref int size);

    public static string DisplayName { get; } = Read();

    static string Read()
    {
        const int display = 3;
        var size = 256;
        var name = new StringBuilder(size);
        return GetUserNameExW(display, name, ref size) != 0 && name.Length > 0 ? name.ToString() : Environment.UserName;
    }
}

public sealed partial class Launchpad
{
    Point _grabbed;
    LaunchTile? _held;
    bool _dragging;

    void SavePins() => StartPins.Save(_pins);

    /// <summary>Arrastar um fixado muda a ordem: ele troca de lugar conforme passa pelos outros.</summary>
    void AllowDrag(LaunchTile tile)
    {
        tile.MouseLeftButtonDown += (_, e) => { Grab(tile, e.GetPosition(_pinGrid)); tile.CaptureMouse(); };
        tile.MouseMove += (_, e) => { if (tile.IsMouseCaptured) DragTo(tile, e.GetPosition(_pinGrid)); };
        tile.PreviewMouseLeftButtonUp += (_, e) =>
        {
            tile.ReleaseMouseCapture();
            e.Handled = _dragging; // soltar depois de arrastar nao abre o programa
        };
        tile.LostMouseCapture += (_, _) => LetGo(tile);
    }

    void DragTo(LaunchTile tile, Point at)
    {
        if (!_dragging && (at - _grabbed).Length < 8) return;
        if (!_dragging) { Choose(tile); PickUp(tile); }
        var columns = _pinGrid.Columns;
        var column = Math.Clamp((int)(at.X / (_pinGrid.ActualWidth / columns)), 0, columns - 1);
        var row = Math.Max(0, (int)(at.Y / tile.ActualHeight));
        var to = Math.Min(row * columns + column, _pins.Count - 1);
        var from = _pinGrid.Children.IndexOf(tile);
        if (to != from) Rearrange(() =>
        {
            // Move os vizinhos, e nao ele: tirar da tela quem segura o mouse o soltaria.
            var step = to > from ? 1 : -1;
            for (var i = from; i != to; i += step)
            {
                var other = _pinGrid.Children[i + step];
                _pinGrid.Children.RemoveAt(i + step);
                _pinGrid.Children.Insert(i, other);
                (_pins[i], _pins[i + step]) = (_pins[i + step], _pins[i]);
            }
        });
        Follow(tile, at);
    }

    void LetGo(LaunchTile tile)
    {
        if (!_dragging) return;
        _held = null;
        tile.Glide(tile.Shift);
        tile.Zoom(1);
        SavePins();
        Dispatcher.BeginInvoke(() => _dragging = false);
    }

    protected override bool IsPinned(Hit app) => _pins.Exists(p => StartPins.Same(p, app));

    protected override void TogglePin(Hit app)
    {
        StartPins.Toggle(_pins, app);
        SavePins();
        DrawPins();
    }
}
