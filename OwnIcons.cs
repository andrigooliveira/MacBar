using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;
using Svg.Skia;

namespace MacBar;

/// <summary>Icones escolhidos para um item da dock. Ficam copiados em .macbar\proprios e valem mais que o pack.</summary>
public static class OwnIcons
{
    static readonly string Folder = Path.Combine(PinStore.Folder, "proprios");
    const int MaxSize = 512;

    static string FileOf(string key) =>
        Path.Combine(Folder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.ToLowerInvariant())))[..24] + ".png");

    public static bool Has(string key) => File.Exists(FileOf(key));

    public static ImageSource? For(string key) => Has(key) ? IconPack.Load(FileOf(key)) : null;

    /// <summary>Copia a imagem, para o original poder mudar de lugar. Lanca uma excecao de IsExpected se nao der.</summary>
    public static void Set(string key, string source)
    {
        if (Path.GetExtension(source).Equals(".svg", StringComparison.OrdinalIgnoreCase)) { SetVector(key, source); return; }
        BitmapSource image;
        using (var stream = File.OpenRead(source))
        {
            // Um .ico traz varios tamanhos: fica com o maior.
            image = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.MaxBy(f => f.PixelWidth)!;
        }
        var scale = (double)MaxSize / Math.Max(image.PixelWidth, image.PixelHeight);
        if (scale < 1) image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        Write(key, encoder.Save);
    }

    /// <summary>Desenha o vetor direto no tamanho maior, para nao perder nitidez.</summary>
    static void SetVector(string key, string source)
    {
        using var svg = new SKSvg();
        if (svg.Load(source) is not { } picture || picture.CullRect is not { Width: > 0, Height: > 0 } area)
            throw new NotSupportedException("O SVG está vazio ou não tem tamanho.");
        var scale = MaxSize / Math.Max(area.Width, area.Height);
        using var bitmap = new SKBitmap(Math.Max(1, (int)Math.Round(area.Width * scale)), Math.Max(1, (int)Math.Round(area.Height * scale)));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(scale);
            canvas.Translate(-area.Left, -area.Top);
            canvas.DrawPicture(picture);
        }
        Write(key, file => bitmap.Encode(file, SKEncodedImageFormat.Png, 100));
    }

    static void Write(string key, Action<Stream> save)
    {
        Directory.CreateDirectory(Folder);
        var tmp = FileOf(key) + ".tmp";
        using (var file = File.Create(tmp)) save(file);
        File.Move(tmp, FileOf(key), true);
    }

    public static void Clear(string key) => File.Delete(FileOf(key));

    public static bool IsExpected(Exception e) =>
        e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or System.Xml.XmlException or ArgumentException or OverflowException or System.Runtime.InteropServices.COMException;
}

public partial class Dock
{
    /// <summary>Opcoes de icone no menu de um item.</summary>
    void AddIconMenu(System.Windows.Controls.ContextMenu menu, DockItem item)
    {
        menu.Add("picture", "Trocar Ícone…", () => ChooseIcon(item));
        if (OwnIcons.Has(item.Key)) menu.Add("restart", "Voltar ao Ícone Padrão", () => ChangeIcon(item, () => OwnIcons.Clear(item.Key)));
    }

    void ChooseIcon(DockItem item)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = $"Ícone de {item.Name}",
            Filter = "Imagens (*.svg;*.png;*.ico;*.jpg;*.webp;*.bmp)|*.svg;*.png;*.ico;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dialog.ShowDialog(this) == true) ChangeIcon(item, () => OwnIcons.Set(item.Key, dialog.FileName));
    }

    void ChangeIcon(DockItem item, Action change)
    {
        try { change(); }
        catch (Exception e) when (OwnIcons.IsExpected(e))
        {
            MessageBox.Show("Não deu para usar esta imagem.\n" + e.Message, "MacBar", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        AppIcons.Clear();
        item.ReloadIcon();
    }
}
