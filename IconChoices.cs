using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace MacBar;

public enum IconSource { Auto, Pack, Image, Original }

/// <param name="Icon">Nome do icone do pack; vazio e o icone original do programa.</param>
public record IconChoice(string Key, string Name, string Icon);

/// <summary>O icone escolhido para cada programa. Vale mais que o reconhecimento e aparece na dock, no iniciar e na busca.</summary>
public static class IconChoices
{
    static readonly string FilePath = Path.Combine(PinStore.Folder, "icones.json");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly object Gate = new();
    static Dictionary<string, IconChoice>? _all;

    public static event Action? Changed;

    static Dictionary<string, IconChoice> All
    {
        get
        {
            lock (Gate) return _all ??= Load();
        }
    }

    static Dictionary<string, IconChoice> Load()
    {
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<List<IconChoice>>(File.ReadAllText(FilePath)) is { } list)
                return list.DistinctBy(c => c.Key).ToDictionary(c => c.Key);
        }
        catch (JsonException) { File.Copy(FilePath, FilePath + ".invalido", true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return [];
    }

    static IconChoice? Of(string key)
    {
        var same = Facts.SameFor(key);
        lock (Gate) return All.GetValueOrDefault(same);
    }

    /// <summary>De onde vem o icone de um programa e, se for do pack, qual e.</summary>
    public static (IconSource Source, string? Icon) Look(string key, string? name)
    {
        if (OwnIcons.Has(key)) return (IconSource.Image, null);
        if (Of(key) is { } choice)
        {
            if (choice.Icon == "") return (IconSource.Original, null);
            if (IconPack.Exact(choice.Icon) is { } icon) return (IconSource.Pack, icon); // apagado da pasta: volta ao automatico
        }
        if (!Settings.Current.IconPack) return (IconSource.Auto, null);
        var (owner, title) = FileManager.Behind(key, name);
        return (IconSource.Auto, IconMatch.Find(owner, title));
    }

    /// <summary>null se for para usar o icone do proprio programa.</summary>
    public static ImageSource? For(string key, string? name) => Look(key, name) switch
    {
        (IconSource.Image, _) => OwnIcons.For(key),
        (_, { } icon) => IconPack.Load(icon),
        _ => null
    };

    public static void UsePack(string key, string name, string icon) => Store(key, new(Facts.SameFor(key), name, icon));
    public static void UseOriginal(string key, string name) => Store(key, new(Facts.SameFor(key), name, ""));
    public static void UseAuto(string key) => Store(key, null);

    /// <summary>Lanca uma excecao de OwnIcons.IsExpected se a imagem nao servir.</summary>
    public static void UseImage(string key, string file)
    {
        OwnIcons.Set(key, file);
        Put(Facts.SameFor(key), null);
        Changed?.Invoke();
    }

    static void Store(string key, IconChoice? choice)
    {
        OwnIcons.Clear(key);
        Put(Facts.SameFor(key), choice);
        Changed?.Invoke();
    }

    static void Put(string same, IconChoice? choice)
    {
        lock (Gate)
        {
            if (choice is not null) All[same] = choice;
            else if (!All.Remove(same)) return;
            Directory.CreateDirectory(PinStore.Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(All.Values.OrderBy(c => c.Name), Options));
            File.Move(tmp, FilePath, true);
        }
    }
}
