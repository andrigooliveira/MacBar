using System.Diagnostics;
using System.Windows;

namespace MacBar;

public static class Program
{
    const string MutexName = "MacBar.Instance", QuitName = "MacBar.Quit";

    [STAThread]
    public static void Main(string[] args)
    {
        switch (args.FirstOrDefault())
        {
            case "--watchdog": Watchdog(int.Parse(args[1])); return;
            case "--restore": TaskbarController.RestoreFromFile(); return;
            case "--dock-only" or "--bar-only": // desenvolvimento: uma peca so, sem mexer na barra do Windows
                Lang.Start();
                Lean.Start();
                var dev = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Ui.LoadTheme(dev);
                using (var bar = new TaskbarController())
                {
                    Window w = args[0] == "--dock-only" ? new Dock() : new TopBar(bar);
                    dev.Startup += (_, _) => { w.Show(); DockDoor.Open(dev.Dispatcher); if (args.Contains("--settings")) SettingsWindow.Open(); };
                    dev.Run();
                }
                return;
            case "--update": Lang.Start(); Environment.ExitCode = Updater.RunFromConsole(); return;
            case "--quit":
                if (EventWaitHandle.TryOpenExisting(QuitName, out var q)) q.Set();
                return;
        }

        using var mutex = new Mutex(false, MutexName);
        // Depois de atualizar, a versao anterior ainda pode estar fechando.
        if (!Acquire(mutex, args.Contains("--updated") ? 20000 : 1000)) return; // ja esta aberto

        Welcome.Look();
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitName);
        using (Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--watchdog {Environment.ProcessId}") { UseShellExecute = false })) { }

        Lang.Start();
        Lean.Start();
        WindowGenie.RestoreFromFile();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Ui.LoadTheme(app);
        using var taskbar = new TaskbarController();
        var top = new TopBar(taskbar);
        var dock = new Dock();
        app.SessionEnding += (_, _) => taskbar.Restore();
        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => app.Dispatcher.BeginInvoke(() => app.Shutdown()), null, -1, true);
        app.Startup += (_, _) => { taskbar.Hide(); top.Show(); dock.Show(); Docks.Start(); DockDoor.Open(app.Dispatcher); Launchpad.Watch(); if (args.Contains("--settings")) SettingsWindow.Open(); if (args.Contains("--welcome")) Welcome.Open(); else Welcome.OpenIfFirst(); };
        app.Run();
        Settings.Current.Flush();
    }

    /// <summary>Processo separado: se o principal morrer de qualquer jeito, devolve a barra.</summary>
    static void Watchdog(int pid)
    {
        try { using var p = Process.GetProcessById(pid); p.WaitForExit(); }
        catch (ArgumentException) { }
        using var mutex = new Mutex(false, MutexName);
        // Se outra instancia ja assumiu, a barra e responsabilidade dela.
        if (Acquire(mutex, 0)) { TaskbarController.RestoreFromFile(); WindowGenie.RestoreFromFile(); mutex.ReleaseMutex(); }
    }

    static bool Acquire(Mutex m, int ms)
    {
        try { return m.WaitOne(ms); }
        catch (AbandonedMutexException) { return true; }
    }
}
