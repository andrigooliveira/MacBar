using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace MacBar;

/// <summary>
/// Quantas novidades cada app tem. O Windows nao conta o numero que o app poe na barra de tarefas, entao ele vem de dois lugares:
/// o titulo da janela, como em "(3) Discord", e os avisos na central do Windows que chegaram depois do ultimo uso do app.
/// </summary>
public static partial class Unread
{
    public record Notice(string App, string Name, DateTimeOffset Time);

    static readonly Dictionary<string, DateTimeOffset> Seen = new(StringComparer.OrdinalIgnoreCase);
    static readonly DateTimeOffset Start = DateTimeOffset.Now;
    static bool _asked;

    [GeneratedRegex(@"^\((\d{1,4})\+?\)\s+(.+)$|^(.+?)\s+\((\d{1,4})\+?\)$")] private static partial Regex Counted();
    [GeneratedRegex(@"\.\w{2,5}\b")] private static partial Regex FileName();

    /// <summary>Os avisos na central; vazio sem permissao.</summary>
    public static Task<List<Notice>> Read() => Task.Run(async () =>
    {
        var list = new List<Notice>();
        try
        {
            var listener = UserNotificationListener.Current;
            var status = listener.GetAccessStatus();
            if (status == UserNotificationListenerAccessStatus.Unspecified && !_asked) { _asked = true; status = await listener.RequestAccessAsync(); }
            if (status != UserNotificationListenerAccessStatus.Allowed) return list;
            foreach (var n in await listener.GetNotificationsAsync(NotificationKinds.Toast))
            {
                try { list.Add(new(n.AppInfo.AppUserModelId, n.AppInfo.DisplayInfo.DisplayName, n.CreationTime)); }
                catch (Exception e) when (e is COMException or NullReferenceException or ArgumentException or InvalidOperationException) { } // alguns programas nao se identificam
            }
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { }
        return list;
    });

    /// <summary>O app esta em uso agora: o que chegou ate aqui ja foi visto.</summary>
    public static void See(DockItem item) => Seen[item.Key] = DateTimeOffset.Now;

    public static int Count(DockItem item, List<Notice> notices)
    {
        var titles = IsBrowser(item.Key) ? 0 : item.Windows.Select(h => InTitle(Native.TitleOf(h), item.Name)).DefaultIfEmpty().Max();
        var since = Seen.GetValueOrDefault(item.Key, Start.AddHours(-12)); // avisos de dias atras nao sao novidade
        var ids = item.Windows.Select(ShellApi.WindowAumid).Where(id => id != "").Append(item.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Math.Max(titles, notices.Count(n => n.Time > since && (ids.Contains(n.App) || n.Name.Equals(item.Name, StringComparison.CurrentCultureIgnoreCase))));
    }

    /// <summary>O numero so vale ao lado do nome do app: "(2) contrato.docx - Word" e um arquivo.</summary>
    public static int InTitle(string title, string app)
    {
        if (Counted().Match(title) is not { Success: true } m) return 0;
        var (number, rest) = m.Groups[1].Success ? (m.Groups[1].Value, m.Groups[2].Value) : (m.Groups[4].Value, m.Groups[3].Value);
        var ours = m.Groups[1].Success ? rest.StartsWith(app, StringComparison.OrdinalIgnoreCase) || rest.EndsWith(app, StringComparison.OrdinalIgnoreCase) : rest.Equals(app, StringComparison.OrdinalIgnoreCase);
        return ours && !FileName().IsMatch(rest) ? int.Parse(number) : 0;
    }

    /// <summary>No navegador o numero e da aba aberta.</summary>
    static bool IsBrowser(string key) => Path.GetFileName(key).ToLowerInvariant() is "chrome.exe" or "msedge.exe" or "firefox.exe" or "brave.exe" or "opera.exe" or "vivaldi.exe" or "explorer.exe";
}
