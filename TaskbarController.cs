using System.IO;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Esconde as barras do Windows (todos os monitores) e devolve o estado original.</summary>
public sealed class TaskbarController : IDisposable
{
    // Existe apenas enquanto a barra esta escondida; guarda o estado original.
    static readonly string StateFile = Path.Combine(PinStore.Folder, "taskbar.state");

    readonly Native.WinEventProc _onShow; // referencia viva: o Windows chama este delegate
    readonly DispatcherTimer _timer;
    IntPtr _hook;

    public bool Hidden { get; private set; }

    public TaskbarController()
    {
        _onShow = (_, _, hwnd, obj, _, _, _) =>
        {
            if (Hidden && obj == 0 && IsTaskbar(hwnd)) Native.ShowWindow(hwnd, Native.SW_HIDE);
        };
        _hook = Native.SetWinEventHook(Native.EVENT_OBJECT_SHOW, Native.EVENT_OBJECT_SHOW, IntPtr.Zero, _onShow, 0, 0, 0);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => { if (Hidden) HideWindows(); };
    }

    public void Hide()
    {
        // Um arquivo que sobrou de um travamento tem o estado original verdadeiro.
        Directory.CreateDirectory(PinStore.Folder);
        if (!File.Exists(StateFile)) File.WriteAllText(StateFile, GetState().ToString());
        Hidden = true;
        SetState(Native.ABS_AUTOHIDE); // libera o espaco reservado
        HideWindows();
        _timer.Start();
    }

    public void Restore()
    {
        Hidden = false;
        _timer.Stop();
        RestoreFromFile();
    }

    public static void RestoreFromFile()
    {
        if (!File.Exists(StateFile)) return;
        SetState(int.TryParse(File.ReadAllText(StateFile), out var s) ? s : 0);
        // So apaga o estado depois de ver a barra na tela; senao a proxima abertura ou o vigia tentam de novo.
        for (var i = 0; i < 20; i++)
        {
            var hidden = Taskbars().Where(h => !Native.IsWindowVisible(h)).ToList();
            if (hidden.Count == 0) break;
            hidden.ForEach(h => Native.ShowWindow(h, Native.SW_SHOWNA));
            if (i > 0) Thread.Sleep(25);
        }
        if (Taskbars().Any(h => !Native.IsWindowVisible(h))) return;
        File.Delete(StateFile);
    }

    static void HideWindows()
    {
        foreach (var h in Taskbars())
            if (Native.IsWindowVisible(h)) Native.ShowWindow(h, Native.SW_HIDE);
    }

    // A janela do TrayHost tem a mesma classe, mas e nossa.
    static bool IsTaskbar(IntPtr h) => Native.ClassOf(h) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" && !Native.IsOwn(h);

    /// <summary>
    /// Busca pela classe, e nao com EnumWindows: com a busca ou o Iniciar abertos o Windows poe a barra em uma
    /// camada que o EnumWindows nao lista, e ela ficaria escondida para sempre.
    /// </summary>
    static List<IntPtr> Taskbars()
    {
        var list = new List<IntPtr>();
        foreach (var cls in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            for (var h = IntPtr.Zero; (h = Native.FindWindowExW(IntPtr.Zero, h, cls, null)) != IntPtr.Zero;)
                if (!Native.IsOwn(h)) list.Add(h);
        return list;
    }

    static int GetState()
    {
        var d = APPBARDATA.For(IntPtr.Zero);
        return (int)Native.SHAppBarMessage(Native.ABM_GETSTATE, ref d);
    }

    static void SetState(int state)
    {
        var d = APPBARDATA.For(Taskbars().FirstOrDefault());
        d.lParam = state;
        Native.SHAppBarMessage(Native.ABM_SETSTATE, ref d);
    }

    public void Dispose()
    {
        Restore();
        if (_hook != IntPtr.Zero) Native.UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
    }
}
