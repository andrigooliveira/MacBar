using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using WinRT;

namespace MacBar;

/// <summary>Imagem de uma janela, na memoria do Windows e nao na do .NET: some na hora em que deixa de ser usada.</summary>
public sealed unsafe class GenieImage : IDisposable
{
    readonly SoftwareBitmap _bitmap;
    readonly BitmapBuffer _buffer;
    readonly Windows.Foundation.IMemoryBufferReference _reference;

    public byte* Pixels { get; private set; }
    public int Stride { get; }
    public int Width { get; }
    public int Height { get; }

    public GenieImage(SoftwareBitmap bitmap, bool write = false)
    {
        _bitmap = bitmap;
        (Width, Height) = (bitmap.PixelWidth, bitmap.PixelHeight);
        _buffer = bitmap.LockBuffer(write ? BitmapBufferAccessMode.Write : BitmapBufferAccessMode.Read);
        _reference = _buffer.CreateReference();
        var plane = _buffer.GetPlaneDescription(0);
        Stride = plane.Stride;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(((IWinRTObject)_reference).NativeObject.ThisPtr, new Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"), out var access));
        try
        {
            byte* data;
            uint size;
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<IntPtr, byte**, uint*, int>)(*(void***)access)[3])(access, &data, &size));
            Pixels = data + plane.StartIndex;
        }
        finally { Marshal.Release(access); }
    }

    public void Dispose()
    {
        if (Pixels == null) return;
        Pixels = null;
        _reference.Dispose();
        _buffer.Dispose();
        _bitmap.Dispose();
    }

    /// <summary>Comprimida, para esperar guardada: uma janela cheia cai de uns 15 MB para perto de 1.</summary>
    public Packed Pack()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZstandardStream(memory, CompressionLevel.Fastest, true))
            for (var y = 0; y < Height; y++) zip.Write(new ReadOnlySpan<byte>(Pixels + (long)y * Stride, Width * 4));
        return new(memory.ToArray(), Width, Height);
    }

    public sealed record Packed(byte[] Data, int Width, int Height)
    {
        public GenieImage Open()
        {
            var image = new GenieImage(new SoftwareBitmap(BitmapPixelFormat.Bgra8, Width, Height, BitmapAlphaMode.Premultiplied), true);
            using var zip = new ZstandardStream(new MemoryStream(Data), CompressionMode.Decompress);
            for (var y = 0; y < Height; y++) zip.ReadExactly(new Span<byte>(image.Pixels + (long)y * image.Stride, Width * 4));
            return image;
        }
    }
}
