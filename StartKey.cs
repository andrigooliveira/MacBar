using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>
/// Assume a tecla Windows sozinha e o Ctrl+Esc, para abrirem o iniciar do MacBar. Os atalhos (Win+E, Win+D...) seguem normais.
/// So olha se outra tecla veio junto: nada do que se digita e guardado.
/// </summary>
public static class StartKey
{
    const int LWin = 0x5B, RWin = 0x5C, Esc = 0x1B, Shift = 0x10, Ctrl = 0x11, Alt = 0x12;
    const int Unused = 0xE8; // codigo que nenhuma tecla usa
    const uint KeyUp = 2, WmHotkey = 0x312, WmQuit = 0x12;
    /// <summary>Marca as teclas que o proprio MacBar simula e que devem chegar ao Windows.</summary>
    public static readonly IntPtr Own = 0x4D424152;

    [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public int Key, Scan, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; long _union; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public int Type; public KEYBDINPUT Keyboard; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr Window; public uint Message; public IntPtr W, L; public uint Time; public int X, Y; }
    delegate IntPtr HookProc(int code, IntPtr message, ref KBDLLHOOKSTRUCT key);

    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookExW(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, ref KBDLLHOOKSTRUCT key);
    [DllImport("user32.dll")] static extern int GetMessageW(out MSG message, IntPtr window, uint first, uint last);
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint thread, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(int count, INPUT[] inputs, int size);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string? name);

    static readonly HookProc Proc = OnKey; // guardado, senao a memoria dele e recolhida
    static Thread? _listener;
    static uint _thread;
    static bool _alone, _swallowEsc;

    /// <summary>pressed roda em outra thread.</summary>
    public static void Start(Action pressed)
    {
        if (_listener is not null) return;
        using var ready = new ManualResetEventSlim();
        _listener = new(() => Listen(pressed, ready)) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Tecla Windows" };
        _listener.Start();
        ready.Wait();
    }

    public static void Stop()
    {
        if (_listener is null) return;
        PostThreadMessageW(_thread, WmQuit, 0, 0);
        _listener.Join(1000); // so depois dela os atalhos ficam livres para uma nova
        _listener = null;
    }

    /// <summary>
    /// Thread so para isto: o Windows espera por ela a cada tecla, entao nao pode dividir o tempo com a tela. O aviso volta como
    /// um atalho registrado porque so assim o Windows deixa a janela que se abre receber o foco.
    /// </summary>
    static void Listen(Action pressed, ManualResetEventSlim ready)
    {
        const uint ctrl = 2, win = 8, noRepeat = 0x4000;
        var hook = IntPtr.Zero;
        if (Native.RegisterHotKey(0, 1, win | noRepeat, Unused) && Native.RegisterHotKey(0, 2, ctrl | noRepeat, Unused))
            hook = SetWindowsHookExW(13, Proc, GetModuleHandleW(null), 0);
        _thread = GetCurrentThreadId();
        ready.Set();
        while (hook != 0 && GetMessageW(out var m, 0, 0, 0) > 0)
            if (m.Message == WmHotkey) pressed();
        if (hook != 0) UnhookWindowsHookEx(hook);
        Native.UnregisterHotKey(0, 1);
        Native.UnregisterHotKey(0, 2);
    }

    static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
    /// <summary>Apertado agora ou desde a ultima pergunta.</summary>
    static bool Clicked() => GetAsyncKeyState(1) != 0 | GetAsyncKeyState(2) != 0 | GetAsyncKeyState(4) != 0;

    static IntPtr OnKey(int code, IntPtr message, ref KBDLLHOOKSTRUCT key)
    {
        if (code >= 0 && key.Extra != Own && Handle(key.Key, up: message == 0x101 || message == 0x105)) return 1;
        return CallNextHookEx(0, code, message, ref key);
    }

    /// <summary>true some com a tecla.</summary>
    static bool Handle(int key, bool up)
    {
        if (key is LWin or RWin)
        {
            if (!up)
            {
                if (Down(key)) return false; // repeticao de quem segura a tecla
                Clicked();
                _alone = !Down(Shift) && !Down(Ctrl) && !Down(Alt) && !Down(key == LWin ? RWin : LWin);
                return false;
            }
            var alone = _alone && !Clicked();
            _alone = false;
            // A tecla que ninguem usa entra antes de a Windows ser solta: o menu original entende como um atalho e nao abre.
            return alone && Send((Unused, false), (Unused, true), (key, true));
        }
        if (!up) _alone = false;
        if (key != Esc) return false;
        if (up)
        {
            var swallow = _swallowEsc;
            _swallowEsc = false;
            return swallow;
        }
        if (_swallowEsc) return true;
        if (!Down(Ctrl) || Down(Shift) || Down(Alt) || Down(LWin) || Down(RWin)) return false;
        return _swallowEsc = Send((Unused, false), (Unused, true));
    }

    static bool Send(params (int Key, bool Up)[] keys)
    {
        const uint extended = 1;
        var inputs = keys.Select(k => new INPUT
        {
            Type = 1,
            Keyboard = new() { Key = (ushort)k.Key, Flags = (k.Up ? KeyUp : 0) | (k.Key is LWin or RWin ? extended : 0), Extra = Own }
        }).ToArray();
        return SendInput(inputs.Length, inputs, Marshal.SizeOf<INPUT>()) == inputs.Length;
    }
}
