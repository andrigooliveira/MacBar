using System.IO;
using Microsoft.Win32;

namespace MacBar;

/// <summary>Os outros apps Mac que trabalham junto com o MacBar. Tudo e lido a cada vez: eles podem entrar ou sair quando quiserem.</summary>
public static class Modules
{
    public const string FilesPage = "https://github.com/andrigooliveira/MacFiles/releases/latest";

    /// <summary>Um app instalado pelo instalador dele.</summary>
    public static string? Installed(string name) =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\" + name, "InstallLocation", null) is string { Length: > 0 } folder
        && Path.Combine(folder, name + ".exe") is var app && File.Exists(app) ? app : null;

    public static string? Files => Installed("MacFiles");
    public static string? Tasks => Installed("MacTask");
}
