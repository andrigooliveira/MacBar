using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MacBar;

/// <summary>
/// As janelas saem do icone da dock ao abrir e escorrem de volta para ele ao minimizar e fechar.
/// Enquanto a imagem voa, a janela de verdade fica invisivel, o que tambem encobre a animacao do Windows.
/// Roda em thread propria, para a dock ocupada nao engasgar o movimento.
/// </summary>
public static class WindowGenie
{
    /// <summary>Destino na tela, largura do icone em pixels e a janela atras da qual passar.</summary>
    public readonly record struct Target(Native.POINT Point, double Width, IntPtr Behind);

    const uint Foreground = 0x3, MoveEnd = 0xB, MinimizeStart = 0x16, MinimizeEnd = 0x17, Destroy = 0x8001, ShowEvent = 0x8002, HideEvent = 0x8003, Uncloaked = 0x8018;
    const int MaxFlights = 4, MinSize = 120;

    // Janelas invisiveis por nossa conta. Se o app cair no meio, o arquivo diz quais devolver.
    static readonly string StateFile = Path.Combine(PinStore.Folder, "genie.state");
    static readonly ConcurrentDictionary<IntPtr, CancellationTokenSource> Flights = new();
    static readonly ConcurrentDictionary<IntPtr, int> Cloaked = new();

    static readonly Native.WinEventProc OnEvent = Handle; // referencia viva: o Windows chama este delegate
    static readonly Dictionary<IntPtr, RECT> Frames = [];
    static readonly List<GenieCapture> Held = []; // a janela em uso e a anterior, que pode estar fechando
    static readonly HashSet<IntPtr> Stilled = []; // sem as animacoes do Windows, que apareceriam por tras da nossa
    static readonly List<IntPtr> Hooks = [];
    static Dispatcher? _thread;
    static DispatcherTimer? _timer;
    static Func<IntPtr, Target?>? _find;
    static IntPtr _behind; // a dock, na ultima vez que a vimos

    /// <summary>Copia pronta, embaixo da janela em uso, esperando que ela minimize ou feche.</summary>
    sealed record Standin(GenieWindow Window, IntPtr For, RECT Frame, Target Target);
    static Standin? _standin;
    static long _standinAt, _askedUntil;
    static bool _preparing;
    static DispatcherTimer? _cue;
    static readonly Dictionary<IntPtr, GenieImage.Packed> Kept = []; // a imagem de quem minimizou, para voltar na hora
    const int MaxKept = 4;

    static long _restUntil, _switchedAt;
    const int ClosingTime = 1500;

    /// <summary>Sem memoria, a animacao descansa e fica a do Windows.</summary>
    static bool On => Settings.Current.Genie && Environment.TickCount64 >= Volatile.Read(ref _restUntil);

    /// <summary>Invisivel so por causa da animacao: para o resto do app, e uma janela aberta.</summary>
    public static bool Hides(IntPtr h) => Cloaked.ContainsKey(h);

    /// <summary>"find" diz onde fica o icone de uma janela; e chamada fora da thread da interface.</summary>
    public static void Start(Func<IntPtr, Target?> find)
    {
        if (_thread is not null || !GenieCapture.Supported) return;
        _find = find;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            _thread = Dispatcher.CurrentDispatcher;
            // O que escapar por aqui derrubaria o app inteiro por causa de uma animacao.
            _thread.UnhandledException += (_, e) =>
            {
                if (!IsExpected(e.Exception)) return;
                e.Handled = true;
                Recover(e.Exception);
                foreach (var h in Cloaked.Keys.Where(h => !Flights.ContainsKey(h)).ToList()) Reveal(h);
            };
            Begin();
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "Genie" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
    }

    public static void Stop()
    {
        if (_thread is not { } thread) return;
        _thread = null;
        thread.BeginInvoke(DispatcherPriority.Send, End);
        thread.BeginInvokeShutdown(DispatcherPriority.Send);
        thread.Thread.Join(1500);
    }

