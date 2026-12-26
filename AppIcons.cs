using System.Collections.Concurrent;
using System.Windows.Controls;
using System.Windows.Media;

namespace MacBar;

/// <summary>Icones pequenos para listas grandes: carregados fora da thread da tela e guardados.</summary>
public static class AppIcons
{
    const int Size = 128;
    static readonly ConcurrentDictionary<(string, bool, string), Task<ImageSource?>> Cache = new();

    static AppIcons()
    {
        IconPack.Changed += Cache.Clear;
        IconChoices.Changed += Cache.Clear;
    }

    public static async void Show(Image image, string key, string name) =>
        image.Source = await Get(key, name);

    public static Task<ImageSource?> Get(string key, string name) =>
        Cache.GetOrAdd((key, Settings.Current.IconPack, FileManager.Behind(key, "").Key), _ => Task.Run(() => IconPack.Fit(DockItem.IconFor(key, name, Size), Size)));
}
