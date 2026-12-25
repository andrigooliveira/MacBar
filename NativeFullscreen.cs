namespace MacBar;

public static partial class Native
{
    /// <summary>Ha um jogo, video ou apresentacao ocupando o monitor principal inteiro?</summary>
    public static bool FullscreenOnPrimary()
    {
        const int fresh = 200; // a dock e a barra perguntam a mesma coisa varias vezes por segundo
        var now = Environment.TickCount64;
        if (now - _fullscreenAt < fresh) return _fullscreen;
        _fullscreen = FindFullscreen();
        _fullscreenAt = now;
        return _fullscreen;
    }

    static bool _fullscreen;
    static long _fullscreenAt;

    static bool FindFullscreen() => FullscreenOn(PrimaryMonitor().Bounds);

    public static bool FullscreenOn(RECT m)
    {
        var fg = GetForegroundWindow();
        if (fg != IntPtr.Zero && !IsOwn(fg) && !IsShellSurface(fg) && Fills(fg, m)) return true;
        // O foco pode estar no outro monitor enquanto o video continua no principal.
        var top = TopOn(m);
        return top != IntPtr.Zero && Fills(top, m);
    }

    /// <summary>A janela de app mais a frente no centro do monitor principal, ou a tantos pixels do topo dele.</summary>
    public static IntPtr TopOnPrimary(int? fromTop = null) => TopOn(PrimaryMonitor().Bounds, fromTop);

    static IntPtr TopOn(RECT m, int? fromTop = null)
    {
        int cx = (m.Left + m.Right) / 2, cy = fromTop is { } y ? m.Top + y : (m.Top + m.Bottom) / 2;
        var top = IntPtr.Zero;
        EnumWindows((h, _) =>
        {
            if (!IsAppWindow(h) || IsIconic(h)) return true;
            var r = FrameOf(h);
            if (cx < r.Left || cx >= r.Right || cy < r.Top || cy >= r.Bottom) return true;
            top = h;
            return false;
        }, IntPtr.Zero);
        return top;
    }

    /// <summary>Area de trabalho, busca e Alt+Tab tambem cobrem a tela, mas nao sao tela cheia.</summary>
    static bool IsShellSurface(IntPtr h) =>
        ClassOf(h) is "Progman" or "WorkerW" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame";

    /// <summary>
    /// Medida exata: a ferramenta de captura cobre os dois monitores e nao deve contar.
    /// Um app com a faixa de menus junta a barra tambem preenche a tela, mas esta so maximizado.
    /// </summary>
    static bool Fills(IntPtr h, RECT m)
    {
        const int slack = 2;
        var r = FrameOf(h);
        return Math.Abs(r.Left - m.Left) <= slack && Math.Abs(r.Top - m.Top) <= slack
            && Math.Abs(r.Right - m.Right) <= slack && Math.Abs(r.Bottom - m.Bottom) <= slack
            && !IsJustMaximized(h) && MenuStrip.Of(h) == IntPtr.Zero;
    }

    /// <summary>
    /// Maximizado, com a moldura de janela comum: por um tempo pode cobrir a tela toda, se a area util mudou, mas nao e tela cheia.
    /// Em tela cheia de verdade os apps tiram a moldura. Os da Store nao tiram, entao nao entram nesta regra.
    /// </summary>
    static bool IsJustMaximized(IntPtr h)
    {
        const long caption = 0xC00000, thickFrame = 0x40000;
        var style = GetWindowLongPtrW(h, -16).ToInt64();
        return IsZoomed(h) && (style & caption) == caption && (style & thickFrame) != 0 && ClassOf(h) != "ApplicationFrameWindow";
    }
}
