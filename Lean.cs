using System.IO;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MacBar;

/// <summary>O que mantem o app leve e fechado para programas de fora.</summary>
public static class Lean
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetDllDirectoryW(string folder);

    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    static DispatcherTimer? _rest;

    /// <summary>
    /// Sem o vidro, o WPF desenha pelo processador: para a dock e a barra sobra, e so abrir o motor da placa de video
    /// ocuparia mais memoria que o app inteiro. O vidro precisa dela.
    /// </summary>
    static void PickRenderer()
    {
        var mode = Settings.Current.Glass ? RenderMode.Default : RenderMode.SoftwareOnly;
        if (RenderOptions.ProcessRenderMode != mode) RenderOptions.ProcessRenderMode = mode;
    }

    /// <summary>Antes da primeira janela.</summary>
    public static void Start()
    {
        // Nenhum programa ou biblioteca e procurado na pasta de onde o app foi aberto.
        SetDllDirectoryW("");
        Environment.CurrentDirectory = Environment.SystemDirectory;
        PickRenderer();
        Settings.Changed += PickRenderer;
        Rest();
    }

    /// <summary>Depois de abrir ou de fechar uma janela grande, devolve ao Windows a memoria que so foi usada nela.</summary>
    public static void Rest()
    {
        if (_rest is null)
        {
            _rest = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(12) };
            _rest.Tick += (_, _) =>
            {
                _rest.Stop();
                Task.Run(() =>
                {
                    GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect(2, GCCollectionMode.Aggressive, true, true);
                    GC.WaitForPendingFinalizers(); // as imagens do WPF so sao soltas aqui
                    GC.Collect(2, GCCollectionMode.Aggressive, true, true);
                });
            };
        }
        _rest.Stop();
        _rest.Start();
    }

    /// <summary>O caminho completo de um programa do Windows, para nenhum outro de mesmo nome abrir no lugar.</summary>
    public static string Tool(string name) => name == "explorer.exe" ? Path.Combine(Windows, name) : Path.Combine(Environment.SystemDirectory, name);
}
