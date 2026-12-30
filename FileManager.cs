using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MacBar;

/// <summary>
/// Quem mostra as pastas: o Explorer ou, se a pessoa o instalou e pos no lugar dele, o MacFiles.
/// Sem o MacFiles, tudo passa pelo Explorer como sempre.
/// </summary>
public static partial class FileManager
{
    public static readonly string Explorer = Lean.Tool("explorer.exe");

    [GeneratedRegex("^\"([^\"]+\\\\MacFiles\\.exe)\"", RegexOptions.IgnoreCase)] private static partial Regex Program();

    /// <summary>O programa que abre pastas para esta pessoa, se for o MacFiles. Lido a cada vez: ela pode ligar ou desligar quando quiser.</summary>
    static string? MacFiles =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Classes\Directory\shell\open\command", "", null) is string command
        && Program().Match(command) is { Success: true } m && File.Exists(m.Groups[1].Value) ? m.Groups[1].Value : null;

    /// <summary>As pastas abrem no MacFiles.</summary>
    public static bool Replaced => MacFiles is not null;

    static bool IsExplorer(string key) => key.Equals(Explorer, StringComparison.OrdinalIgnoreCase);

    /// <summary>As janelas dele contam como as do Explorador: um icone so na dock.</summary>
    public static bool StandsIn(string exe) => exe.EndsWith(@"\MacFiles.exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>O nome do programa que aquele icone abre: o lugar e do Explorador, mas quem atende pode ser o MacFiles.</summary>
    public static string NameOf(string key, string name) => IsExplorer(key) && MacFiles is not null ? "MacFiles" : name;

    /// <summary>O programa de quem e o icone: no lugar do Explorador, o MacFiles.</summary>
    public static (string Key, string? Name) Behind(string key, string? name) => IsExplorer(key) && MacFiles is { } app ? (app, "MacFiles") : (key, name);

    /// <summary>O nome de quem e dono da janela. A Lixeira, por exemplo, continua sendo do Explorer.</summary>
    public static string NameOf(IntPtr window, string key, string name) =>
        window != IntPtr.Zero && IsExplorer(key) && StandsIn(Native.ProcessOf(window).Exe) ? "MacFiles" : name;

    /// <summary>Uma janela nova, na tela de entrada.</summary>
    public static void Open() => Ui.Run(MacFiles ?? Explorer);

    /// <summary>Uma pasta. Um arquivo abre pelo Explorer, para o app nao virar filho do MacBar.</summary>
    public static void Open(string path)
    {
        if (MacFiles is { } app && Directory.Exists(path)) Ui.Run(app, $"--pasta \"{path}\"");
        else Ui.Run(Explorer, $"\"{path}\"");
    }

    /// <summary>A pasta de um arquivo, com ele selecionado.</summary>
    public static void Show(string file)
    {
        if (MacFiles is { } app) Ui.Run(app, $"--mostrar \"{file}\"");
        else Ui.Run(Explorer, $"/select,\"{file}\"");
    }
}