    static void Begin()
    {
        const uint skipOwn = 2;
        foreach (var (min, max) in new[] { (Foreground, Foreground), (MoveEnd, MoveEnd), (MinimizeStart, MinimizeEnd), (Destroy, HideEvent), (Uncloaked, Uncloaked) })
            Hooks.Add(Native.SetWinEventHook(min, max, IntPtr.Zero, OnEvent, 0, 0, skipOwn));
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        _timer.Tick += (_, _) => Observe();
        _timer.Start();
        _cue = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) };
        _cue.Tick += (_, _) => Watch();
        _cue.Start();
        Observe();
    }

    static void End()
    {
        foreach (var h in Hooks) Native.UnhookWinEvent(h);
        Hooks.Clear();
        _timer?.Stop();
        _cue?.Stop();
        DropStandin();
        Kept.Clear();
        foreach (var h in Cloaked.Keys) Reveal(h);
        ReleaseStilled();
        foreach (var c in Held) c.Dispose();
        Held.Clear();
        Frames.Clear();
        GenieCapture.Reset();
    }

    /// <summary>Devolve janelas que ficaram invisiveis em uma queda do app.</summary>
    public static void RestoreFromFile()
    {
        try
        {
            if (!File.Exists(StateFile)) return;
            foreach (var line in File.ReadAllLines(StateFile))
                if (long.TryParse(line, out var h) && Native.Exists((IntPtr)h)) Native.Cloak((IntPtr)h, false);
            File.Delete(StateFile);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void SaveState()
    {
        try
        {
            lock (Cloaked)
                if (Cloaked.IsEmpty) File.Delete(StateFile);
                else File.WriteAllLines(StateFile, Cloaked.Keys.Select(h => h.ToString()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static bool Conceal(IntPtr h)
    {
        if (Cloaked.ContainsKey(h)) return true;
        Cloaked[h] = 0;
        SaveState(); // antes, para nenhuma queda deixar a janela perdida
        if (Native.Cloak(h, true)) return true;
        Cloaked.TryRemove(h, out _);
        SaveState();
        return false;
    }

    /// <summary>Ao registrar uma janela nova, o Windows desfaz o que acabamos de esconder.</summary>
    static void ConcealAgain(IntPtr h)
    {
        const int limit = 3; // se ele insiste, e ele quem manda
        if (!Cloaked.TryGetValue(h, out var times) || times >= limit) return;
        Cloaked[h] = times + 1;
        Native.Cloak(h, true);
    }

    static void Reveal(IntPtr h)
    {
        // Sai da lista antes: o aviso desta mesma troca chega no meio da chamada e a esconderia de novo.
        if (!Cloaked.TryRemove(h, out _)) return;
        if (Native.Exists(h) && !Native.Cloak(h, false)) Native.Cloak(h, false); // o Explorer pode ter acabado de voltar
        SaveState();
    }

    // ---- Acompanhar as janelas ----

    static bool Fits(RECT r) => r.Width >= MinSize && r.Height >= MinSize;

    /// <summary>Anota onde as janelas estao e guarda a imagem da que esta em uso: depois de fechada, nao ha mais de onde tirar.</summary>
    static void Observe()
    {
        var on = On;
        if (!on) ReleaseStilled();
        var open = new HashSet<IntPtr>();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsAppWindow(h)) return true;
            open.Add(h);
            if (on && !Native.IsIconic(h) && !Flights.ContainsKey(h)) Still(h);
            if (!Native.IsIconic(h) && !Flights.ContainsKey(h)) Frames[h] = Native.FrameOf(h);
            return true;
        }, IntPtr.Zero);
        foreach (var gone in Frames.Keys.Where(h => !open.Contains(h) && !Native.Exists(h)).ToList()) Frames.Remove(gone);

        Stilled.RemoveWhere(h => !Native.Exists(h));
        foreach (var gone in Kept.Keys.Where(h => !Native.Exists(h)).ToList()) Kept.Remove(gone);

        var front = Native.GetForegroundWindow();
        var hold = open.Contains(front) && !Native.IsIconic(front) && Native.HasFrame(front) && on;
        // Tela cheia: nada nosso pode custar quadros a um jogo.
        if (!on || hold && Native.FillsMonitor(front)) { DropHeld(0); return; }
        if (hold && !Flights.ContainsKey(front)) Try(() => Hold(front));
        if (Held.Count > 1 && Environment.TickCount64 - _switchedAt > ClosingTime) DropHeld(1); // a anterior nao fechou
    }

    static void Still(IntPtr h)
    {
        if (Native.HasFrame(h) && Stilled.Add(h)) Native.SkipTransitions(h);
    }

    /// <summary>Minimizada, a janela volta a ter a animacao do Windows: se outro app a chamar, ela surge aos poucos e da tempo de esconde-la.</summary>
    static void Unstill(IntPtr h)
    {
        if (Stilled.Remove(h)) Native.SkipTransitions(h, false);
    }

    static void ReleaseStilled()
    {
        foreach (var h in Stilled) Native.SkipTransitions(h, false);
        Stilled.Clear();
    }

    static void Hold(IntPtr h)
    {
        if (Held.FirstOrDefault(c => c.Window == h) is { } known)
        {
            known.Refresh();
            Held.Remove(known);
            Held.Insert(0, known);
            return;
        }
        Held.Insert(0, new GenieCapture(h));
        _switchedAt = Environment.TickCount64;
        DropHeld(2);
    }

    static void DropHeld(int keep)
    {
        while (Held.Count > keep)
        {
            Held[^1].Dispose();
            Held.RemoveAt(Held.Count - 1);
        }
    }

    static void Handle(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
    {
        if (obj != 0 || child != 0 || h == IntPtr.Zero || !On) return;
        switch (ev)
        {
            case Foreground: _thread?.BeginInvoke(DispatcherPriority.Background, Observe); break;
            case MoveEnd: if (Frames.ContainsKey(h)) Frames[h] = Native.FrameOf(h); break;
            case MinimizeStart: Run(h, Minimize); break;
            case MinimizeEnd: Run(h, Restore); break;
            // Uma janela que so voltou de escondida tambem conta como aberta.
            case ShowEvent: if (!Frames.ContainsKey(h) && !Flights.ContainsKey(h) && Native.IsAppWindow(h) && Native.HasFrame(h)) Run(h, Open); break;
            case Uncloaked: ConcealAgain(h); break;
            case Destroy or HideEvent: if (Frames.Remove(h, out var frame)) Run(h, (w, c) => Close(w, frame, c)); break;
        }
    }

    // ---- Os quatro movimentos ----

    static async void Run(IntPtr h, Func<IntPtr, CancellationToken, Task> flight)
    {
        if (Flights.TryRemove(h, out var before)) before.Cancel();
        if (Flights.Count >= MaxFlights) { Reveal(h); return; }
        using var cancel = new CancellationTokenSource();
        Flights[h] = cancel;
        try { await flight(h, cancel.Token); }
        catch (Exception e) when (IsExpected(e)) { Recover(e); }
        finally
        {
            // Se outro movimento da mesma janela comecou, quem a devolve e ele.
            if (Flights.TryRemove(new(h, cancel))) Reveal(h);
        }
    }

    static void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (IsExpected(e)) { Recover(e); }
    }

    /// <summary>Comeca do zero. Se faltou memoria, solta tudo e espera antes de tentar de novo.</summary>
    static void Recover(Exception e)
    {
        const int rest = 30_000;
        if (e is OperationCanceledException) return;
        if (e is OutOfMemoryException)
        {
            Volatile.Write(ref _restUntil, Environment.TickCount64 + rest);
            DropStandin();
            Kept.Clear();
        }
        DropHeld(0);
        GenieCapture.Reset();
    }

    // Falhas da placa de video, falta de memoria ou de uma janela que sumiu no caminho: o movimento so nao acontece.
    static bool IsExpected(Exception e) => e is ExternalException or OutOfMemoryException or IOException or ArgumentException or InvalidOperationException or InvalidCastException or UnauthorizedAccessException or OperationCanceledException;

    /// <summary>O icone na dock; em outro monitor, o meio da borda de baixo dele.</summary>
    static Target Destination(IntPtr h, RECT frame)
    {
        var (bounds, _, scale) = Native.MonitorOf(frame);
        var primary = Native.PrimaryMonitor().Bounds;
        if (bounds.Left == primary.Left && bounds.Top == primary.Top && _find?.Invoke(h) is { } target && target.Point.Y > frame.Top)
        {
            _behind = target.Behind;
            return target;
        }
        return new(new Native.POINT { X = (bounds.Left + bounds.Right) / 2, Y = bounds.Bottom }, 60 * scale, IntPtr.Zero);
    }

    static double OpenTime => Settings.Current.GenieOpenTime;
    static double MinimizeTime => Settings.Current.GenieMinimizeTime;
    static double CloseTime => Settings.Current.GenieCloseTime;

    static async Task Minimize(IntPtr h, CancellationToken cancel)
    {
        if (!Frames.TryGetValue(h, out var frame)) frame = Native.RestoredFrameOf(h);
        if (!Fits(frame) || !Native.HasFrame(h)) return;
        if (Take(h) is { } ready)
        {
            using (ready.Window)
            {
                await ready.Window.Pour(false, ready.Target.Behind, MinimizeTime, () => Unstill(h), cancel);
                await Keep(h, ready.Window, cancel);
            }
            return;
        }
        // A imagem parada entra antes de tudo: a janela ja sumiu.
        using var still = new GenieMirror();
        if (!still.Show(h, frame, _behind)) return;
        var target = Destination(h, frame);
        using var capture = new GenieCapture(still.Handle);
        if (!await capture.WaitImage(250) || await capture.Read() is not { } image) return;
        using var pour = new GenieWindow(image, frame, target.Point, target.Width);
        await pour.Pour(false, target.Behind, MinimizeTime, () => { still.Dispose(); Unstill(h); }, cancel);
        await Keep(h, pour, cancel);
    }

    /// <summary>Guarda comprimida a imagem de quem minimizou.</summary>
    static async Task Keep(IntPtr h, GenieWindow done, CancellationToken cancel)
    {
        if (cancel.IsCancellationRequested) return;
        done.Hide();
        var packed = await Task.Run(done.Image.Pack, CancellationToken.None);
        if (cancel.IsCancellationRequested) return; // ja voltou
        Kept.Remove(h);
        if (Kept.Count >= MaxKept) Kept.Remove(Kept.Keys.First());
        Kept[h] = packed;
    }

    static async Task Restore(IntPtr h, CancellationToken cancel)
    {
        Kept.Remove(h, out var kept);
        if (!Native.HasFrame(h) || !Conceal(h)) return;
        var frame = Native.FrameOf(h);
        // Voltou de outro tamanho: a imagem guardada nao serve.
        if (kept is not null && (Math.Abs(kept.Width - frame.Width) > 2 || Math.Abs(kept.Height - frame.Height) > 2)) kept = null;
        var image = kept is null ? null : await Task.Run(kept.Open, CancellationToken.None);
        if (image is null) await Task.Delay(20, cancel); // a janela se redesenha
        await Emerge(h, image, cancel);
    }

    static async Task Open(IntPtr h, CancellationToken cancel)
    {
        if (Native.ClassOf(h) is "MozillaWindowClass") return; // o Firefox abre outra janela se a primeira some
        if (!Fits(Native.FrameOf(h)) || Native.FillsMonitor(h)) return;
        // O Windows leva um instante para conhecer a janela nova; enquanto isso ela ainda esta surgindo aos poucos.
        for (var i = 0; !Conceal(h); i++)
        {
            if (i == 12) return;
            await Task.Delay(1, cancel);
        }
        await Task.Delay(40, cancel); // tempo de a janela desenhar o conteudo e a dock criar o icone
        await Emerge(h, null, cancel);
    }

    static async Task Emerge(IntPtr h, GenieImage? image, CancellationToken cancel)
    {
        using var owned = image; // soltar duas vezes nao faz mal
        var frame = Native.FrameOf(h);
        if (!Fits(frame) || Native.IsIconic(h) || Native.FillsMonitor(h)) return;
        if (image is null)
        {
            using var capture = new GenieCapture(h);
            if (!await capture.WaitImage(250) || (image = await capture.Read()) is null) return;
        }
        var target = Destination(h, frame);
        using var pour = new GenieWindow(image, frame, target.Point, target.Width);
        await pour.Pour(true, target.Behind, OpenTime, () => { }, cancel);
        if (cancel.IsCancellationRequested) return;
        Frames[h] = frame;
        Still(h);
        Reveal(h);
        // A imagem so sai com a de verdade ja embaixo: as vezes o Explorer demora a mostra-la.
        for (var i = 0; i < 20 && Native.IsCloaked(h); i++) await Task.Delay(15, CancellationToken.None);
        await Task.Delay(40, CancellationToken.None);
    }

    static async Task Close(IntPtr h, RECT frame, CancellationToken cancel)
    {
        if (Native.Exists(h) && Native.IsWindowVisible(h)) return;
        var capture = Held.FirstOrDefault(c => c.Window == h);
        if (capture is not null) Held.Remove(capture);
        using (capture)
        {
            if (Take(h) is { } ready)
            {
                using (ready.Window) await ready.Window.Pour(false, ready.Target.Behind, CloseTime, () => { }, cancel);
                return;
            }
            if (capture is null || !Fits(frame)) return;
            var target = Destination(h, frame); // ja: a dock esta para tirar o icone
            if (await capture.Read() is not { } image) return;
            using var pour = new GenieWindow(image, frame, target.Point, target.Width);
            await pour.Pour(false, target.Behind, CloseTime, () => { }, cancel);
        }
    }

    // ---- Preparar antes ----

    /// <summary>Esconde a janela antes de ela voltar, para nao aparecer inteira por um instante. Pode vir de qualquer thread.</summary>
    public static void BeforeRestore(IntPtr h)
    {
        if (_thread is not { } thread || !On || !Native.HasFrame(h) || !Conceal(h)) return;
        thread.BeginInvoke(async () =>
        {
            await Task.Delay(700);
            if (!Flights.ContainsKey(h)) Reveal(h); // o app nao quis voltar
        });
    }

    /// <summary>Minimiza com a copia ja pronta. Pode vir de qualquer thread.</summary>
    public static void MinimizeWindow(IntPtr h)
    {
        void Now() { Native.ForgetFocus(h); Native.ShowWindowAsync(h, Native.SW_MINIMIZE); }
        if (_thread is not { } thread || !On) { Now(); return; }
        thread.BeginInvoke(async () =>
        {
            _askedUntil = Environment.TickCount64 + 400;
            await Prepare(h);
            Now();
        });
    }

    static bool Same(RECT a, RECT b) => a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;

    /// <summary>Os botoes de minimizar e fechar ficam sempre no canto de cima.</summary>
    static bool OverButtons(Native.POINT c, RECT frame)
    {
        var scale = Native.MonitorOf(frame).Scale;
        return c.X <= frame.Right && c.X >= frame.Right - 170 * scale && c.Y >= frame.Top && c.Y <= frame.Top + 50 * scale;
    }

    static Native.POINT _cursor;

    /// <summary>Com o mouse parado e nada em andamento, nao ha o que conferir.</summary>
    static void Watch()
    {
        Native.GetCursorPos(out var c);
        var keys = Native.ShortcutKeyDown;
        var moved = c.X != _cursor.X || c.Y != _cursor.Y;
        _cursor = c;
        if (moved || keys || _standin is not null || Environment.TickCount64 < _askedUntil) Watch(Native.GetForegroundWindow(), c, keys);
    }

    /// <summary>O mouse chegou nos botoes da janela, ou vem um atalho: deixa a copia pronta embaixo dela.</summary>
    static async void Watch(IntPtr front, Native.POINT cursor, bool shortcut)
    {
        if (_preparing) return;
        var now = Environment.TickCount64;
        if (_standin is { } s && (!Native.Exists(s.For) || Native.IsIconic(s.For) || !Native.IsWindowVisible(s.For)))
        {
            if (now - _standinAt > 1000) DropStandin(); // acabou de sumir: o aviso do Windows ja chega e usa a copia
            return;
        }
        var wanted = now < _askedUntil || On && Frames.ContainsKey(front) && (shortcut || OverButtons(cursor, Native.FrameOf(front)));
        if (!wanted) { DropStandin(); return; }
        if (now >= _askedUntil) await Prepare(front);
    }

    static async Task Prepare(IntPtr h)
    {
        const int pace = 250;
        if (_preparing || Flights.ContainsKey(h) || Native.IsIconic(h) || Held.FirstOrDefault(c => c.Window == h) is not { } held) return;
        var frame = Native.FrameOf(h);
        var now = Environment.TickCount64;
        if (_standin is { } old && (old.For != h || !Same(old.Frame, frame))) DropStandin();
        if (_standin is not null && now - _standinAt < pace) return;
        _standinAt = now;
        if (!held.Refresh() && _standin is not null || !Fits(frame) || Native.FillsMonitor(h)) return; // nada mudou
        _preparing = true;
        try
        {
            if (await held.Read() is not { } image) return;
            using var owned = new Loan(image);
            // Imagem de outro tamanho e a de antes de redimensionar.
            if (Math.Abs(image.Width - frame.Width) > 2 || Math.Abs(image.Height - frame.Height) > 2) return;
            if (Flights.ContainsKey(h) || !Native.Exists(h) || Native.IsIconic(h)) return;
            var target = Destination(h, frame);
            var window = new GenieWindow(image, frame, target.Point, target.Width);
            owned.Keep();
            window.Prime(h);
            DropStandin(); // so agora: a nova ja esta no lugar
            _standin = new(window, h, frame, target);
        }
        catch (Exception e) when (IsExpected(e)) { DropStandin(); if (e is OutOfMemoryException) Recover(e); }
        finally { _preparing = false; }
    }

    /// <summary>Solta a imagem se ninguem ficar com ela.</summary>
    sealed class Loan(IDisposable thing) : IDisposable
    {
        bool _kept;
        public void Keep() => _kept = true;
        public void Dispose() { if (!_kept) thing.Dispose(); }
    }

    static Standin? Take(IntPtr h)
    {
        if (_standin is not { } s || s.For != h) return null;
        _standin = null;
        return s;
    }

    static void DropStandin()
    {
        if (_standin is not { } s) return;
        _standin = null;
        s.Window.Dispose();
    }
}
