using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MacBar;

/// <summary>
/// Pack de icones da dock: um PNG por programa em %USERPROFILE%\.macbar\icones, com o nome dele. IconMatch liga cada programa ao seu.
/// </summary>
public static class IconPack
{
    public static readonly string Folder = Path.Combine(PinStore.Folder, "icones");

    /// <summary>Um icone foi trocado, posto ou tirado da pasta.</summary>
    public static event Action? Changed;
    static FileSystemWatcher? _watcher;

    static Dictionary<string, string>? _exact, _like;

    static Dictionary<string, string> Exacts => _exact ??= Index(n => n);
    static Dictionary<string, string> Likes => _like ??= Index(IconNames.Compact);

    static Dictionary<string, string> Index(Func<string, string> by)
    {
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(Folder)) return index;
        foreach (var name in Directory.EnumerateFiles(Folder, "*.png").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.OrdinalIgnoreCase)) index.TryAdd(by(name), name);
        return index;
    }

    /// <summary>Todos os icones da pasta, em ordem alfabetica.</summary>
    public static IReadOnlyCollection<string> Names => Exacts.Values;

    /// <summary>O icone com este nome, sem diferenciar maiusculas.</summary>
    public static string? Exact(string name) => Exacts.GetValueOrDefault(name.Trim());

    /// <summary>O icone cujo nome, compactado, e este.</summary>
    public static string? Like(string compact) => Likes.GetValueOrDefault(compact);

    public static ImageSource? Load(string icon, int size = 288) => LoadFile(Path.Combine(Folder, icon + ".png"), size);

    static void Reindex()
    {
        _exact = _like = null;
        IconMatch.Forget();
    }

    public static ImageSource? LoadFile(string file, int size = 288)
    {
        try
        {
            var image = new BitmapImage();
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = size;
                image.StreamSource = stream;
                image.EndInit();
            }
            return Trim(new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException) { return null; }
    }

    /// <summary>
    /// Os icones do Mac tem uma folga em volta. Corta parte dela para o desenho ocupar 89% do espaco, como o botao Iniciar;
    /// o que sobra e o lugar da sombra.
    /// </summary>
    static BitmapSource Trim(BitmapSource image)
    {
        int w = image.PixelWidth, h = image.PixelHeight, left = w, top = h, right = -1, bottom = -1;
        var pixels = new byte[w * h * 4];
        image.CopyPixels(pixels, w * 4, 0);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (pixels[(y * w + x) * 4 + 3] < 200) continue; // transparente ou sombra
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = y;
            }
        var side = (int)Math.Round(Math.Max(right - left, bottom - top) / 0.89);
        if (right < 0 || side >= Math.Min(w, h)) return Flat(image);
        var cropped = new CroppedBitmap(image, new Int32Rect(
            Math.Clamp((left + right - side) / 2, 0, w - side), Math.Clamp((top + bottom - side) / 2, 0, h - side), side, side));
        return Flat(cropped);
    }

    /// <summary>So os pixels: um recorte ou uma reducao do WPF continua segurando a imagem inteira de onde saiu.</summary>
    internal static BitmapSource Flat(BitmapSource image)
    {
        var source = image.Format == PixelFormats.Pbgra32 ? image : new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
        int width = source.PixelWidth, height = source.PixelHeight, size = width * height * 4;
        var pixels = Marshal.AllocHGlobal(size);
        try
        {
            source.CopyPixels(new Int32Rect(0, 0, width, height), pixels, size, width * 4);
            var flat = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, size, width * 4);
            flat.Freeze();
            return flat;
        }
        finally { Marshal.FreeHGlobal(pixels); }
    }

    /// <summary>Reduz para caber no tamanho, sem guardar a imagem maior.</summary>
    internal static ImageSource? Fit(ImageSource? source, int size)
    {
        if (source is not BitmapSource image || image.PixelWidth <= size) return source;
        var scale = (double)size / image.PixelWidth;
        return Flat(new TransformedBitmap(image, new ScaleTransform(scale, scale)));
    }

    /// <summary>Avisa quando a pasta muda, para um icone exportado de novo aparecer na hora.</summary>
    public static void Watch()
    {
        if (_watcher is not null) return;
        Directory.CreateDirectory(Folder);
        var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; // espera a copia terminar
        settle.Tick += (_, _) => { settle.Stop(); Reindex(); Changed?.Invoke(); };
        void Touch() => settle.Dispatcher.BeginInvoke(() => { settle.Stop(); settle.Start(); });
        _watcher = new FileSystemWatcher(Folder, "*.png");
        _watcher.Changed += (_, _) => Touch();
        _watcher.Created += (_, _) => Touch();
        _watcher.Deleted += (_, _) => Touch();
        _watcher.Renamed += (_, _) => Touch();
        _watcher.EnableRaisingEvents = true;
    }
}
