using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace MacBar;

/// <summary>
/// Os ajustes em um arquivo so, para levar a outro computador. Os caminhos dentro da pasta do usuario viram uma marca, que
/// la vira a pasta de quem importou. As buscas recentes ficam de fora: contam o que a pessoa fez, nao como ela gosta do MacBar.
/// </summary>
public static class Backup
{
    public const string Extension = ".macbar";
    const string Home = "%USERPROFILE%", IconsFolder = "proprios/";
    const long MostBytes = 40 << 20;
    static readonly string[] Lists = ["dock.json", "inicio.json"], Names = ["settings.json", .. Lists, "pastas.json", "icones.json", "idioma.txt"];

    public sealed record Package(Dictionary<string, byte[]> Files, int Missing);

    static readonly string Profile = Escaped(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    static string Escaped(string path) => path.Replace(@"\", @"\\");

    public static void Export(string file)
    {
        Settings.Current.Flush();
        var tmp = file + ".tmp";
        using (var zip = new ZipArchive(File.Create(tmp), ZipArchiveMode.Create))
        {
            foreach (var name in Names)
            {
                var path = Path.Combine(PinStore.Folder, name);
                if (name == "settings.json") Write(zip, name, Settings.Current.Export()); // pode nunca ter sido gravado
                else if (name == "idioma.txt") Write(zip, name, Lang.Code);
                else if (File.Exists(path)) Write(zip, name, File.ReadAllText(path).Replace(Profile, Home, StringComparison.OrdinalIgnoreCase));
            }
            var icons = Path.Combine(PinStore.Folder, IconsFolder);
            if (Directory.Exists(icons))
                foreach (var icon in Directory.GetFiles(icons, "*.png")) zip.CreateEntryFromFile(icon, IconsFolder + Path.GetFileName(icon));
        }
        File.Move(tmp, file, true);
    }

    static void Write(ZipArchive zip, string name, string text)
    {
        using var stream = zip.CreateEntry(name).Open();
        stream.Write(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>
    /// Confere tudo antes de trocar qualquer coisa. So passam os nomes conhecidos, e so os programas e pastas que existem aqui.
    /// Lanca uma excecao de IsExpected se nao for um arquivo nosso.
    /// </summary>
    public static Package Read(string file)
    {
        var files = new Dictionary<string, byte[]>();
        long total = 0;
        using (var zip = ZipFile.OpenRead(file))
            foreach (var entry in zip.Entries)
            {
                if (!Names.Contains(entry.FullName) && !IsIcon(entry.FullName)) continue;
                // O tamanho escrito no arquivo pode mentir: conta o que sai de verdade.
                using var stream = entry.Open();
                using var bytes = new MemoryStream();
                var buffer = new byte[81920];
                for (int n; (n = stream.Read(buffer)) > 0;)
                {
                    if ((total += n) > MostBytes) throw new InvalidDataException(Tr("O arquivo é grande demais"));
                    bytes.Write(buffer, 0, n);
                }
                files[entry.FullName] = bytes.ToArray();
            }
        if (!files.TryGetValue("settings.json", out var settings)) throw new InvalidDataException(Tr("Este arquivo não é de ajustes do MacBar"));
        Settings.Check(Encoding.UTF8.GetString(settings));
        var missing = 0;
        foreach (var name in Lists)
        {
            if (!files.ContainsKey(name)) continue;
            var pins = Parse<List<Pin>>(files, name).Where(p => !string.IsNullOrEmpty(p?.Key)).ToList();
            var here = pins.Where(p => IsHere(p.Key)).ToList();
            if (name == "dock.json") missing = pins.Count - here.Count;
            files[name] = JsonSerializer.SerializeToUtf8Bytes(here, Options);
        }
        if (files.ContainsKey("pastas.json"))
            files["pastas.json"] = JsonSerializer.SerializeToUtf8Bytes(Parse<List<DockFolder>>(files, "pastas.json").Where(f => IsLocal(f?.Path) && Directory.Exists(f!.Path)).ToList(), Options);
        if (files.ContainsKey("icones.json")) Parse<List<IconChoice>>(files, "icones.json");
        if (files.TryGetValue("idioma.txt", out var code) && !Lang.All.Any(l => l.Code == Encoding.UTF8.GetString(code).Trim())) files.Remove("idioma.txt");
        return new(files, missing);
    }

    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    static T Parse<T>(Dictionary<string, byte[]> files, string name)
    {
        var text = Encoding.UTF8.GetString(files[name]).Replace(Home, Profile);
        files[name] = Encoding.UTF8.GetBytes(text);
        return JsonSerializer.Deserialize<T>(text, Options) ?? throw new InvalidDataException(name);
    }

    /// <summary>Um caminho de rede faria este computador se apresentar a outro so de conferir.</summary>
    static bool IsLocal(string? path) => path is { Length: > 3 } && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\' && !path.Contains('"');

    static bool IsHere(string key) => !key.Contains('"') && (key.Contains(@":\") ? IsLocal(key) && File.Exists(DockItem.FileOf(key)) : !key.Contains('\\') && !key.Contains('/') && ShellApi.DisplayName(@"shell:AppsFolder\" + key) is not null);

    static bool IsIcon(string name) => name.StartsWith(IconsFolder) && name.EndsWith(".png") && name[IconsFolder.Length..^4] is { Length: 24 } id && id.All(char.IsAsciiHexDigit);

    /// <summary>Os de agora vao para uma pasta ao lado, e entram os do arquivo. O MacBar precisa reabrir em seguida.</summary>
    public static void Apply(Package package)
    {
        Settings.Current.Flush();
        var old = Path.Combine(PinStore.Folder, "antes-de-importar");
        if (Directory.Exists(old)) Directory.Delete(old, true);
        Directory.CreateDirectory(Path.Combine(old, IconsFolder));
        foreach (var name in Names)
        {
            var path = Path.Combine(PinStore.Folder, name);
            if (File.Exists(path)) File.Copy(path, Path.Combine(old, name));
        }
        var icons = Path.Combine(PinStore.Folder, IconsFolder);
        Directory.CreateDirectory(icons);
        foreach (var icon in Directory.GetFiles(icons, "*.png")) File.Move(icon, Path.Combine(old, IconsFolder, Path.GetFileName(icon)));
        foreach (var (name, bytes) in package.Files) File.WriteAllBytes(Path.Combine(PinStore.Folder, name), bytes);
        // O que o arquivo nao tem volta ao padrao, em vez de misturar com o que havia aqui. O dock.json fica: sem ele a dock seria refeita.
        foreach (var name in Names.Except(package.Files.Keys).Where(n => n is not ("dock.json" or "idioma.txt"))) File.Delete(Path.Combine(PinStore.Folder, name));
    }

    public static bool IsExpected(Exception e) => e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or NotSupportedException;

    // ---- Janelas ----

    public static void AskExport(System.Windows.Window owner)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "MacBar" + Extension, DefaultExt = Extension, Filter = $"MacBar|*{Extension}", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if (dialog.ShowDialog(owner) != true) return;
        try { Export(dialog.FileName); }
        catch (Exception e) when (IsExpected(e)) { System.Windows.MessageBox.Show(owner, Tr("Não deu para salvar: {0}", e.Message), "MacBar"); }
    }

    public static void AskImport(System.Windows.Window owner)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = $"MacBar|*{Extension}", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if (dialog.ShowDialog(owner) != true) return;
        try
        {
            var package = Read(dialog.FileName);
            var text = Tr("Trocar os ajustes, a dock e o iniciar pelos do arquivo? O MacBar vai reabrir.");
            if (package.Missing > 0) text += "\n\n" + Tr("Programas da dock que não estão neste computador e ficam de fora: {0}", package.Missing);
            if (System.Windows.MessageBox.Show(owner, text, "MacBar", System.Windows.MessageBoxButton.OKCancel) != System.Windows.MessageBoxResult.OK) return;
            Apply(package);
        }
        catch (Exception e) when (IsExpected(e))
        {
            System.Windows.MessageBox.Show(owner, Tr("Não deu para importar: {0}", e.Message), "MacBar");
            return;
        }
        Updater.Restart("--settings");
    }
}
