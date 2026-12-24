using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace MacBar.Setup;

/// <summary>Atalhos .lnk.</summary>
public static class ShellLink
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CShellLink { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, IntPtr data, uint flags);
        void GetIDList(out IntPtr list); void SetIDList(IntPtr list);
        void GetDescription(StringBuilder text, int size); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory(StringBuilder folder, int size); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments(StringBuilder args, int size); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short key); void SetHotkey(short key);
        void GetShowCmd(out int show); void SetShowCmd(int show);
        void GetIconLocation(StringBuilder path, int size, out int index); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    public static void Create(string link, string target)
    {
        var shell = (IShellLinkW)new CShellLink();
        shell.SetPath(target);
        shell.SetWorkingDirectory(System.IO.Path.GetDirectoryName(target));
        shell.SetDescription(Tr("Dock e barra superior no estilo do macOS"));
        ((IPersistFile)shell).Save(link, true);
    }

    public static string Target(string link)
    {
        const uint rawPath = 4;
        var shell = (IShellLinkW)new CShellLink();
        var path = new StringBuilder(1024);
        try
        {
            ((IPersistFile)shell).Load(link, 0);
            shell.GetPath(path, path.Capacity, IntPtr.Zero, rawPath);
        }
        catch (Exception e) when (e is COMException or System.IO.IOException or UnauthorizedAccessException) { } // atalho estragado
        return Environment.ExpandEnvironmentVariables(path.ToString());
    }
}

/// <summary>A janela de escolher pasta do Windows.</summary>
public static class FolderPicker
{
    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class CFileOpenDialog { }

    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog
    {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise();
        void SetOptions(uint options); void GetOptions(out uint options);
        void SetDefaultFolder(); void SetFolder(); void GetFolder(); void GetCurrentSelection(); void SetFileName(); void GetFileName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFileNameLabel();
        void GetResult(out IShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(); void GetParent();
        void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    public static string? Pick(IntPtr owner)
    {
        const uint pickFolders = 0x20, fileSystemOnly = 0x40, filePath = 0x80058000;
        var dialog = (IFileDialog)new CFileOpenDialog();
        dialog.GetOptions(out var options);
        dialog.SetOptions(options | pickFolders | fileSystemOnly);
        dialog.SetTitle(Tr("Onde instalar o MacBar"));
        dialog.SetOkButtonLabel(Tr("Escolher"));
        if (dialog.Show(owner) != 0) return null;
        dialog.GetResult(out var item);
        item.GetDisplayName(filePath, out var path);
        return path;
    }
}

/// <summary>Assinatura digital de um programa baixado.</summary>
public static class Signature
{
    [StructLayout(LayoutKind.Sequential)] struct FileInfo { public int Size; public IntPtr Path, File, Subject; }
    [StructLayout(LayoutKind.Sequential)]
    struct TrustData
    {
        public int Size; public IntPtr Policy, Sip; public uint Ui, Revocation, Choice; public IntPtr File;
        public uint Action; public IntPtr State, Url; public uint Flags, Context; public IntPtr Settings;
    }
    [DllImport("wintrust.dll")] static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    /// <summary>A assinatura e valida e e da Microsoft.</summary>
    public static bool IsMicrosoft(string file)
    {
        const uint noUi = 2, isFile = 1;
        var generic = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        var info = new FileInfo { Size = Marshal.SizeOf(typeof(FileInfo)), Path = Marshal.StringToHGlobalUni(file) };
        var pointer = Marshal.AllocHGlobal(info.Size);
        try
        {
            Marshal.StructureToPtr(info, pointer, false);
            var data = new TrustData { Size = Marshal.SizeOf(typeof(TrustData)), Ui = noUi, Choice = isFile, File = pointer };
            if (WinVerifyTrust(new IntPtr(-1), ref generic, ref data) != 0) return false;
            using var signer = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
            return signer.Subject.Contains("O=Microsoft Corporation,");
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
            Marshal.FreeHGlobal(info.Path);
        }
    }
}
