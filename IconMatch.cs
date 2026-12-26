using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace MacBar;

/// <summary>Descobre qual icone do pack e o de um programa, juntando o que o Windows sabe dele.</summary>
public static partial class IconMatch
{
    static readonly ConcurrentDictionary<(string, string?), string?> Found = new();

    public static void Forget() => Found.Clear();

    /// <summary>O nome do icone, ou null se nada for seguro. Palpites ficam em Suggest.</summary>
    public static string? Find(string key, string? name) => Found.GetOrAdd((key, name), _ => Search(key, name));

    static string? Search(string key, string? name)
    {
        if (name is not null && IconPack.Exact(name) is { } same) return same;
        var app = Facts.Of(key);
        if (KnownIcons.For(app.Id) is { } known && IconPack.Exact(known) is { } listed) return listed;
        if (app.Exe.EndsWith(@"\Microsoft Visual Studio\Installer\setup.exe", StringComparison.OrdinalIgnoreCase)) return IconPack.Exact("Visual Studio Installer");
        return First(name) ?? First(app.Game) ?? (IsSetup().IsMatch(app.Id) ? null : First(app.Product) ?? First(app.Description) ?? ByFile(app)) ?? BeforeDash(name);
    }

    static string? First(string? text) => IconNames.Variants(text).Where(v => v.Length > 1).Select(IconPack.Like).FirstOrDefault(i => i is not null);

    /// <summary>"Claude - Conta 2" e o Claude.</summary>
    static string? BeforeDash(string? name) => name?.IndexOf(" - ") is int cut and > 0 ? First(name[..cut]) : null;

    /// <summary>O nome do arquivo sozinho engana ("render.exe", "files.exe"): precisa aparecer tambem na pasta ou nos dados do programa.</summary>
    static string? ByFile(Facts app)
    {
        var around = IconNames.Compact($"{Path.GetDirectoryName(app.Exe)} {app.Product} {app.Description} {app.Company}");
        foreach (var v in IconNames.Variants(app.Id).Concat(IconNames.Variants(IconNames.Unhump(app.Id))))
            if (v.Length > 2 && (app.Exe == "" || around.Contains(v)) && IconPack.Like(v) is { } icon) return icon;
        return null;
    }

    [GeneratedRegex("^(unins|uninst|setup|install|update|crash)", RegexOptions.IgnoreCase)] private static partial Regex IsSetup();

    /// <summary>Icones parecidos, os melhores primeiro, para a pessoa escolher.</summary>
    public static List<string> Suggest(string key, string? name, int count)
    {
        var app = Facts.Of(key);
        var words = new[] { name, app.Game, app.Product, app.Description, KnownIcons.For(app.Id), IconNames.Unhump(app.Id) }
            .Where(t => t is not null).SelectMany(t => IconNames.Words(t!)).Where(w => w.Length > 1).ToHashSet();
        var whole = IconNames.Compact(name ?? "");
        double Score(string icon)
        {
            var parts = IconNames.Words(icon);
            var hits = parts.Where(words.Contains).Sum(p => p.Length);
            var close = whole.Length > 3 && IconNames.Compact(icon) is { Length: > 3 } c && (whole.StartsWith(c) || c.StartsWith(whole)) ? 6 : 0;
            return hits + close == 0 ? 0 : hits + close + 4.0 * hits / Math.Max(1, parts.Sum(p => p.Length));
        }
        var best = IconPack.Names.Select(n => (Name: n, Score: Score(n))).Where(n => n.Score >= 5).OrderByDescending(n => n.Score).ThenBy(n => n.Name.Length).Select(n => n.Name);
        return new[] { Find(key, name) }.OfType<string>().Concat(best).Distinct().Take(count).ToList();
    }
}

/// <summary>O que se sabe de um programa pelo identificador dele. Exe e vazio nos apps da Store.</summary>
public sealed partial record Facts(string Id, string Exe, string? Game, string? Product, string? Description, string? Company)
{
    static readonly ConcurrentDictionary<string, Facts> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Facts Of(string key) => Cache.GetOrAdd(key, Read);

