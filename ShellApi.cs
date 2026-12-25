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
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr ctx, int flags, ref Guid iid, out IPropertyStore? store);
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
            return Text(store, new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    /// <summary>Para onde aponta um item da lista de programas do Windows.</summary>
    public static (string Target, string Args) LinkOf(string path)
    {
        var iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, 0, ref iid, out var store) != 0 || store is null) return ("", "");
        try { return (Text(store, new("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), 2), Text(store, new("436F2667-14E2-4FEB-B30A-146C53B5B674"), 100)); }
        finally { Marshal.ReleaseComObject(store); }
    }

    static string Text(IPropertyStore store, Guid id, uint pid)
    {
        var key = new PROPERTYKEY { Id = id, Pid = pid };
        if (store.GetValue(ref key, out var v) != 0) return "";
        var s = v.Type == 31 ? Marshal.PtrToStringUni(v.Value) ?? "" : "";
        PropVariantClear(ref v);
        return s;
    }

    static object? Item(string path, Guid iid) =>
        SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var item) == 0 ? item : null;

    public static string? DisplayName(string path) =>
        Item(path, typeof(IShellItem).GUID) is IShellItem i && i.GetDisplayName(0, out var n) == 0 ? n : null;

    public static BitmapSource? Icon(string path, int size) => Image(path, size, 4); // so o icone

    /// <summary>A miniatura do arquivo, ou o icone quando nao ha uma. O que esta so na nuvem nao e baixado por isso.</summary>
    public static BitmapSource? Thumbnail(string path, int size)
    {
        const int offline = 0x1000, recallOnOpen = 0x40000, recallOnRead = 0x400000;
        try { if (((int)System.IO.File.GetAttributes(path) & (offline | recallOnOpen | recallOnRead)) != 0) return Icon(path, size); }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { return null; }
        return Image(path, size, 0) ?? Icon(path, size);
    }

    static BitmapSource? Image(string path, int size, int flags)
    {
        if (Item(path, typeof(IShellItemImageFactory).GUID) is not IShellItemImageFactory f) return null;
        if (f.GetImage(new SIZE { W = size, H = size }, flags, out var bmp) != 0) return null;
        try
        {
            var src = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally { DeleteObject(bmp); }
    }
}
