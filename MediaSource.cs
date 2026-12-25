using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows.Media;

namespace MacBar;

/// <summary>De qual programa vem a musica. O Windows da o identificador do app, ou so o nome do executavel.</summary>
public static class MediaSource
{
    static readonly ConcurrentDictionary<string, (string Key, string Name)> Known = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<ImageSource?> Icon(string source)
    {
        if (source == "") return null;
        if (!Known.TryGetValue(source, out var app))
        {
            if (await Task.Run(() => Find(source)) is not { } found) return null; // sem guardar: o programa pode estar abrindo
            await Task.Run(() => Facts.Of(found.Key)); // o medidor de som vai precisar
            Known[source] = app = found;
        }
        return await AppIcons.Get(app.Key, app.Name);
    }

    /// <summary>A chave na dock, ou null enquanto o programa nao foi achado.</summary>
    public static string? KeyOf(string source) => Known.TryGetValue(source, out var app) ? app.Key : null;

    /// <summary>
    /// Traz para a frente a janela do programa que toca. Com varias, a que tem a musica no titulo, como a guia certa de um navegador.
    /// Sem nenhuma (o Spotify guardado na bandeja), abre o programa de novo.
    /// </summary>
    public static async void Open(string source, string title)
    {
        if (await Task.Run(() => KeyOf(source) ?? Find(source)?.Key) is not { } key) return;
        var window = await Task.Run(() => Pick(WindowsOf(key), title));
        if (window != 0) Native.Focus(window); else new DockItem(key).Launch();
    }

    /// <summary>Da frente para tras.</summary>
    static List<(IntPtr Window, string Title, bool Minimized)> WindowsOf(string key)
    {
        var same = Facts.SameFor(key);
        var found = new List<(IntPtr, string, bool)>();
        Native.EnumWindows((h, _) =>
        {
            if (Native.IsAppWindow(h) && Facts.SameFor(DockItem.KeyOf(h)) == same) found.Add((h, Native.TitleOf(h), Native.IsIconic(h)));
            return true;
        }, IntPtr.Zero);
        return found;
    }

    static IntPtr Pick(List<(IntPtr Window, string Title, bool Minimized)> windows, string title) =>
        windows.OrderBy(w => title != "" && w.Title.Contains(title, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1).ThenBy(w => w.Minimized).Select(w => w.Window).FirstOrDefault();

    static (string Key, string Name)? Find(string source)
    {
        if (!source.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            if (ShellApi.DisplayName(@"shell:AppsFolder\" + source) is { } name) return (source, name);
            // Navegador com mais de um perfil: "Chrome.UserData.Profile1".
            var dot = source.IndexOf('.');
            if (dot > 0 && ShellApi.DisplayName(@"shell:AppsFolder\" + source[..dot]) is { } browser) return (source[..dot], browser);
        }
        var file = System.IO.Path.GetFileNameWithoutExtension(source);
        foreach (var process in Process.GetProcessesByName(file))
            using (process)
                if (Native.ExeOf((uint)process.Id) is { Length: > 0 } exe)
                {
                    var key = DockItem.NormalizePath(exe);
                    return (key, DockItem.NameOf(key));
                }
        return null;
    }
}
