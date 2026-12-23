using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MacBar;

/// <summary>Desfoque do que esta atras da janela. Usa uma funcao nao documentada do Windows; se ela sumir, resta so a cor.</summary>
public static class Blur
{
    [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int State, Flags; public uint Color; public int Animation; }
    [StructLayout(LayoutKind.Sequential)] struct DATA { public int Attribute; public IntPtr Value; public int Size; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref DATA d);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

    /// <summary>Liga o desfoque e o mantem na cor do tema. Chamar em OnSourceInitialized.</summary>
    public static void Attach(Window window, bool rounded)
    {
        var h = new WindowInteropHelper(window).Handle;
        if (rounded)
        {
            const int cornerPreference = 33;
            var round = 2;
            DwmSetWindowAttribute(h, cornerPreference, ref round, sizeof(int));
        }
        void Paint() => Set(h, true);
        Paint();
        Theme.Changed += Paint;
        window.Closed += (_, _) => Theme.Changed -= Paint;
    }

    public static void Set(IntPtr h, bool on)
    {
        const int acrylic = 4, accentPolicy = 19;
        var accent = new ACCENT { State = on ? acrylic : 0, Color = Theme.IsLight ? 0x40F5F5F5u : 0x40201E1Eu }; // AABBGGRR
        var size = Marshal.SizeOf<ACCENT>();
        var p = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, p, false);
            var d = new DATA { Attribute = accentPolicy, Value = p, Size = size };
            SetWindowCompositionAttribute(h, ref d);
        }
        finally { Marshal.FreeHGlobal(p); }
    }
}
