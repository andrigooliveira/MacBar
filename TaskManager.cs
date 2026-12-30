namespace MacBar;

/// <summary>
/// Quem mostra os processos: o Gerenciador de Tarefas do Windows ou, se a pessoa o instalou e pediu nos Ajustes, o MacTask.
/// </summary>
public static class TaskManager
{
    public const string Page = "https://github.com/andrigooliveira/MacTask/releases/latest";

    static string? MacTask => Modules.Tasks;

    static string? Chosen => Settings.Current.OwnTasks ? MacTask : null;

    public static string Name => Chosen is null ? Tr("Gerenciador de Tarefas") : "MacTask";

    /// <summary>Se o MacTask foi removido, o do Windows volta sozinho.</summary>
    public static void Open() => Ui.Run(Chosen ?? Lean.Tool("taskmgr.exe"));
}
