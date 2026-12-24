using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace MacBar;

/// <summary>
/// Desenha a lampada do Mac linha a linha. Cada linha da tela e uma linha da janela apertada para os lados, entao nao
/// precisa da placa de video, que sozinha ocuparia mais memoria que o resto do app.
/// </summary>
public sealed unsafe class GeniePainter : IDisposable
{
    readonly GenieImage _image;
    readonly List<(IntPtr Data, int Width)> _halves = []; // a imagem com metade da largura, um quarto... para o gargalo nao serrilhar

    public GeniePainter(GenieImage image) => _image = image;

    static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    static readonly ParallelOptions Cores = new() { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 6) };

    /// <summary>Divide as linhas em faixas: uma tarefa por linha custaria mais que o desenho.</summary>
    static void Rows(int count, Action<int, int> band)
    {
        const int size = 48;
        Parallel.For(0, (count + size - 1) / size, Cores, i => band(i * size, Math.Min(count, (i + 1) * size)));
    }

    void Prepare(double narrowest)
    {
        if (_halves.Count > 0) return;
        byte* from = _image.Pixels;
        int width = _image.Width, stride = _image.Stride, height = _image.Height;
        while (width / 2 >= Math.Max(8, narrowest))
        {
            int half = width / 2, pitch = half * 4, source = stride;
            var to = (byte*)NativeMemory.Alloc((nuint)((long)pitch * height));
            _halves.Add(((IntPtr)to, half));
            var start = from;
            Rows(height, (a, b) =>
            {
                for (var y = a; y < b; y++)
                {
                    byte* s = start + (long)y * source, d = to + (long)y * pitch;
                    for (var x = 0; x < pitch; x += 4, s += 8)
                        for (var c = 0; c < 4; c++) d[x + c] = (byte)((s[c] + s[c + 4] + 1) >> 1);
                }
            });
            from = to;
            (width, stride) = (half, pitch);
        }
    }

    /// <summary>
    /// t vai de 0, a janela inteira, a 1, dentro do icone. Primeiro as laterais se curvam e a base estica ate o icone; depois
    /// a janela inteira escorre pelo funil, que fica parado no lugar. "area" e o pedaco da tela que a tela de pintura cobre.
    /// </summary>
    public void Draw(double t, byte* canvas, RECT area, RECT from, Native.POINT to, double neck)
    {
        const double bend = 0.45, pull = 0.22; // fim da curva e comeco do escorrer
        double curve = Ease(t / bend), slide = Ease((t - pull) / (1 - pull));
        double top = from.Top + (to.Y - from.Top) * slide, bottom = from.Bottom + (to.Y - from.Bottom) * curve;
        double span = Math.Max(1, to.Y - from.Top);
        if (t > 0) Prepare(neck);
        int width = area.Width, height = area.Height;
        Rows(height, (a, b) =>
        {
            for (var y = a; y < b; y++)
            {
                var line = new Span<byte>(canvas + (long)y * width * 4, width * 4);
                var at = area.Top + y + 0.5;
                if (at < top || at >= bottom) { line.Clear(); continue; }
                var squeeze = Ease((at - from.Top) / span) * curve;
                double left = from.Left + (to.X - neck / 2 - from.Left) * squeeze - area.Left, right = from.Right + (to.X + neck / 2 - from.Right) * squeeze - area.Left;
                Line(line, left, right, (at - top) / (bottom - top) * _image.Height - 0.5);
            }
        });
    }

    void Line(Span<byte> line, double left, double right, double row)
    {
        var width = line.Length / 4;
        int first = Math.Max(0, (int)Math.Floor(left)), last = Math.Min(width, (int)Math.Ceiling(right));
        if (right - left < 0.5 || last <= first) { line.Clear(); return; }
        line[..(first * 4)].Clear();
        line[(last * 4)..].Clear();

        byte* pixels = _image.Pixels;
        int wide = _image.Width, stride = _image.Stride;
        foreach (var (data, half) in _halves)
        {
            if (half < right - left) break;
            pixels = (byte*)data;
            (wide, stride) = (half, half * 4);
        }
        row = Math.Clamp(row, 0, _image.Height - 1);
        var y = Math.Min((int)row, Math.Max(0, _image.Height - 2));
        var down = (ushort)Math.Round((row - y) * 256);
        byte* up = pixels + (long)y * stride, low = _image.Height > 1 ? up + stride : up;
        fixed (byte* start = line)
        {
            var step = wide / (right - left);
            if (step == 1 && down == 0 && left == first && last - first <= wide) { new ReadOnlySpan<byte>(up, (last - first) * 4).CopyTo(line[(first * 4)..]); return; }
            var target = (uint*)start + first;
            var position = (long)(((first + 0.5 - left) * step - 0.5) * 65536);
            long advance = (long)(step * 65536), end = (long)(wide - 1) << 16;
            Vector128<ushort> weightUp = Vector128.Create((ushort)(256 - down)), weightLow = Vector128.Create(down);
            for (var x = first; x < last; x++, position += advance)
            {
                var p = Math.Clamp(position, 0, end);
                var i = Math.Min((int)(p >> 16), wide - 2);
                var side = (ushort)((p - ((long)i << 16)) >> 8);
                // Dois pixels vizinhos de cada linha, misturados primeiro na vertical e depois na horizontal.
                var pair = (Vector128.WidenLower(Vector128.CreateScalar(*(ulong*)(up + i * 4L)).AsByte()) * weightUp
                    + Vector128.WidenLower(Vector128.CreateScalar(*(ulong*)(low + i * 4L)).AsByte()) * weightLow) >>> 8;
                pair *= Vector128.Create(Vector64.Create((ushort)(256 - side)), Vector64.Create(side));
                var mixed = (pair + Vector128.Create(pair.GetUpper(), Vector64<ushort>.Zero)) >>> 8;
                *target++ = Vector128.Narrow(mixed, mixed).AsUInt32().ToScalar();
            }
            Soften((uint*)start + first, 1 - (left - Math.Floor(left)));
            Soften((uint*)start + last - 1, 1 - (Math.Ceiling(right) - right));
        }
    }

    /// <summary>O pixel da ponta entra so em parte, para a curva nao ficar em degraus.</summary>
    static void Soften(uint* pixel, double cover)
    {
        if (cover >= 1) return;
        var p = (byte*)pixel;
        for (var c = 0; c < 4; c++) p[c] = (byte)(p[c] * cover);
    }

    public void Dispose()
    {
        foreach (var (data, _) in _halves) NativeMemory.Free((void*)data);
        _halves.Clear();
    }
}
