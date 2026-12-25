using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>Miniaturas ao vivo: o proprio Windows desenha uma janela dentro da outra, sem copiar a imagem.</summary>
public static partial class Native
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct THUMBNAIL
    {
        public uint Flags;
        public RECT Destination, Source;
        public byte Opacity;
        public int Visible, ClientAreaOnly;
    }

    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] struct MARGINS { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr target, IntPtr source, out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out SIZE size);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref THUMBNAIL properties);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS margins);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

    /// <summary>
    /// Fundo transparente sem ser uma janela em camadas, que nao aceita miniaturas. O WPF tambem precisa pintar o fundo de transparente.
    /// </summary>
    public static void MakeGlass(IntPtr h)
    {
        var all = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(h, ref all);
        RoundCorners(h, false); // sem canto arredondado nao ha contorno nem sombra da janela
    }

    public static void RoundCorners(IntPtr h, bool on)
    {
        const int cornerPreference = 33;
        var value = on ? 2 : 1;
        DwmSetWindowAttribute(h, cornerPreference, ref value, sizeof(int));
    }

    /// <summary>Aparece, some e muda de tamanho na hora, sem as animacoes do Windows. Vale para janelas de outros apps.</summary>
    public static void SkipTransitions(IntPtr h, bool on = true)
    {
        const int transitionsDisabled = 3;
        var value = on ? 1 : 0;
        DwmSetWindowAttribute(h, transitionsDisabled, ref value, sizeof(int));
    }

    /// <summary>
    /// Liga uma janela a outra e diz a medida da imagem. Vale para as minimizadas: o Windows guarda a ultima imagem delas.
    /// Devolve zero se nao houver imagem, como em um app que ja abriu minimizado.
    /// </summary>
    public static IntPtr StartMirror(IntPtr target, IntPtr source, out int width, out int height)
    {
        const int titleOnly = 48; // so a barrinha de titulo
        width = height = 0;
        if (DwmRegisterThumbnail(target, source, out var thumb) != 0) return IntPtr.Zero;
        if (DwmQueryThumbnailSourceSize(thumb, out var size) == 0 && size.Width > 0 && size.Height > (IsIconic(source) ? titleOnly : 0))
        {
            (width, height) = (size.Width, size.Height);
            return thumb;
        }
        DwmUnregisterThumbnail(thumb);
        return IntPtr.Zero;
    }

    /// <summary>Mostra a imagem nesta area da janela, em pixels. Com "part", so esse pedaco dela.</summary>
    public static void PlaceMirror(IntPtr thumb, RECT area, RECT? part = null, byte opacity = 255)
    {
        const uint destination = 1, source = 2, opaque = 4, visible = 8;
        var p = new THUMBNAIL { Flags = destination | opaque | visible, Destination = area, Opacity = opacity, Visible = 1 };
        if (part is { } r) { p.Flags |= source; p.Source = r; }
        DwmUpdateThumbnailProperties(thumb, ref p);
    }

    public static void EndMirror(IntPtr thumb) => DwmUnregisterThumbnail(thumb);
}
