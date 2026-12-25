using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.CSharp.RuntimeBinder;

namespace MacBar;

public enum HitKind { Answer, Timer, App, Setting, File, Web }

/// <param name="Key">O que abrir: identificador do programa, caminho, endereco ou, em uma conta, o resultado.</param>
public record Hit(HitKind Kind, string Key, string Name, string Detail);

public record Recent(HitKind Kind, string Key, string Name, string Detail, DateTimeOffset When)
{
    [JsonIgnore] public Hit Hit => new(Kind, Key, Name, Detail);
}

/// <summary>Onde a busca procura. Tudo local: so a linha "Buscar na web" sai do PC, e so quando escolhida.</summary>
public static class Finder
{
    static readonly (string Page, string Name, string Words)[] Pages =
    [
        ("display", Tr("Tela"), Tr("monitor resolucao escala brilho hdr")), ("nightlight", Tr("Luz noturna"), Tr("tela azul")), ("sound", Tr("Som"), Tr("audio volume microfone")),
        ("apps-volume", Tr("Mixer de volume"), Tr("som audio")), ("notifications", Tr("Notificações"), Tr("avisos nao perturbe")), ("powersleep", Tr("Energia e suspensão"), Tr("bateria economia")),
        ("storagesense", Tr("Armazenamento"), Tr("disco espaco limpar")), ("multitasking", Tr("Multitarefas"), Tr("janelas ajustar")), ("clipboard", Tr("Área de transferência"), Tr("copiar colar")),
        ("about", Tr("Sobre este PC"), Tr("sistema versao nome processador memoria")), ("bluetooth", Tr("Bluetooth"), Tr("dispositivos fone")), ("printers", Tr("Impressoras e scanners"), ""),
        ("mousetouchpad", Tr("Mouse"), Tr("ponteiro cursor")), ("typing", Tr("Digitação"), Tr("teclado")), ("network-wifi", "Wi-Fi", Tr("rede internet")), ("network", Tr("Rede e internet"), Tr("ethernet")),
        ("network-vpn", "VPN", Tr("rede")), ("network-mobilehotspot", Tr("Hotspot móvel"), Tr("compartilhar internet")), ("network-proxy", "Proxy", Tr("rede")),
        ("personalization-background", Tr("Tela de fundo"), Tr("papel de parede wallpaper")), ("colors", Tr("Cores"), Tr("tema escuro claro modo")), ("themes", Tr("Temas"), ""),
        ("lockscreen", Tr("Tela de bloqueio"), ""), ("fonts", Tr("Fontes"), Tr("letras")), ("appsfeatures", Tr("Aplicativos instalados"), Tr("desinstalar remover programas")),
        ("defaultapps", Tr("Aplicativos padrão"), Tr("navegador")), ("startupapps", Tr("Aplicativos de inicialização"), Tr("iniciar")), ("yourinfo", Tr("Suas informações"), Tr("conta foto")),
        ("signinoptions", Tr("Opções de entrada"), Tr("senha pin digital")), ("dateandtime", Tr("Data e hora"), Tr("relogio fuso")), ("regionlanguage", Tr("Idioma e região"), Tr("teclado portugues")),
        ("gaming-gamemode", Tr("Modo de jogo"), Tr("games")), ("easeofaccess", Tr("Acessibilidade"), ""), ("privacy", Tr("Privacidade e segurança"), Tr("permissoes")),
        ("windowsdefender", Tr("Segurança do Windows"), Tr("antivirus firewall")), ("windowsupdate", "Windows Update", Tr("atualizar atualizacao")), ("recovery", Tr("Recuperação"), Tr("restaurar formatar"))
    ];
    static readonly string RecentPath = Path.Combine(PinStore.Folder, "buscas.json");
    static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };
    static List<(Hit Hit, string Plain)> _apps = [];
    static List<Recent>? _recent;

    // ---- Recentes ----

    public static List<Recent> Recents => _recent ??= LoadRecents();

    static List<Recent> LoadRecents()
    {
        try { return File.Exists(RecentPath) ? (JsonSerializer.Deserialize<List<Recent>>(File.ReadAllText(RecentPath), Options) ?? []).Select(InLanguage).ToList() : []; }
        catch (Exception e) when (e is JsonException or IOException) { return []; }
    }

    /// <summary>O nome e o detalhe foram gravados na lingua da epoca.</summary>
    static Recent InLanguage(Recent r) => r.Kind switch
    {
        HitKind.App => r with { Detail = Tr("Aplicativo") },
        HitKind.Setting => r with { Name = Pages.FirstOrDefault(p => p.Page == r.Key).Name ?? r.Name, Detail = Tr("Ajustes do Windows") },
        _ => r
    };

    static void Remember(Hit hit)
    {
        Recents.RemoveAll(r => r.Key == hit.Key);
        Recents.Insert(0, new(hit.Kind, hit.Key, hit.Name, hit.Detail, DateTimeOffset.Now));
        if (Recents.Count > 10) Recents.RemoveRange(10, Recents.Count - 10);
        SaveRecents();
    }

    public static void ForgetRecents()
    {
        Recents.Clear();
        SaveRecents();
    }

    static void SaveRecents()
    {
        try
        {
            Directory.CreateDirectory(PinStore.Folder);
            File.WriteAllText(RecentPath, JsonSerializer.Serialize(Recents, Options));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static void Open(Hit hit)
    {
        if (hit.Kind is not (HitKind.Answer or HitKind.Timer or HitKind.Web)) Remember(hit);
        switch (hit.Kind)
        {
            case HitKind.App: new DockItem(hit.Key, hit.Name).Launch(); break;
            case HitKind.Timer: Countdown.Run(hit.Key); break;
            case HitKind.Setting: Ui.Run("ms-settings:" + hit.Key); break;
            case HitKind.File or HitKind.Web: Ui.Run(hit.Key); break;
            case HitKind.Answer:
                try { System.Windows.Clipboard.SetText(hit.Key); }
                catch (COMException) { } // outro programa segurava a area de transferencia
                break;
        }
    }

    // ---- Programas ----

    /// <summary>Le os programas do menu Iniciar. Leva uns 0,3 s, entao roda a parte.</summary>
    public static async Task LoadApps() => _apps = await OnShellThread(ReadApps, _apps);

    static Task<T> OnShellThread<T>(Func<T> read, T fallback)
    {
        var done = new TaskCompletionSource<T>();
        var thread = new Thread(() =>
        {
            var result = fallback;
            try { result = read(); }
            catch (Exception e) when (e is COMException or RuntimeBinderException or InvalidCastException or IOException or UnauthorizedAccessException) { }
            done.SetResult(result);
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); // o Explorer exige
        thread.Start();
        return done.Task;
    }

    /// <summary>Em ordem alfabetica, sem os desinstaladores.</summary>
    public static List<Hit> Apps => _apps.Where(a => !IsUninstaller(a.Plain)).Select(a => a.Hit).OrderBy(a => a.Name, StringComparer.Create(Lang.Culture, true)).ToList();

    /// <summary>A letra do grupo em uma lista de A a Z; numeros e simbolos ficam juntos.</summary>
    public static string Letter(string name) => Plain(name) is { Length: > 0 } p && char.IsLetter(p[0]) ? char.ToUpperInvariant(p[0]).ToString() : "#";

    static bool IsUninstaller(string plain) => Uninstallers.Any(plain.Contains);
    static readonly string[] Uninstallers = ["uninstall", "desinstal", "deinstal", "卸载", "アンインストール", "удалить", "удаление"];

    /// <summary>O executavel por tras de um item da lista do Windows. File e false para apps da Store, que nao tem um.</summary>
    public static (string Key, bool File) TargetOf(string key)
    {
        if (File.Exists(key)) return (key, true);
        if (key.Contains('!') || Type.GetTypeFromProgID("Shell.Application") is not { } type) return (key, false);
        try
        {
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic? item = shell.NameSpace("shell:AppsFolder").ParseName(key);
            string? target = item?.ExtendedProperty("System.Link.TargetParsingPath") as string, args = item?.ExtendedProperty("System.Link.Arguments") as string;
            if (key.Contains("_crx_") || !File.Exists(target)) return (key, false); // site instalado pelo navegador
            return (PinStore.Unwrap(target, args ?? ""), true);
        }
        catch (Exception e) when (e is COMException or RuntimeBinderException) { return (key, false); }
    }

    /// <summary>Os ultimos arquivos abertos, pelos atalhos que o Windows guarda. Pastas ficam de fora.</summary>
    public static Task<List<Hit>> RecentFiles(int count) => OnShellThread(() =>
    {
        var hits = new List<Hit>();
        var folder = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent));
        if (!folder.Exists || Type.GetTypeFromProgID("WScript.Shell") is not { } type) return hits;
        dynamic shell = Activator.CreateInstance(type)!;
        foreach (var link in folder.GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTimeUtc).Take(40))
        {
            string path = shell.CreateShortcut(link.FullName).TargetPath;
            if (path.StartsWith(@"\\") || !File.Exists(path) || hits.Any(h => h.Key.Equals(path, StringComparison.OrdinalIgnoreCase))) continue; // a rede pode demorar
            hits.Add(new(HitKind.File, path, Path.GetFileName(path), Folder(path)));
            if (hits.Count == count) break;
        }
        return hits;
    }, []);

    static List<(Hit, string)> ReadApps()
    {
        var list = new List<(Hit, string)>();
        if (Type.GetTypeFromProgID("Shell.Application") is not { } type) return list;
        dynamic shell = Activator.CreateInstance(type)!;
        dynamic items = shell.NameSpace("shell:AppsFolder").Items();
        int count = items.Count;
        for (var i = 0; i < count; i++)
        {
            dynamic item = items.Item(i);
            string? name = item.Name, key = item.Path;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(key) || key.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
            list.Add((new(HitKind.App, key, name, Tr("Aplicativo")), Plain(name)));
        }
        return list;
    }

    // ---- Busca ----

    /// <summary>Contas, programas e ajustes: imediato.</summary>
    public static List<Hit> Quick(string text)
    {
        var query = Plain(text);
        var hits = new List<Hit>();
        if (Calculator.Solve(text) is { } value)
            hits.Add(new(HitKind.Answer, value.ToString("0.##########", Lang.Culture), value.ToString("#,0.##########", Lang.Culture), Tr("Enter copia o resultado")));
        hits.AddRange(Countdown.Hits(text));
        var used = Recents.Select(r => r.Key).ToHashSet();
        hits.AddRange(_apps.Select(a => (a.Hit, Score: Score(a.Plain, query) - (used.Contains(a.Hit.Key) ? 0.5 : 0) + (IsUninstaller(a.Plain) ? 5 : 0)))
            .Where(a => a.Score < 50).OrderBy(a => a.Score).ThenBy(a => a.Hit.Name.Length).Take(6).Select(a => a.Hit));
        if (query.Length > 1)
            hits.AddRange(Pages.Select(p => (Page: p, Score: Math.Min(Score(Plain(p.Name), query), Score(p.Words, query) + 4)))
                .Where(p => p.Score < 50).OrderBy(p => p.Score).Take(3).Select(p => new Hit(HitKind.Setting, p.Page.Page, p.Page.Name, Tr("Ajustes do Windows"))));
        return hits;
    }

    public static Hit Web(string text) => new(HitKind.Web, "https://www.google.com/search?q=" + Uri.EscapeDataString(text), Tr("Buscar “{0}” na web", text), Tr("Abre no navegador"));

    /// <summary>Quanto menor, melhor; 99 e nada a ver.</summary>
    static double Score(string name, string query)
    {
        if (name.StartsWith(query)) return name.Length == query.Length ? 0 : 1;
        var words = name.Split([' ', '-', '.', '_', '(', '+'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Any(w => w.StartsWith(query))) return 2;
        if (query.Length > 1 && string.Concat(words.Select(w => w[0])).StartsWith(query)) return 3; // "vsc" acha Visual Studio Code
        var parts = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 1 && parts.All(p => words.Any(w => w.StartsWith(p)))) return 3.5;
        return query.Length > 2 && name.Contains(query) ? 6 : 99;
    }

    /// <summary>Minusculas e sem acento.</summary>
    public static string Plain(string text)
    {
        var s = new StringBuilder();
        foreach (var c in text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) s.Append(c);
        return s.ToString();
    }

    /// <summary>Arquivos e pastas pelo indice do proprio Windows, os mais novos primeiro. Pode demorar: usar fora da thread da tela.</summary>
    public static List<Hit> Files(string text)
    {
        // So letras e numeros entram na consulta, entao nada digitado muda o sentido dela.
        var words = string.Concat(text.Select(c => char.IsLetterOrDigit(c) ? c : ' ')).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = new List<Hit>();
        if (words.Sum(w => w.Length) < 2 || Type.GetTypeFromProgID("ADODB.Connection") is not { } type) return hits;
        var filter = string.Join(" AND ", words.Select(w => $"CONTAINS(System.FileName, '\"{w}*\"')"));
        dynamic connection = Activator.CreateInstance(type)!;
        try
        {
            connection.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';");
            dynamic rows = connection.Execute($"SELECT TOP 8 System.ItemPathDisplay FROM SystemIndex WHERE SCOPE='file:' AND {filter} ORDER BY System.DateModified DESC");
            while (!(bool)rows.EOF)
            {
                if (rows.Fields[0].Value is string path) hits.Add(new(HitKind.File, path, Path.GetFileName(path), Folder(path)));
                rows.MoveNext();
            }
            connection.Close();
        }
        catch (Exception e) when (e is COMException or RuntimeBinderException or InvalidCastException) { } // indice desligado
        finally { Marshal.FinalReleaseComObject((object)connection); }
        return hits;
    }

    static string Folder(string path)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var folder = Path.GetDirectoryName(path) ?? "";
        return folder.StartsWith(home, StringComparison.OrdinalIgnoreCase) ? "~" + folder[home.Length..] : folder;
    }
}

