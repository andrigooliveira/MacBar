using System.Runtime.InteropServices;

namespace MacBar;

/// <summary>Diz se o menu Iniciar esta aberto, seja pela tecla Windows ou por um botao.</summary>
public static class StartMenu
{
    [ComImport, Guid("2246EA2D-CAEA-4444-A3C4-6DE827E44313"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAppVisibility
    {
        [PreserveSig] int GetAppVisibilityOnMonitor(IntPtr monitor, out int mode);
        [PreserveSig] int IsLauncherVisible(out int visible);
    }
    [ComImport, Guid("7E5FE3D9-985F-4908-91F9-EE19F9FD1514")] class AppVisibility { }

    static IAppVisibility? _query;

    public static bool IsOpen
    {
        get
        {
            try
            {
                _query ??= (IAppVisibility)new AppVisibility();
                return _query.IsLauncherVisible(out var visible) == 0 && visible != 0;
            }
            catch (COMException) { _query = null; return false; } // o Explorer reiniciou
        }
    }
}
