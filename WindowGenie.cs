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

    const uint Foreground = 0x3, MoveEnd = 0xB, MinimizeStart = 0x16, MinimizeEnd = 0x17, Destroy = 0x8001, ShowEvent = 0x8002, HideEvent = 0x8003;
    const int MaxFlights = 4, MinSize = 120;

    // Janelas invisiveis por nossa conta. Se o app cair no meio, o arquivo diz quais devolver.
    static readonly string StateFile = Path.Combine(PinStore.Folder, "genie.state");
    static readonly ConcurrentDictionary<IntPtr, CancellationTokenSource> Flights = new();
    static readonly ConcurrentDictionary<IntPtr, bool> Cloaked = new();

    static readonly Native.WinEventProc OnEvent = Handle; // referencia viva: o Windows chama este delegate
    static readonly Dictionary<IntPtr, RECT> Frames = [];
    static readonly List<GenieCapture> Held = []; // a janela em uso e a anterior, que pode estar fechando
    static readonly Stack<GenieWindow> Spare = [];
    static readonly HashSet<IntPtr> Stilled = []; // sem as animacoes do Windows, que apareceriam por tras da nossa
    static readonly List<IntPtr> Hooks = [];
    static Dispatcher? _thread;
    static DispatcherTimer? _timer;
    static Func<IntPtr, Target?>? _find;
    static IntPtr _behind; // a dock, na ultima vez que a vimos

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
        foreach (var (min, max) in new[] { (Foreground, Foreground), (MoveEnd, MoveEnd), (MinimizeStart, MinimizeEnd), (Destroy, HideEvent) })
            Hooks.Add(Native.SetWinEventHook(min, max, IntPtr.Zero, OnEvent, 0, 0, skipOwn));
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _timer.Tick += (_, _) => Observe();
        _timer.Start();
        for (var i = 0; i < 2; i++) Spare.Push(new GenieWindow());
        Observe();
    }

    static void End()
    {
        foreach (var h in Hooks) Native.UnhookWinEvent(h);
        Hooks.Clear();
        _timer?.Stop();
        foreach (var h in Cloaked.Keys) Reveal(h);
        ReleaseStilled();
        foreach (var c in Held) c.Dispose();
        Held.Clear();
        foreach (var w in Spare) w.Close();
        Spare.Clear();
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
            if (Cloaked.IsEmpty) File.Delete(StateFile);
            else File.WriteAllLines(StateFile, Cloaked.Keys.Select(h => h.ToString()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static bool Conceal(IntPtr h)
    {
        Cloaked[h] = true;
        SaveState(); // antes, para nenhuma queda deixar a janela perdida
        if (Native.Cloak(h, true)) return true;
        Cloaked.TryRemove(h, out _);
        SaveState();
        return false;
    }

    static void Reveal(IntPtr h)
    {
        if (!Cloaked.ContainsKey(h)) return;
        if (Native.Exists(h) && !Native.Cloak(h, false)) Native.Cloak(h, false); // o Explorer pode ter acabado de voltar
        Cloaked.TryRemove(h, out _);
        SaveState();
    }

    // ---- Acompanhar as janelas ----

    static bool Fits(RECT r) => r.Width >= MinSize && r.Height >= MinSize;

    /// <summary>Anota onde as janelas estao e guarda a imagem da que esta em uso: depois de fechada, nao ha mais de onde tirar.</summary>
    static void Observe()
    {
        var on = Settings.Current.Genie;
        if (!on) ReleaseStilled();
        var open = new HashSet<IntPtr>();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsAppWindow(h)) return true;
            open.Add(h);
            if (on) Still(h);
            if (!Native.IsIconic(h) && !Flights.ContainsKey(h)) Frames[h] = Native.FrameOf(h);
            return true;
        }, IntPtr.Zero);
        foreach (var gone in Frames.Keys.Where(h => !open.Contains(h) && !Native.Exists(h)).ToList()) Frames.Remove(gone);

        Stilled.RemoveWhere(h => !Native.Exists(h));

        var front = Native.GetForegroundWindow();
        var hold = open.Contains(front) && !Native.IsIconic(front) && Native.HasFrame(front) && on;
        // Tela cheia: nada nosso pode custar quadros a um jogo.
        if (!on || hold && Native.FillsMonitor(front)) { DropHeld(0); return; }
        if (hold && !Flights.ContainsKey(front)) Try(() => Hold(front));
    }

    static void Still(IntPtr h)
    {
        if (Native.HasFrame(h) && Stilled.Add(h)) Native.SkipTransitions(h);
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
            Ready(known);
            Held.Remove(known);
            Held.Insert(0, known);
            return;
        }
        Held.Insert(0, new GenieCapture(h));
        DropHeld(2);
    }

    static async void Ready(GenieCapture capture)
    {
        try { await capture.Prepare(); }
        catch (Exception e) when (IsExpected(e)) { } // a janela fechou no meio da copia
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
        if (obj != 0 || child != 0 || h == IntPtr.Zero || !Settings.Current.Genie) return;
        switch (ev)
        {
            case Foreground: _thread?.BeginInvoke(DispatcherPriority.Background, Observe); break;
            case MoveEnd: if (Frames.ContainsKey(h)) Frames[h] = Native.FrameOf(h); break;
            case MinimizeStart: Run(h, Minimize); break;
            case MinimizeEnd: Run(h, Restore); break;
            // Uma janela que so voltou de escondida tambem conta como aberta.
            case ShowEvent: if (!Frames.ContainsKey(h) && !Flights.ContainsKey(h) && Native.IsAppWindow(h) && Native.HasFrame(h)) Run(h, Open); break;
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
        catch (Exception e) when (IsExpected(e)) { GenieCapture.Reset(); }
        finally
        {
            // Se outro movimento da mesma janela comecou, quem a devolve e ele.
            if (Flights.TryRemove(new(h, cancel))) Reveal(h);
        }
    }

    static void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (IsExpected(e)) { DropHeld(0); GenieCapture.Reset(); }
    }

    // Falhas da placa de video ou de uma janela que sumiu no caminho: o movimento so nao acontece.
    static bool IsExpected(Exception e) => e is COMException or ArgumentException or InvalidOperationException or InvalidCastException or UnauthorizedAccessException or OperationCanceledException;

    static double Time => Settings.Current.GenieTime;

    static GenieWindow Rent() => Spare.TryPop(out var w) ? w : new GenieWindow();
    static void Return(GenieWindow w) { w.Clear(); Spare.Push(w); }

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

    static async Task Minimize(IntPtr h, CancellationToken cancel)
    {
        if (!Frames.TryGetValue(h, out var frame)) frame = Native.RestoredFrameOf(h);
        if (!Fits(frame) || !Native.HasFrame(h)) return;
        GenieWindow still = Rent(), pour = Rent();
        try
        {
            // A imagem parada entra antes de tudo: a janela ja sumiu.
            if (!still.Mirror(h, frame, _behind) || !Conceal(h)) return;
            var target = Destination(h, frame);
            using var capture = new GenieCapture(still.Handle);
            if (!await capture.WaitImage(250) || await capture.Read() is not { } image || cancel.IsCancellationRequested) return;
            await pour.Pour(image, frame, target.Point, target.Width, false, target.Behind, Time, still.Clear, cancel);
        }
        finally { Return(still); Return(pour); }
    }

    static async Task Restore(IntPtr h, CancellationToken cancel)
    {
        if (!Native.HasFrame(h) || !Conceal(h)) return;
        await Task.Delay(30, cancel); // a janela volta ao tamanho e se redesenha
        await Emerge(h, cancel);
    }

    static async Task Open(IntPtr h, CancellationToken cancel)
    {
        Still(h);
        if (Native.ClassOf(h) is "MozillaWindowClass") return; // o Firefox abre outra janela se a primeira some
        if (!Fits(Native.FrameOf(h)) || Native.FillsMonitor(h) || !Conceal(h)) return;
        await Task.Delay(90, cancel); // tempo de a janela desenhar o conteudo e a dock criar o icone
        await Emerge(h, cancel);
    }

    static async Task Emerge(IntPtr h, CancellationToken cancel)
    {
        var frame = Native.FrameOf(h);
        if (!Fits(frame) || Native.IsIconic(h) || Native.FillsMonitor(h)) return;
        using var capture = new GenieCapture(h);
        if (!await capture.WaitImage(250) || await capture.Read() is not { } image || cancel.IsCancellationRequested) return;
        var target = Destination(h, frame);
        var pour = Rent();
        try
        {
            await pour.Pour(image, frame, target.Point, target.Width, true, target.Behind, Time, () => { }, cancel);
            if (cancel.IsCancellationRequested) return;
            Frames[h] = frame;
            Reveal(h);
            await Task.Delay(40, CancellationToken.None); // a de verdade ja esta embaixo quando a imagem sai
        }
        finally { Return(pour); }
    }

    static async Task Close(IntPtr h, RECT frame, CancellationToken cancel)
    {
        if (Held.FirstOrDefault(c => c.Window == h) is not { } capture) return;
        Held.Remove(capture);
        using (capture)
        {
            if (Native.Exists(h) && Native.IsWindowVisible(h)) return;
            var target = Destination(h, frame); // ja: a dock esta para tirar o icone
            if (await capture.Latest() is not { } image || !Fits(frame)) return;
            var pour = Rent();
            try { await pour.Pour(image, frame, target.Point, target.Width, false, target.Behind, Time, () => { }, cancel); }
            finally { Return(pour); }
        }
    }
}