/// <summary>Contas simples: + - * / ^ ( ) e porcentagem, com virgula ou ponto.</summary>
public sealed class Calculator
{
    readonly string _text;
    int _at;

    Calculator(string text) => _text = text;

    /// <summary>null se o texto nao for uma conta.</summary>
    public static double? Solve(string text)
    {
        var t = text.Replace(" ", "").Replace('×', '*').Replace('÷', '/').TrimEnd('=');
        t = Lang.Culture.NumberFormat.NumberDecimalSeparator == "." ? t.Replace(",", "") : t.Contains(',') ? t.Replace(".", "").Replace(',', '.') : t;
        if (t.Length > 100 || !t.Any(char.IsAsciiDigit) || t.TrimStart('-').IndexOfAny(['+', '-', '*', '/', '^', '%']) < 0) return null;
        if (t.Any(c => !char.IsAsciiDigit(c) && !"+-*/^%().".Contains(c))) return null;
        try
        {
            var c = new Calculator(t);
            var value = c.Sum();
            return c._at == t.Length && double.IsFinite(value) ? value : null;
        }
        catch (FormatException) { return null; }
    }

    char Next => _at < _text.Length ? _text[_at] : '\0';
    bool Take(char c)
    {
        if (Next != c) return false;
        _at++;
        return true;
    }

    double Sum()
    {
        var value = Product();
        while (true)
        {
            if (Take('+')) value += Product();
            else if (Take('-')) value -= Product();
            else return value;
        }
    }

    double Product()
    {
        var value = Signed();
        while (true)
        {
            if (Take('*')) value *= Signed();
            else if (Take('/')) value /= Signed();
            else return value;
        }
    }

    double Signed() => Take('-') ? -Signed() : Take('+') ? Signed() : Power();

    double Power()
    {
        var value = Atom();
        while (Take('%')) value /= 100;
        return Take('^') ? Math.Pow(value, Signed()) : value;
    }

    double Atom()
    {
        if (Take('('))
        {
            var value = Sum();
            return Take(')') ? value : throw new FormatException();
        }
        var start = _at;
        while (char.IsAsciiDigit(Next) || Next == '.') _at++;
        return double.Parse(_text.AsSpan(start, _at - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }
}
