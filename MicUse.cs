using System.Diagnostics;
using Microsoft.Win32;

namespace MacBar;

/// <summary>Qual programa esta usando o microfone, pelo mesmo registro que o Windows mostra em Privacidade. Nada e gravado nem ouvido.</summary>
public static class MicUse
{
    const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

    public record User(string Key, string Name);

    /// <summary>null quando ninguem usa. Le o registro: chamar fora da thread da tela.</summary>
    public static User? Current()
    {
        try
        {
            using var store = Registry.CurrentUser.OpenSubKey(Store);
            if (store is null) return null;
            foreach (var family in store.GetSubKeyNames())
            {
                if (family == "NonPackaged") continue;
                using var app = store.OpenSubKey(family);
                if (InUse(app) && Packaged(family) is { } user) return user;
            }
            using var classic = store.OpenSubKey("NonPackaged");
            foreach (var path in classic?.GetSubKeyNames() ?? [])
            {
                using var app = classic!.OpenSubKey(path);
                if (InUse(app) && Classic(path.Replace('#', '\\')) is { } user) return user;
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { }
        return null;
    }

    /// <summary>O Windows zera a hora do fim enquanto o uso dura.</summary>
    static bool InUse(RegistryKey? app) =>
        app?.GetValue("LastUsedTimeStart") is long start && start != 0 && app.GetValue("LastUsedTimeStop") is long stop && stop == 0;

    // Um programa que travou deixa a marca acesa: so vale se ele ainda estiver aberto.
    static User? Classic(string exe)
    {
        foreach (var process in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(exe)))
            using (process)
                if (Native.ExeOf((uint)process.Id).Equals(exe, StringComparison.OrdinalIgnoreCase))
                {
                    var key = DockItem.NormalizePath(exe);
                    return new(key, DockItem.NameOf(key));
                }
        return null;
    }

    static User? Packaged(string family)
    {
        if (Finder.Apps.FirstOrDefault(a => a.Key.StartsWith(family + "!", StringComparison.OrdinalIgnoreCase)) is not { } app) return null; // parte do proprio Windows
        var folder = @"\WindowsApps\" + family[..family.LastIndexOf('_')] + "_";
        foreach (var process in Process.GetProcesses())
            using (process)
                if (Native.ExeOf((uint)process.Id).Contains(folder, StringComparison.OrdinalIgnoreCase)) return new(app.Key, app.Name);
        return null;
    }
}
