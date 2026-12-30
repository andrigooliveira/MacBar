using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MacBar;

/// <summary>Um conjunto de telas do MacTV.</summary>
public sealed record Scene(int Id, string Name, int Icon, int Color);

/// <summary>Os cenarios do MacTV. Ele anota tudo em um arquivo, com o proprio endereco; a troca e pedida a ele, que sabe desfazer se der errado.</summary>
public static class ScreenScenes
{
    static readonly bool Trial = Environment.GetEnvironmentVariable("MACBAR_HOME") is not null; // de teste para teste: nenhuma tela muda
    static readonly string FilePath = Trial ? Path.Combine(Path.GetTempPath(), @"MacTV-teste\cenarios.txt")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"MacTV\cenarios.txt");

    // Na mesma ordem do MacTV.
    static readonly string[] Glyphs = ["\uE7F4", "\uE7FC", "\uE8A9", "\uE8B2", "\uE8D6", "\uE821", "\uE80F", "\uE734"];
    static readonly (uint Top, uint Bottom)[] Colors = [(0x3FB2FF, 0x0A5CFF), (0xA78BFF, 0x5A35F0), (0x4FE07F, 0x06A35A), (0xFFD04A, 0xFF9500), (0xFF7AB8, 0xF0246E), (0x4FD8EB, 0x0079B8), (0xA6A6AD, 0x6C6C73)];

    /// <summary>Muda quando algum cenario muda.</summary>
    public static DateTime Stamp => File.GetLastWriteTimeUtc(FilePath);

    static string[] Lines()
    {
        try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath) : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    /// <summary>O MacTV desta pessoa, se ela tem.</summary>
    public static string? App => AppIn(Lines());

    static string? AppIn(string[] lines) =>
        lines.FirstOrDefault(l => l.StartsWith("programa="))?["programa=".Length..] is { } app
        && Path.IsPathFullyQualified(app) && Path.GetFileName(app).Equals("MacTV.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(app) ? app : null;

    /// <summary>Os cenarios e o que esta em uso; 0 quando as telas nao formam nenhum.</summary>
    public static (List<Scene> All, int Now) Read()
    {
        var lines = Lines();
        var all = new List<Scene>();
        var now = 0;
        if (AppIn(lines) is null) return (all, now);
        foreach (var line in lines)
        {
            var cut = line.IndexOf('=');
            if (cut < 0) continue;
            var (key, value) = (line[..cut], line[(cut + 1)..]);
            if (key == "cenario") { all.Add(new(0, value, 0, 0)); continue; }
            if (!int.TryParse(value, out var n) || n < 0) continue;
            if (key == "agora") now = n;
            if (all.Count == 0) continue;
            all[^1] = key switch { "id" => all[^1] with { Id = n }, "icone" => all[^1] with { Icon = n % Glyphs.Length }, "cor" => all[^1] with { Color = n % Colors.Length }, _ => all[^1] };
        }
        all.RemoveAll(s => s.Id == 0);
        return (all, now);
    }

    static void Ask(string what) { if (App is { } app) Ui.Run(app, Trial ? "--teste " + what : what); }
    public static void Use(int id) => Ask("--cenario " + id);
    public static void Edit() => Ask("--cenarios");
    public static void EditWidget() => Ask("--widget");

    /// <summary>O azulejo do cenario, como no widget.</summary>
    public static Border Tile(Scene scene, double size)
    {
        static Color Of(uint c) => Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c);
        var (top, bottom) = Colors[scene.Color];
        var glyph = Kit.Glyph(Glyphs[scene.Icon], size * 0.55);
        glyph.Foreground = Brushes.White;
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Width = size, Height = size, CornerRadius = new(size * 0.27), Background = new LinearGradientBrush(Of(top), Of(bottom), 90), Child = glyph, HorizontalAlignment = HorizontalAlignment.Center };
    }
}
