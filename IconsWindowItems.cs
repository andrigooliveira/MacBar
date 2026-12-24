using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace MacBar;

/// <summary>Algo com uma imagem que so e lida quando aparece na tela.</summary>
public abstract class LazyPicture : INotifyPropertyChanged
{
    ImageSource? _picture;
    bool _asked;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Notify(string property) => PropertyChanged?.Invoke(this, new(property));

    public ImageSource? Picture
    {
        get
        {
            if (!_asked) { _asked = true; Load(); }
            return _picture;
        }
    }

    protected abstract Task<ImageSource?> Read();

    async void Load()
    {
        _picture = await Read();
        Notify(nameof(Picture));
    }

    /// <summary>A imagem mudou: le de novo se ja estava na tela.</summary>
    protected void Renew() { if (_asked) Load(); }
}

public sealed class IconCell(string name) : LazyPicture
{
    static readonly SemaphoreSlim Few = new(4); // rolar depressa pede centenas de uma vez
    bool _current;

    public string Name => name;
    public bool IsCurrent { get => _current; set { if (_current != value) { _current = value; Notify(nameof(IsCurrent)); } } }

    protected override async Task<ImageSource?> Read()
    {
        await Few.WaitAsync();
        try { return await Task.Run(() => IconPack.Load(name, 128)); }
        finally { Few.Release(); }
    }
}

public sealed record IconHeading(string Text);
public sealed record IconLine(IconCell[] Cells);

public sealed class AppRow(string key, string name) : LazyPicture
{
    public string Key => key;
    public string Name => name;
    public IconSource Source { get; private set; }
    public string? Icon { get; private set; }

    public string Status => (Source, Icon) switch
    {
        (IconSource.Image, _) => Tr("Imagem escolhida por você"),
        (IconSource.Original, _) => Tr("Ícone original, escolhido por você"),
        (IconSource.Pack, _) => Tr("Escolhido por você: {0}", Icon),
        (_, null) => Settings.Current.IconPack ? Tr("Sem ícone no pack") : Tr("Ícone original"),
        _ => Tr("Automático: {0}", Icon)
    };

    protected override Task<ImageSource?> Read() => AppIcons.Get(key, name);

    /// <summary>Le os dados do programa no disco: usar fora da thread da tela.</summary>
    public AppRow Look()
    {
        (Source, Icon) = IconChoices.Look(key, name);
        return this;
    }

    public void Refresh()
    {
        Look();
        Notify(nameof(Status));
        Renew();
    }

    /// <summary>Ajudas, sites e desinstaladores tambem estao na lista do Windows, mas nao sao programas.</summary>
    public static bool IsApp(Hit hit)
    {
        if (hit.Key.StartsWith("http", StringComparison.OrdinalIgnoreCase) || hit.Key.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return false;
        if (hit.Key.Contains('!') || hit.Key.Contains("_crx_")) return true;
        var target = hit.Key.Contains('\\') ? hit.Key : ShellApi.LinkOf(@"shell:AppsFolder\" + hit.Key).Target;
        return !Directory.Exists(target) && Path.GetExtension(target).ToLowerInvariant() is not (".url" or ".pdf" or ".chm" or ".txt" or ".html" or ".htm" or ".ini" or ".rtf" or ".md");
    }
}

/// <summary>As categorias do catalogo, para navegar pela biblioteca.</summary>
public static class IconCategories
{
    public static readonly (string Name, string[] Icons)[] All = Read();

    static (string, string[])[] Read()
    {
        var file = Application.GetResourceStream(new Uri("pack://application:,,,/icones/categorias.txt"))!;
        using var reader = new StreamReader(file.Stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(l => l.Split('|')).Select(p => (Tr(p[0]), p[1..])).ToArray();
    }
}
