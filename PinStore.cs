using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MacBar;

public record Pin(string Key, string? Name);

/// <summary>Apps fixados, em %USERPROFILE%\.macbar\dock.json. Na primeira vez, copia os da barra do Windows.</summary>
public static class PinStore
{
    public static readonly string Folder = Environment.GetEnvironmentVariable("MACBAR_HOME")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".macbar");
    static readonly string FilePath = Path.Combine(Folder, "dock.json");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static List<Pin> Load()
    {
        if (Read(FilePath) is { } saved) return saved;
        var pins = ImportFromTaskbar();
        Save(pins);
        return pins;
    }

    public static void Save(IEnumerable<Pin> pins) => Write(FilePath, pins);

    /// <summary>null se o arquivo nao existir ou estiver estragado.</summary>
    public static List<Pin>? Read(string file)
    {
        if (!File.Exists(file)) return null;
        try { return JsonSerializer.Deserialize<List<Pin>>(File.ReadAllText(file)) ?? []; }
        catch (JsonException) { File.Copy(file, file + ".invalido", true); return null; }
    }

    public static void Write(string file, IEnumerable<Pin> pins)
    {
        Directory.CreateDirectory(Folder);
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(pins.ToList(), Options));
        File.Move(tmp, file, true);
    }

    static List<Pin> ImportFromTaskbar()
    {
        var found = new List<(int Pos, Pin Pin)>();
        var blob = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband", "Favorites", null) as byte[] ?? [];
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        if (Directory.Exists(dir))
            foreach (var lnk in Directory.GetFiles(dir, "*.lnk"))
            {
                // A ordem na barra e a ordem em que os nomes aparecem no registro.
                var pos = blob.AsSpan().IndexOf(Encoding.Unicode.GetBytes(Path.GetFileName(lnk)));
                if (blob.Length > 0 && pos < 0) continue; // atalho velho, ja desafixado
                if (Resolve(lnk) is { } pin) found.Add((pos, pin));
            }
        for (var offset = 0; offset < 2 && blob.Length > 1; offset++)
        {
            var text = Encoding.Unicode.GetString(blob, offset, (blob.Length - offset) / 2 * 2);
            foreach (Match m in Regex.Matches(text, @"[A-Za-z0-9.\-]+_[a-z0-9]{13}![A-Za-z0-9.]+"))
                found.Add((m.Index * 2 + offset, new Pin(m.Value, null)));
        }
        return found.OrderBy(f => f.Pos).Select(f => f.Pin).DistinctBy(p => p.Key, StringComparer.OrdinalIgnoreCase).ToList();
    }

    static Pin? Resolve(string lnk)
    {
        var name = Path.GetFileNameWithoutExtension(lnk);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic link = shell.CreateShortcut(lnk);
        string target = link.TargetPath, args = link.Arguments;
        if (target == "" && name is "File Explorer" or "Explorador de Arquivos")
            return new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), Tr("Explorador de Arquivos"));
        if (target == "") return null;
        return new(Unwrap(target, args), name);
    }

    /// <summary>Troca o Update.exe do Squirrel pelo programa que ele abre.</summary>
    public static string Unwrap(string target, string args)
    {
        var squirrel = Regex.Match(args, @"--processStart[= ]+""?([^""\s]+\.exe)");
        if (squirrel.Success) target = Path.Combine(Path.GetDirectoryName(target)!, squirrel.Groups[1].Value);
        return DockItem.NormalizePath(target);
    }
}