    static Facts Read(string key)
    {
        var exe = PathOf(key);
        if (exe == "") return new(PackageOf(key), "", null, null, null, null);
        FileVersionInfo? info = null;
        try { var file = DockItem.FileOf(exe); if (File.Exists(file)) info = FileVersionInfo.GetVersionInfo(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var game = GameFolder().Match(exe);
        return new(Path.GetFileNameWithoutExtension(exe), exe, game.Success ? game.Groups[1].Value : null, info?.ProductName, info?.FileDescription, info?.CompanyName);
    }

    /// <summary>O executavel de um programa, tambem quando ele vem pelo identificador da lista do Windows.</summary>
    static string PathOf(string key)
    {
        if (key.Contains(@":\")) return key;
        if (key.Contains('!') || key.Contains("_crx_") || key.StartsWith("macbar:")) return "";
        var (target, args) = ShellApi.LinkOf(@"shell:AppsFolder\" + key);
        return Path.GetExtension(target).ToLowerInvariant() is ".exe" or ".msc" && File.Exists(target) && IsPlain(target, args) ? PinStore.Unwrap(target, args) : "";
    }

    /// <summary>
    /// O atalho abre o proprio programa? Opcoes simples nao mudam nada (o Chrome vem com --source-shortcut-location), mas com outros
    /// argumentos e outra coisa: "Prompt do Node.js" e o cmd, e uma segunda conta do mesmo programa pode ter outro icone.
    /// </summary>
    static bool IsPlain(string target, string args) =>
        SimpleOptions().IsMatch(args) || args.Contains("--processStart") || args.Trim().Trim('"').StartsWith(Path.GetDirectoryName(target) + @"\", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^\s*([-/]+[\w-]+(=[\w-]+)?\s*)*$")] private static partial Regex SimpleOptions();

    /// <summary>
    /// O identificador do programa que um arquivo abre, o mesmo da dock, ou null se ele nao for um programa nem um atalho.
    /// Um atalho que nao da em um programa sozinho (site, jogo da Steam, argumentos proprios) responde por si.
    /// </summary>
    public static string? KeyOf(string file)
    {
        var kind = Path.GetExtension(file).ToLowerInvariant();
        if (kind == ".exe") return DockItem.NormalizePath(file);
        if (kind is not (".lnk" or ".url" or ".appref-ms")) return null;
        if (kind != ".lnk") return file;
        var (target, args) = ShellApi.LinkOf(file);
        return Path.GetExtension(target).Equals(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(target) && IsPlain(target, args) ? PinStore.Unwrap(target, args) : file;
    }

    /// <summary>nome_assinatura!App vira nome.</summary>
    static string PackageOf(string key)
    {
        var bang = key.IndexOf('!');
        if (bang < 0) return key; // app instalado pelo navegador
        var family = key[..bang];
        var cut = family.LastIndexOf('_');
        return cut > 0 ? family[..cut] : family;
    }

    /// <summary>O executavel dos jogos muda de nome entre versoes; a pasta de instalacao nao.</summary>
    [GeneratedRegex(@"\\(?:steamapps\\common|XboxGames|Epic Games|GOG Games|GOG Galaxy\\Games|EA Games|Ubisoft Game Launcher\\games|Riot Games|Games|Jogos)\\([^\\]+)\\", RegexOptions.IgnoreCase)]
    private static partial Regex GameFolder();

    [GeneratedRegex(@"\\v?\d+(\.\d+)+(?=\\)|[ \-_]?v?\d+(\.\d+)+(?=\\)|[ \-_]?\b20\d\d\b(?=[^\\]*\\)", RegexOptions.IgnoreCase)] private static partial Regex Releases();

    /// <summary>
    /// O mesmo programa por qualquer caminho: a dock conhece o executavel, o iniciar conhece o identificador, e a pasta de alguns
    /// muda a cada atualizacao (Google Drive, Blender, Photoshop).
    /// </summary>
    public static string SameFor(string key) => (Of(key).Exe is { Length: > 0 } exe ? Releases().Replace(exe, "") : key).ToLowerInvariant();
}
