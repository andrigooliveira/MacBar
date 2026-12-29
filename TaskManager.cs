using System.IO;
using Microsoft.Win32;

namespace MacBar;

/// <summary>
/// Quem mostra os processos: o Gerenciador de Tarefas do Windows ou, se a pessoa o instalou e pediu nos Ajustes, o MacTask.
/// </summary>
public static class TaskManager
{
    public const string Page = "https://github.com/andrigooliveira/MacTask/releases/latest";

    /// <summary>O MacTask instalado. Lido a cada vez: ele pode entrar ou sair quando quiser.</summary>
    static string? MacTask =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\MacTask", "InstallLocation", null) is string { Length: > 0 } folder
        && Path.Combine(folder, "MacTask.exe") is var app && File.Exists(app) ? app : null;

    static string? Chosen => Settings.Current.OwnTasks ? MacTask : null;

    public static bool HasMacTask => MacTask is not null;

    public static string Name => Chosen is null ? Tr("Gerenciador de Tarefas") : "MacTask";

    /// <summary>Se o MacTask foi removido, o do Windows volta sozinho.</summary>
    public static void Open() => Ui.Run(Chosen ?? Lean.Tool("taskmgr.exe"));
}
