using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>
/// Apps da Adobe desenham a propria faixa de menus no topo da janela. Com um deles em uso, a barra solta o espaco
/// reservado; maximizado, ele encosta na borda da tela e a faixa vira o lado esquerdo da barra.
/// O app organiza o conteudo pela area util e se perde se ela mudar enquanto maximiza: por isso o espaco
/// continua solto mesmo com a janela restaurada.
/// </summary>
public static class MenuStrip
{
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Native.EnumWindowsProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);

    static readonly Dictionary<IntPtr, (IntPtr Menu, IntPtr Options, long At)> Cache = [];

    /// <summary>A faixa de menus visivel de uma janela maximizada, ou zero.</summary>
    public static IntPtr Of(IntPtr window) => Native.IsZoomed(window) ? Find(window).Menu : IntPtr.Zero;

    /// <summary>A faixa de menus e a de opcoes, que fica logo abaixo.</summary>
    static (IntPtr Menu, IntPtr Options) Find(IntPtr window)
    {
        var now = Environment.TickCount64;
        // Procurar entre centenas de janelas filhas e caro: guarda o resultado, e "nao tem" vale por 3 s.
        if (!Cache.TryGetValue(window, out var c) || (!Native.IsWindowVisible(c.Menu) && now - c.At > 3000))
        {
            IntPtr menu = IntPtr.Zero, options = IntPtr.Zero;
            EnumChildWindows(window, (h, _) =>
            {
                if (!Native.IsWindowVisible(h)) return true;
                var name = Native.ClassOf(h);
                if (name == "OWL.MenuBar") menu = h;
                else if (name == "OWL.ControlBarContainer") options = h;
                return menu == IntPtr.Zero || options == IntPtr.Zero;
            }, IntPtr.Zero);
            Cache[window] = c = (menu, options, now);
        }
        return Native.IsWindowVisible(c.Menu) ? (c.Menu, c.Options) : default;
    }

    /// <summary>O app com faixa de menus em uso no monitor principal, maximizado ou nao, ou zero.</summary>
    public static IntPtr Front()
    {
        var active = Active();
        if (active != IntPtr.Zero && !Native.IsIconic(active) && Find(active).Menu != IntPtr.Zero && OnPrimary(active)) return active;
        // O foco pode estar no outro monitor ou numa janela flutuante sobre o app: vale o que esta logo abaixo da barra.
        var window = Native.TopOnPrimary(fromTop: 60);
        return window != IntPtr.Zero && Of(window) != IntPtr.Zero ? window : IntPtr.Zero;
    }

    /// <summary>A janela em foco; para uma caixa de dialogo, a janela principal do app.</summary>
    static IntPtr Active()
    {
        const uint rootOwner = 3;
        var h = Native.GetForegroundWindow();
        return h == IntPtr.Zero ? h : GetAncestor(h, rootOwner);
    }

    static bool OnPrimary(IntPtr window)
    {
        var m = Native.PrimaryMonitor().Bounds;
        var r = Native.FrameOf(window);
        int x = (r.Left + r.Right) / 2, y = (r.Top + r.Bottom) / 2;
        return x >= m.Left && x < m.Right && y >= m.Top && y < m.Bottom;
    }

    /// <summary>A faixa, se ja encostou no topo da tela.</summary>
    public static RECT? AtTop(IntPtr window)
    {
        var top = Native.PrimaryMonitor().Bounds.Top;
        return GetWindowRect(Of(window), out var r) && r.Top < top + 8 && r.Bottom > top + 12 ? r : null;
    }

    /// <summary>O app se perdeu e pos a faixa de opcoes por cima da de menus?</summary>
    public static bool Covered(IntPtr window)
    {
        var (menu, options) = Find(window);
        return Native.IsWindowVisible(options) && GetWindowRect(menu, out var m) && GetWindowRect(options, out var o)
            && o.Top < m.Bottom - 6 && o.Bottom > m.Top + 6;
    }

    /// <summary>Restaura e maximiza, para o app refazer o layout com a area util ja correta.</summary>
    public static bool Relayout(IntPtr window)
    {
        if (Active() != window || IsHungAppWindow(window)) return false; // maximizar tiraria o foco de outro app
        const int restore = 9, maximize = 3;
        ShowWindowAsync(window, restore);
        ShowWindowAsync(window, maximize);
        return true;
    }
}
