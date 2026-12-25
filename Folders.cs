using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MacBar;

public enum StackView { Auto, Fan, Grid }
public enum StackSort { Recent, Name }

public sealed record DockFolder(string Path, StackView View = StackView.Auto, StackSort Sort = StackSort.Recent);

/// <summary>As pastas fixadas na dock, em %USERPROFILE%\.macbar\pastas.json.</summary>
public static class Folders
{
    static readonly string FilePath = Path.Combine(PinStore.Folder, "pastas.json");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new JsonStringEnumConverter() } };

    public static List<DockFolder> All { get; } = Load();
    public static event Action? Changed;

    static List<DockFolder> Load()
    {
        if (!File.Exists(FilePath)) return [];
        try { return [.. (JsonSerializer.Deserialize<List<DockFolder>>(File.ReadAllText(FilePath), Options) ?? []).Where(f => !string.IsNullOrEmpty(f?.Path))]; }
        catch (Exception e) when (e is JsonException or IOException) { return []; }
    }

    static void Save()
    {
        Directory.CreateDirectory(PinStore.Folder);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(All, Options));
        File.Move(tmp, FilePath, true);
        Changed?.Invoke();
    }

    static bool Same(DockFolder f, string path) => f.Path.Equals(path, StringComparison.OrdinalIgnoreCase);

    public static DockFolder Find(string path) => All.Find(f => Same(f, path)) ?? new(path);

    public static void Add(string path)
    {
        path = Path.TrimEndingDirectorySeparator(path);
        if (All.Exists(f => Same(f, path))) return;
        All.Add(new(path));
        Save();
    }

    public static void Remove(string path)
    {
        if (All.RemoveAll(f => Same(f, path)) > 0) Save();
    }

    public static void Update(DockFolder folder)
    {
        var i = All.FindIndex(f => Same(f, folder.Path));
        if (i < 0) return;
        All[i] = folder;
        Save();
    }

    /// <summary>Pergunta qual pasta.</summary>
    public static void Choose()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Tr("Escolha uma pasta para a dock"), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
        if (dialog.ShowDialog() == true) Add(dialog.FolderName);
    }
}
