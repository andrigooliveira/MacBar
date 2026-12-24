namespace MacBar;

/// <summary>Desfoque quase gaussiano: duas medias corridas em cada direcao. O custo nao depende do raio.</summary>
public static unsafe class GlassBlur
{
    public static void Run(byte[] pixels, byte[] spare, int width, int height, double radius)
    {
        var sigma = radius / 2;
        var r = (int)Math.Round((Math.Sqrt(6 * sigma * sigma + 1) - 1) / 2);
        if (r < 1) return;
        fixed (byte* a = pixels, b = spare)
            for (var i = 0; i < 2; i++)
            {
                for (var y = 0; y < height; y++) Line(a + y * width * 4, b + y * width * 4, width, 4, r);
                for (var x = 0; x < width; x++) Line(b + x * 4, a + x * 4, height, width * 4, r);
            }
    }

    static void Line(byte* from, byte* to, int count, int step, int r)
    {
        int last = count - 1, scale = 65536 / (2 * r + 1), blue = 0, green = 0, red = 0;
        for (var i = -r; i <= r; i++)
        {
            var p = from + Math.Clamp(i, 0, last) * step;
            blue += p[0]; green += p[1]; red += p[2];
        }
        for (var i = 0; i < count; i++, to += step)
        {
            to[0] = (byte)(blue * scale + 32768 >> 16);
            to[1] = (byte)(green * scale + 32768 >> 16);
            to[2] = (byte)(red * scale + 32768 >> 16);
            to[3] = 255;
            byte* enter = from + Math.Min(i + r + 1, last) * step, leave = from + Math.Max(i - r, 0) * step;
            blue += enter[0] - leave[0]; green += enter[1] - leave[1]; red += enter[2] - leave[2];
        }
    }
}
