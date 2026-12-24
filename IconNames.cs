using System.Text;
using System.Text.RegularExpressions;

namespace MacBar;

/// <summary>Compara nomes de programas sem se prender a acento, pontuacao, versao ou palavras que nao identificam nada.</summary>
public static partial class IconNames
{
    static readonly HashSet<string> Noise = new(StringComparer.Ordinal)
    {
        "x64", "x86", "amd64", "arm64", "64bit", "32bit", "bit", "bits", "win64", "win32", "win", "shipping", "launcher", "client", "cliente", "desktop", "app", "application", "aplicativo",
        "community", "professional", "enterprise", "ultimate", "standard", "premium", "edition", "extreme", "portable", "beta", "alpha", "preview", "insiders", "insider", "canary", "nightly", "stable",
        "release", "lts", "browser", "navegador", "for", "para", "windows", "pc", "software", "inc", "llc", "ltd", "corporation", "classic", "new", "gui", "ui", "exe", "main", "helper", "cc"
    };
    static readonly HashSet<string> Makers = new(StringComparer.Ordinal) { "microsoft", "windows", "adobe", "google", "mozilla", "jetbrains", "autodesk", "apple", "the" };

    [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]|[®™©]")] private static partial Regex Asides();
    [GeneratedRegex(@"[\s_\-–—:|/\\,]+")] private static partial Regex Gaps();
    [GeneratedRegex(@"^v?\d+(\.\d+)*[a-z]?$")] private static partial Regex Version();
    [GeneratedRegex(@"(?<=[a-z\d])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")] private static partial Regex Humps();

    /// <summary>So letras, numeros e os sinais que distinguem um nome: "Notepad++" e "C#".</summary>
    public static string Compact(string text)
    {
        var s = new StringBuilder();
        foreach (var c in Finder.Plain(text)) if (char.IsLetterOrDigit(c) || c is '+' or '#') s.Append(c);
        return s.ToString();
    }

    /// <summary>"WhatsAppDesktop" vira "Whats App Desktop".</summary>
    public static string Unhump(string text) => Humps().Replace(text, " ");

    public static string[] Words(string text) =>
        Gaps().Split(Asides().Replace(Finder.Plain(text), " ")).Select(w => w.Trim('.', '\'', '"', '!')).Where(w => w != "").ToArray();

    /// <summary>
    /// Do nome inteiro ao mais enxuto, ja compactados: "Adobe Photoshop 2027 (Beta)" passa por "adobephotoshop" e "photoshop".
    /// O nome inteiro vem antes, entao "Fallout 4" so vira "fallout" se nao houver um icone para ele.
    /// </summary>
    public static IEnumerable<string> Variants(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) yield break;
        yield return Compact(text);
        var words = Words(text);
        for (var end = words.Length; end > 0; end--)
        {
            yield return Compact(string.Concat(words[..end]));
            if (end > 1 && Makers.Contains(words[0])) yield return Compact(string.Concat(words[1..end]));
            if (!Noise.Contains(words[end - 1]) && !Version().IsMatch(words[end - 1])) yield break;
        }
    }
}
