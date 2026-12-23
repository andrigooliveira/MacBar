using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace MacBar;

/// <summary>Icones, nomes e identificadores que so o shell do Windows conhece.</summary>
public static class ShellApi
{
    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid Id; public uint Pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort Type; ushort _a, _b, _c; public IntPtr Value; IntPtr _d; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
    }

    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(); void GetParent();
        [PreserveSig] int GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore? store);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object? item);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

    public static string WindowAumid(IntPtr hwnd)
    {
        var iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(hwnd, ref iid, out var store) != 0 || store is null) return "";
        try
        {
            var key = new PROPERTYKEY { Id = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Pid = 5 };
            if (store.GetValue(ref key, out var v) != 0) return "";
            var s = v.Type == 31 ? Marshal.PtrToStringUni(v.Value) ?? "" : "";
            PropVariantClear(ref v);
            return s;
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    static object? Item(string path, Guid iid) =>
        SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var item) == 0 ? item : null;

    public static string? DisplayName(string path) =>
        Item(path, typeof(IShellItem).GUID) is IShellItem i && i.GetDisplayName(0, out var n) == 0 ? n : null;

    public static BitmapSource? Icon(string path, int size)
    {
        const int iconOnly = 4;
        if (Item(path, typeof(IShellItemImageFactory).GUID) is not IShellItemImageFactory f) return null;
        if (f.GetImage(new SIZE { W = size, H = size }, iconOnly, out var bmp) != 0) return null;
        try
        {
            var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally { DeleteObject(bmp); }
    }
}
