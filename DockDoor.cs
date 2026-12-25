using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Por onde o MacFiles pede para fixar algo na dock. So atende programas da mesma pessoa, neste computador.</summary>
public static class DockDoor
{
    const int Longest = 33000; // um caminho do Windows nunca passa disto
    static string Name => "MacBar.Dock" + (Environment.GetEnvironmentVariable("MACBAR_HOME") is null ? "" : ".Teste");

    public static void Open(Dispatcher ui)
    {
        new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var s = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly);
                    s.WaitForConnection();
                    using var r = new StreamReader(s, Encoding.UTF8);
                    var buffer = new char[Longest];
                    var path = new string(buffer, 0, r.ReadBlock(buffer, 0, Longest)).Trim();
                    if (path != "") ui.BeginInvoke(() => Pin(path));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(1000); }
            }
        }) { IsBackground = true, Name = "DockDoor" }.Start();
    }

    static void Pin(string path)
    {
        if (!Path.IsPathFullyQualified(path)) return;
        if (Directory.Exists(path)) Folders.Add(path);
        else if (File.Exists(path) && Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
        {
            var key = DockItem.NormalizePath(path);
            Docks.Main?.Pin(key, DockItem.NameOf(key));
        }
    }
}
