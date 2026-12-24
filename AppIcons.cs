using System.Collections.Concurrent;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacBar;

/// <summary>Icones pequenos para listas grandes: carregados fora da thread da tela e guardados.</summary>
public static class AppIcons
{
    const int Size = 128;
    static readonly ConcurrentDictionary<(string, bool), Task<ImageSource?>> Cache = new();

    static AppIcons()
    {
        IconPack.Changed += Cache.Clear;
        IconChoices.Changed += Cache.Clear;
    }

    public static async void Show(Image image, string key, string name) =>
        image.Source = await Get(key, name);

    public static Task<ImageSource?> Get(string key, string name) =>
        Cache.GetOrAdd((key, Settings.Current.IconPack), _ => Task.Run(() => Small(DockItem.IconFor(key, name, Size))));

    /// <summary>Os icones do pack tem quase 300 px; duzentos deles ocupariam memoria demais.</summary>
    static ImageSource? Small(ImageSource? source)
    {
        if (source is not BitmapSource image || image.PixelWidth <= Size) return source;
        var scale = (double)Size / image.PixelWidth;
        var small = new CachedBitmap(new TransformedBitmap(image, new ScaleTransform(scale, scale)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        small.Freeze();
        return small;
    }
}
