using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Um icone que um app pos na bandeja.</summary>
public sealed class TrayIcon(IntPtr window, uint id, Guid guid) : INotifyPropertyChanged
{
    public IntPtr Window { get; set; } = window;
    public uint Id { get; set; } = id;
    public Guid Guid { get; } = guid;
    /// <summary>Reconhece o icone depois de o app ou o Windows reiniciar.</summary>
    public required string Key { get; init; }
    public uint Callback { get; set; }
    public uint Version { get; set; }
    /// <summary>Quantas vezes pedimos a este app que repetisse o anuncio.</summary>
    public int Asked { get; set; }
    public bool Hidden { get; set; }
    public BitmapSource? Image { get; set; }
    public string? Tip { get; set; }
    /// <summary>Sendo arrastado: o lugar dele fica vazio.</summary>
    public bool Carried { get; set; }
    public double Opacity => Carried ? 0 : 1;
    public Visibility Visibility => Image is null || Hidden ? Visibility.Collapsed : Visibility.Visible;

    public event PropertyChangedEventHandler? PropertyChanged;
    public void Refresh() => PropertyChanged?.Invoke(this, new(""));
}

/// <summary>
/// Os apps anunciam seus icones a janela "Shell_TrayWnd". Aqui criamos uma, na frente da do Windows, lemos o anuncio e
/// o repassamos: a bandeja original continua completa e volta a trabalhar sozinha assim que esta janela some.
/// Roda em thread propria, para que a barra ocupada nunca segure os outros apps.
/// </summary>
public static class TrayHost
{
    delegate IntPtr WindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASS { public uint Style; public WindowProc Proc; public int ClassExtra, WindowExtra; public IntPtr Instance, Icon, Cursor, Background; public string? Menu; public string Name; }
    [StructLayout(LayoutKind.Sequential)] struct COPYDATA { public IntPtr Kind; public int Size; public IntPtr Data; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WNDCLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateWindowExW(uint ex, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
    [DllImport("user32.dll")] static extern bool SendNotifyMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint action, IntPtr info);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool Post(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);

    const string ClassName = "Shell_TrayWnd";
    const uint WM_COPYDATA = 0x4A, WM_COMMAND = 0x111, WM_USER = 0x400;
    const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_STATE = 8, NIF_GUID = 0x20;
    const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETFOCUS = 3, NIM_SETVERSION = 4;

    /// <summary>wParam do aviso "TaskbarCreated" que nos mesmos enviamos: as nossas janelas o ignoram.</summary>
    public static readonly IntPtr OwnAnnouncement = 0x4D42;

    // Volume, rede e bateria ja tem lugar na barra.
    static readonly Guid[] BuiltIn =
    [
        new("7820ae73-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae74-23e3-4229-82c1-e41cb67d5b9c"), new("7820ae75-23e3-4229-82c1-e41cb67d5b9c")
    ];

    static readonly WindowProc Proc = OnMessage; // referencia viva: o Windows chama este delegate
    static Dispatcher? _ui, _thread;
    static IntPtr _window, _real;
    static volatile Clicked? _clicked;
    static readonly uint Announce = (uint)Native.RegisterWindowMessageW("TaskbarCreated");
    static long _started, _askedAt;
    static bool _lost;
    static int _broadcasts;

    /// <summary>Lida e alterada so na thread da interface.</summary>
    public static ObservableCollection<TrayIcon> Icons { get; } = [];

    sealed record Clicked(IntPtr Window, uint Id, Guid Guid, RECT Where);
    sealed record Notice(uint Message, uint Flags, IntPtr Window, uint Id, Guid Guid, uint Callback, uint Version, bool Hidden, BitmapSource? Image, string Tip);

    public static void Start()
    {
        if (_thread is not null) return;
        _ui = Dispatcher.CurrentDispatcher;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            _thread = Dispatcher.CurrentDispatcher;
            Create();
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "Bandeja" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
    }

    public static void Stop()
    {
        if (_thread is not { } thread) return;
        thread.Invoke(() => { DestroyWindow(_window); _window = IntPtr.Zero; });
        thread.BeginInvokeShutdown(DispatcherPriority.Send);
        _thread = null;
        Icons.Clear();
    }

    static void Create()
    {
        _real = FindReal();
        var c = new WNDCLASS { Proc = Proc, Name = ClassName };
        RegisterClassW(ref c); // na segunda vez a classe ja existe, com o mesmo Proc
        const uint topmost = 0x8, toolWindow = 0x80, noActivate = 0x08000000, popup = 0x80000000;
        _window = CreateWindowExW(topmost | toolWindow | noActivate, ClassName, "", popup, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (_window == IntPtr.Zero) return;
        ChangeWindowMessageFilterEx(_window, WM_COPYDATA, 1, IntPtr.Zero); // aceita avisos de apps com menos privilegio
        KeepFirst();
        _started = Environment.TickCount64;
        _lost = false;
        _broadcasts = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(StartInterval) };
        timer.Tick += (_, _) => Watch(timer);
        timer.Start();
        AskAll();
    }

    const int StartInterval = 25, Interval = 250, StartTime = 6000, Settle = 1500, MaxBroadcasts = 3, MaxAsks = 3;

    /// <summary>Pede que os apps abertos anunciem os icones de novo, como quando o Explorer reinicia.</summary>
    static void AskAll()
    {
        _broadcasts++;
        _askedAt = Environment.TickCount64;
        SendNotifyMessageW(0xFFFF, Announce, OwnAnnouncement, IntPtr.Zero);
    }

    /// <summary>
    /// Segura o primeiro lugar. Enquanto ele esteve perdido, um anuncio pode ter ido so para a outra bandeja: faltaria o
    /// icone, ou o formato de clique que o app espera, e o menu dele nao abriria. Por isso, pouco depois, pergunta de novo.
    /// </summary>
    static void Watch(DispatcherTimer timer)
    {
        var now = Environment.TickCount64;
        if (Monitor.TryEnter(Turn)) // ocupado: a janela saiu da frente de proposito
        {
            _lost |= KeepFirst();
            Monitor.Exit(Turn);
        }
        var starting = now - _started < StartTime;
        if (!starting && timer.Interval.TotalMilliseconds < Interval) timer.Interval = TimeSpan.FromMilliseconds(Interval);
        if (!_lost || now - _askedAt < Settle) return;
        _lost = false;
        _askedAt = now;
        if (starting && _broadcasts < MaxBroadcasts) AskAll();
        else _ui!.BeginInvoke(AskUnsure);
    }

    /// <summary>Repete a pergunta so a quem nao disse o formato de clique; muitos apps nunca dizem, dai o limite.</summary>
    static void AskUnsure()
    {
        foreach (var icon in Icons.Where(i => i.Version == 0 && i.Asked < MaxAsks))
        {
            icon.Asked++;
            Post(icon.Window, Announce, OwnAnnouncement, IntPtr.Zero);
        }
    }

    /// <summary>Os apps falam com a primeira janela da classe, entao ela precisa ser a nossa. Diz se tinha perdido o lugar.</summary>
    static bool KeepFirst()
    {
        const uint noSize = 1, noMove = 2;
        if (_window == IntPtr.Zero || Native.FindWindowW(ClassName, null) == _window) return false;
        Native.SetWindowPos(_window, Native.HWND_TOPMOST, 0, 0, 0, 0, noSize | noMove | Native.SWP_NOACTIVATE);
        return true;
    }

    static readonly object Turn = new();
    sealed class Aside : IDisposable
    {
        public void Dispose()
        {
            _lost |= KeepFirst(); // algum app pode ter falado so com a outra bandeja
            Monitor.Exit(Turn);
        }
    }

    /// <summary>Deixa a bandeja do Windows na frente ate o Dispose.</summary>
    public static IDisposable? StepAside()
    {
        const uint noSize = 1, noMove = 2;
        if (_window == IntPtr.Zero || !IsWindow(_real)) return null;
        Monitor.Enter(Turn);
        Native.SetWindowPos(_window, _real, 0, 0, 0, 0, noSize | noMove | Native.SWP_NOACTIVATE);
        return new Aside();
    }

    static IntPtr FindReal()
    {
        for (var h = IntPtr.Zero; (h = Native.FindWindowExW(IntPtr.Zero, h, ClassName, null)) != IntPtr.Zero;)
            if (!Native.IsOwn(h)) return h;
        return IntPtr.Zero;
    }

    static IntPtr Forward(uint msg, IntPtr w, IntPtr l)
    {
        if (!IsWindow(_real)) _real = FindReal(); // o Explorer reiniciou
        const uint abortIfHung = 2;
        return _real != IntPtr.Zero && SendMessageTimeoutW(_real, msg, w, l, abortIfHung, 3000, out var result) != IntPtr.Zero ? result : IntPtr.Zero;
    }

    static IntPtr OnMessage(IntPtr h, uint msg, IntPtr w, IntPtr l)
    {
        if (msg == WM_COPYDATA)
        {
            var data = Marshal.PtrToStructure<COPYDATA>(l);
            if (data.Kind == 3 && data.Size >= 40 && Where(data.Data) is { } where) return where;
            var result = Forward(msg, w, l);
            if (data.Kind == 1 && data.Size >= 8 + 952 && Read(data.Data, result != IntPtr.Zero) is { } notice)
            {
                _ui!.BeginInvoke(() => Apply(notice));
                // O Windows recusa o anuncio repetido de um icone que ja tem, e o app desistiria no meio do caminho.
                if (notice.Message == NIM_ADD) return 1;
            }
            return result;
        }
        if (msg is WM_COMMAND or >= WM_USER and < 0xC000) return Forward(msg, w, l);
        return DefWindowProcW(h, msg, w, l);
    }

    /// <summary>NOTIFYICONDATA no formato de 32 bits que o shell32 envia, depois de 8 bytes de cabecalho.</summary>
    static Notice? Read(IntPtr data, bool accepted)
    {
        uint U(int offset) => (uint)Marshal.ReadInt32(data, offset);
        uint message = U(4), flags = U(8 + 12);
        if (message is NIM_SETFOCUS or > NIM_SETVERSION || message == NIM_MODIFY && !accepted) return null;
        var guid = (flags & NIF_GUID) != 0 ? Marshal.PtrToStructure<Guid>(data + 8 + 936) : Guid.Empty;
        if (BuiltIn.Contains(guid)) return null;
        BitmapSource? image = null;
        var icon = (IntPtr)(int)U(8 + 20);
        if (message != NIM_DELETE && (flags & NIF_ICON) != 0 && icon != IntPtr.Zero)
        {
            try
            {
                image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
            }
            catch (Exception e) when (e is COMException or ArgumentException or Win32Exception) { } // o app ja destruiu o icone
        }
        var tip = (flags & NIF_TIP) != 0 ? Marshal.PtrToStringUni(data + 8 + 24, 128) : "";
        var end = tip.IndexOf('\0');
        var hidden = (U(8 + 280) & U(8 + 284) & 1) != 0;
        return new(message, flags, (IntPtr)(int)U(8 + 4), U(8 + 8), guid, U(8 + 16), U(8 + 800), hidden, image, end < 0 ? tip : tip[..end]);
    }

    static void Apply(Notice n)
    {
        if (_thread is null) return;
        var icon = Icons.FirstOrDefault(i => n.Guid != Guid.Empty ? i.Guid == n.Guid : i.Guid == Guid.Empty && i.Window == n.Window && i.Id == n.Id);
        if (n.Message == NIM_DELETE) { if (icon is not null) Icons.Remove(icon); return; }
        if (icon is null)
        {
            if (n.Message == NIM_SETVERSION) return;
            Icons.Add(icon = new TrayIcon(n.Window, n.Id, n.Guid) { Key = KeyFor(n) });
        }
        if (n.Message == NIM_SETVERSION) { icon.Version = n.Version; return; }
        icon.Window = n.Window;
        icon.Id = n.Id;
        if ((n.Flags & NIF_MESSAGE) != 0) icon.Callback = n.Callback;
        if ((n.Flags & NIF_ICON) != 0) icon.Image = n.Image ?? icon.Image;
        if ((n.Flags & NIF_TIP) != 0) icon.Tip = n.Tip == "" ? null : n.Tip;
        if ((n.Flags & NIF_STATE) != 0) icon.Hidden = n.Hidden;
        icon.Refresh();
    }

    /// <summary>
    /// O nome do executavel, sem a pasta, que em muitos apps muda a cada versao. O numero do icone tambem muda em alguns,
    /// entao o segundo do mesmo app se distingue pela vez em que chegou.
    /// </summary>
    static string KeyFor(Notice n)
    {
        if (n.Guid != Guid.Empty) return n.Guid.ToString();
        GetWindowThreadProcessId(n.Window, out var pid);
        var name = System.IO.Path.GetFileName(Native.ExeOf(pid)).ToLowerInvariant();
        var key = name;
        for (var turn = 2; Icons.Any(i => i.Key == key); turn++) key = $"{name}|{turn}";
        return key;
    }

    /// <summary>Tira os icones de apps que fecharam sem avisar.</summary>
    public static void Prune()
    {
        for (var i = Icons.Count - 1; i >= 0; i--)
            if (!IsWindow(Icons[i].Window)) Icons.RemoveAt(i);
    }

    /// <summary>O app pergunta onde esta o icone, para abrir o painel dele ali: responde com o ultimo clicado.</summary>
    static IntPtr? Where(IntPtr data)
    {
        if (_clicked is not { } c) return null;
        var guid = Marshal.PtrToStructure<Guid>(data + 24);
        if (guid != Guid.Empty ? guid != c.Guid : (IntPtr)Marshal.ReadInt32(data, 16) != c.Window || (uint)Marshal.ReadInt32(data, 20) != c.Id) return null;
        return Marshal.ReadInt32(data, 4) switch
        {
            1 => Pack(c.Where.Left, c.Where.Top),
            2 => Pack(c.Where.Right, c.Where.Bottom),
            _ => null
        };
    }

    static IntPtr Pack(int low, int high) => (low & 0xFFFF) | (high << 16);

    /// <summary>Entrega o clique ao app, como a bandeja do Windows faria.</summary>
    public static void Click(TrayIcon icon, RECT where, params uint[] messages)
    {
        _clicked = new(icon.Window, icon.Id, icon.Guid, where);
        GetWindowThreadProcessId(icon.Window, out var pid);
        AllowSetForegroundWindow(pid); // sem isso o menu do app nao fecha ao clicar fora
        Native.GetCursorPos(out var c);
        foreach (var msg in messages)
            if (icon.Version >= 4) Post(icon.Window, icon.Callback, Pack(c.X, c.Y), Pack((int)msg, (int)icon.Id));
            else Post(icon.Window, icon.Callback, (IntPtr)icon.Id, (IntPtr)msg);
    }
}
