using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MacBar.Setup;

/// <summary>Onde cada coisa fica. MACBAR_SETUP_TESTE leva tudo para uma pasta de testes e nao mexe no MacBar aberto.</summary>
public static class Places
{
    static readonly string? Test = Environment.GetEnvironmentVariable("MACBAR_SETUP_TESTE");
    static readonly string EntryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MacBar" + (Testing ? "-teste" : "");
    const string LinkName = "MacBar.lnk";

    public static bool Testing => !string.IsNullOrEmpty(Test);

    static string Folder(string test, Environment.SpecialFolder real) => Testing ? Directory.CreateDirectory(Path.Combine(Test, test)).FullName : Environment.GetFolderPath(real);

    /// <summary>Dentro da conta do usuario: nao pede administrador, e o app consegue se atualizar sozinho.</summary>
    public static string DefaultTarget => Path.Combine(Folder("local", Environment.SpecialFolder.LocalApplicationData), "Programs", "MacBar");
    static string Desktop => Folder("desktop", Environment.SpecialFolder.DesktopDirectory);
    static string Startup => Folder("inicializar", Environment.SpecialFolder.Startup);
    static string Programs => Folder("programas", Environment.SpecialFolder.Programs);

    /// <summary>Ajustes, fixados e icones do usuario.</summary>
    public static string Data => Environment.GetEnvironmentVariable("MACBAR_HOME") ?? Path.Combine(Folder("perfil", Environment.SpecialFolder.UserProfile), ".macbar");

    // ---- Instalacao registrada no Windows ----

    /// <summary>A pasta instalada, ou null.</summary>
    public static string? Installed()
    {
        using var key = Registry.CurrentUser.OpenSubKey(EntryPath);
        return key?.GetValue("InstallLocation") is string folder && File.Exists(Path.Combine(folder, "MacBar.exe")) ? folder : null;
    }

    /// <summary>Faz o MacBar aparecer em Aplicativos instalados.</summary>
    public static void Register(string folder, string version)
    {
        using var key = Registry.CurrentUser.CreateSubKey(EntryPath);
        key.SetValue("DisplayName", "MacBar");
        key.SetValue("DisplayVersion", version);
        key.SetValue("Publisher", "Andrigo Oliveira");
        key.SetValue("DisplayIcon", Path.Combine(folder, "MacBar.exe"));
        key.SetValue("InstallLocation", folder);
        key.SetValue("UninstallString", $"\"{Path.Combine(folder, "Desinstalar.exe")}\"");
        key.SetValue("URLInfoAbout", "https://github.com/andrigooliveira/MacBar");
        key.SetValue("EstimatedSize", (int)(new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024));
        key.SetValue("NoModify", 1);
        key.SetValue("NoRepair", 1);
    }

    public static void Unregister(string folder)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(EntryPath))
            if (key?.GetValue("InstallLocation") is not string registered || !Same(registered, folder)) return;
        Registry.CurrentUser.DeleteSubKeyTree(EntryPath, false);
    }

    public static bool Same(string a, string b) =>
        Path.GetFullPath(a).TrimEnd('\\').Equals(Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    // ---- Atalhos ----

    static string[] LinksIn(string folder) => Directory.GetFiles(folder, "*.lnk")
        .Where(l => ShellLink.Target(l) is { Length: > 0 } t && Path.GetFileName(t).Equals("MacBar.exe", StringComparison.OrdinalIgnoreCase)).ToArray();

    /// <summary>Ja existe um atalho para algum MacBar na pasta Inicializar.</summary>
    public static bool StartsWithWindows => LinksIn(Startup).Length > 0;

    public static bool OnDesktop => LinksIn(Desktop).Length > 0;

    /// <summary>
    /// Iniciar com o Windows e so um atalho na pasta Inicializar, que o usuario ve e pode apagar. O de outra copia sai: duas
    /// abririam juntas.
    /// </summary>
    public static void WriteLinks(string folder, bool desktop, bool startup)
    {
        var exe = Path.Combine(folder, "MacBar.exe");
        ShellLink.Create(Path.Combine(Programs, LinkName), exe);
        if (desktop) ShellLink.Create(Path.Combine(Desktop, LinkName), exe);
        foreach (var link in LinksIn(Startup)) File.Delete(link);
        if (startup) ShellLink.Create(Path.Combine(Startup, LinkName), exe);
    }

    /// <summary>Tira so os atalhos que levam a esta pasta.</summary>
    public static void RemoveLinks(string folder)
    {
        foreach (var place in new[] { Desktop, Startup, Programs })
            foreach (var link in LinksIn(place))
                if (Same(Path.GetDirectoryName(ShellLink.Target(link)), folder)) File.Delete(link);
    }
}
